# S1 決定論コア 実装メモ

S1厳密仕様書 v1.0 (`spec/statute-city-s1-core-spec.md`) の実装で、仕様書に書かれていない点や解釈が必要だった点を記録する。仕様書・設計書の改訂時にはこの一覧を照合する。

## 構成

| パス | 内容 |
|---|---|
| `src/StatuteCity.Core/` | 決定論コア。netstandard2.1 + LangVersion 9、外部パッケージなし。`StatuteCity.Core.asmdef` は `noEngineReferences: true` |
| `data/` | `balance.json`・`keywords.json`・`endings.json`。ビルド時にコアDLLへ埋め込む |
| `tools/StatuteCity.Runner/` | バッチシナリオを1本流して状態ハッシュを出力するCLI (別プロセス再実行一致の検査用) |
| `tests/StatuteCity.Core.Tests/` | dotnet test の単体・性質テスト |
| `tests/batch/` | バッチ検査6本の入力と期待値 |

実行方法:

```
dotnet test
dotnet run --project tools/StatuteCity.Runner -- tests/batch/06-reproducible.json
dotnet run --project tools/StatuteCity.Runner -- --state tests/batch/01-normal.json   # canonical JSONも出力
```

## 公開API

- `Engine.CreateDefault()` / `new Engine(CoreData)`: 埋め込みデータまたは任意のJSONから生成する
- `Engine.Reset(seed)`: `/reset` に相当。初期状態を返す
- `Engine.SubmitTurn(state, statutes)`: `/law` に相当。1ターン分の条文群を処理し `Result<TurnReport>` を返す。失敗時は state を変更しない
- `Engine.Preview(text)`: RIAプレビュー (設計書§2)。状態を変更しない
- `StateSerializer.ToCanonicalJson` / `Hash` / `FromJson`: `/state`・状態ハッシュ・スナップショット復元
- エラーコード (`ErrorCodes`): `invalid_input` (S2で400)、`run_ended` (400)、`invalid_data`・`json_parse` (データ不正)、`internal` (500)

## 仕様の解釈と追加 (仕様書からの差分)

1. **Statute の追加フィールド**: §2 の型に `Axis` (辞書外は -1)、`Delta` (辞書の生の値、クリップ前)、`Keyword`、`InvalidReason` (0=有効、1=期限切れ、2=階層による無効化)、`InvalidatedTurn` を追加した。ハッシュ対象に含めるため、また階層処理と隠しエンディング判定に必要なため。
2. **ターン番号**: `Reset` 直後の Turn は 1。§6.9 の「Turn >= 20」はそのターンの番号で判定するので、ちょうど20ターン処理した時点で終了する。終了したターンでは Turn を進めない。終了後の投入は `run_ended` で失敗する。
3. **1条文1ルール**: §5 に従い1条文から作るRuleは1つ。本文 (先頭タグを除いた部分) のどこかに含まれる辞書キーワードをすべて候補とし、長さ最大 → priority最大 → keywordのOrdinal昇順で1つ選ぶ。辞書はロード時にNFKC正規化しOrdinal順に並べ、その順で走査する。NFKC後に重複するキーワードはロードエラーにする。
4. **Δの適用回数**: 条文のΔは投入したターンに1回だけ加算する (w ← γw + Δ)。有効な間に毎ターン再加算することはしない。期限切れ・無効化は脱法の数え方と隠しエンディングに効く。
5. **階層の範囲**: §6.3 をターン内の条文群に適用する (同一軸で最上位のみ有効、同階層は投入順が早い方)。さらにターン間では、新条文が既存の有効条文より厳密に上位ならその既存条文を無効化し、厳密に下位なら新条文を無効化する。同階層はターン間では共存する (同じ軸への蓄積を許すため)。辞書外の条文は軸を持たないので階層処理の対象外。無効化された新条文のΔは加算しない。
6. **地図歪みの適用時点**: 「ゾーン遷移」を毎ターンの重み更新直後 (§6 の手順6と7の間、手順6b) と定めた。ゾーンごとに担当軸を `balance.json` の `zones[].axis` で持ち (暫定: 工業=軸9 商業/産業、商業=軸11 外交/通商、住宅=軸8 人口/住宅)、`rate = clip(w[axis] × MAP / SCALE, ±X)`、`Indicator += Indicator × rate / SCALE` とする。
7. **イベント歪み (脱法)**: 代表軸は |w| が最大の軸 (同値は軸番号の小さい方)。変化率は `-clip((|w[代表軸]| + 超過数 × eventExcessUnit) × EVENT / SCALE, 0..X)` で、常に負方向。全ゾーンに適用する。`eventExcessUnit` (暫定100) は重みが0でも脱法が効くようにするための追加の調整値。
8. **脱法の発火**: k回目の発火条件を「有効条文数 > LAW_LIMIT + LAW_REARM × (k−1)」とした (16本目、20本目、24本目…)。1ターンで複数回の閾値を越えた場合はその回数だけ発火する。有効条文数が減っても発火回数は戻らない。
9. **PRNGの使用箇所**: W1では `Reset` でゾーン指標の初期値に揺らぎ (`jitter`) を加える箇所だけで使う。ゲーム中に乱数を引かないので、PRNGの内部状態は GameState に保存しない。今後ターン中に乱数を使う場合は状態を GameState に加え、ハッシュ対象にする。
10. **タグ**: `[期限:n]` は 2..10 にクリップし、`無期限`・`なし`・`無` は無期限。`[曖昧:x]` は小数 (`0.3` → 300、小数第4位以下は切り捨て) と固定小数点整数 (`300` → 300) の両方を受け付ける (設計書の例は小数、仕様書の例は整数のため)。値が数値として読めないタグは無視して既定値を使う。未知のキーのタグは無視する。タグは本文の先頭に連続するものだけを読む。
11. **減衰の丸め**: 仕様どおり C# の整数除算 (0方向への切り捨て) を使う。負の重みは0方向に寄る。
12. **エンディング**: 参照点12 (ID 1〜12、ID 12 が原点のバランス型「均衡都市」) と隠し4 (ID 101〜104) を暫定値として置いた。隠しエンディングはIDの昇順に判定し、最初に条件を満たしたものを採用する。条件の指標は `w`・`loopholeCount`・`validCount`・`statuteCount`・`preemptedCount`・`expiredCount`・`maxAmbiguity`・`turn`。重みの閾値は endThreshold (800) 未満でなければロードエラーにする。4つの隠しエンディングと11の参照点 (バランス型以外) は、実際の条文列で到達できることをテストで確認している。
13. **状態ハッシュ**: canonical JSON はキーをOrdinal順に並べ、空白を入れず、`"`・`\`・制御文字だけをエスケープし、非ASCIIはそのまま UTF-8 で出力する。無期限の ExpiresTurn は int.MaxValue (2147483647) として出力する。
14. **データの埋め込み**: `data/*.json` は `StatuteCity.Core.dll` に埋め込みリソースとして入る。Unityでソースをasmdef経由で直接コンパイルする場合は埋め込みリソースが作られないので、`CoreData.FromJson` に TextAsset の文字列を渡す。

## 決定論の担保

- コアのソースに浮動小数点・`GetHashCode`・`System.Random`・Dictionary/HashSet・カルチャ依存比較・時刻・UnityEngine が含まれないことを `DeterminismGuardTests` で静的に検査している。
- バッチ6本すべてについて、テストから別プロセスでRunnerを起動し、期待ハッシュと一致することを確認している。
- NFKC正規化は .NET の `string.Normalize` を使う。Unity (Mono/IL2CPP) とUnicodeのバージョン差があると結果がずれる可能性があるので、S2でUnity上のハッシュを `tests/batch` の期待値と照合する。
