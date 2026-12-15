# 引き継ぎメモ (2026-12-15 時点)

クラウド環境での作業 (S1 決定論コア、S2 検査ブリッジ) をここで区切り、Unity が必要な残りの作業をローカル環境へ引き継ぐ。ローカルで最初に読むファイル。

## 1. 現在の状態

| ステージ | 状態 | 根拠 |
|---|---|---|
| S1 決定論コア | 完了 | `dotnet test` 全緑、仕様書§13の各ケース、別プロセス再実行のハッシュ一致 |
| S2 検査ブリッジ | 完了 (Unity 6000.3.28f1 のLinuxで確認、2026-12-15) | .NETヘッドレスホストに加え、エディタ再生中のブリッジとビルドしたプレイヤー (`-batchmode`) の両方でバッチ6本が全緑、ハッシュは下表と一致、⑥は2プロセスで一致。スクショは3ゾーン・16本のバー・状態表示を目視で確認。詳細は `docs/s2-bridge.md` |
| S3 SLM薄層 | 境界とモックまで完了 (2026-12-15)。**実モデルは未組み込み** | `StatuteCity.Slm` (検査・フォールバック・応答ログ・テンプレート実装)、ブリッジの `/narrate` `/interpret` `/slmlog`、`BatchCheck --with-slm`。SLM ありでもバッチ6本が全緑でハッシュ不変 (.NET・Linux・Android 実機)。詳細は `docs/s3-slm.md` |
| S4 CI | ワークフローとスクリプトまで完了 (2026-12-15)。**GitHub Actions 上での Unity ジョブは未実行** (セルフホストランナーが未登録) | `.github/workflows/ci.yml`、`scripts/ci/run-checks.sh` (手元で Linux Mono / IL2CPP / Windows(wine) とも全緑)。詳細は `docs/s4-ci.md` |
| S5 Android配信 | 完了 (2026-12-15)。Release は**下書き**で未公開、署名は debug キー | 0.1.0 の AAB・`.apks`・APK・実機のバッチ検査レポート・起動確認ログ・チェックサムを下書き Release (v0.1.0、プレリリース) に添付。実機 (motorola edge 40 neo) で AAB から入れて起動を確認。詳細は `docs/s5-android.md` |

- `main` の最新は S2 のコミット `2f46d4a`。作業ブランチ `claude/fervent-dijkstra-ctdnif` も同じ内容。
- `dotnet test` は138件。40回連続で実行して失敗0。
- バッチ6本の期待ハッシュ (`tests/batch/*.json` の `stateHash`):

| シナリオ | stateHash |
|---|---|
| 01-normal | `83effd8eb5a736399901e879470cd9f2d2be31a1f93765d7679e8a9dc6741d8e` |
| 02-loophole | `02997f89879ea4a625e2258ef0efa510467a55170804355cf25b64f9759171f7` |
| 03-hierarchy | `21cfca595d3d1246d704c3bba141660fdaeeef13bb54346163097fa4c5d63c4d` |
| 04-sunset | `a54fe25edfdc0353a1c03f31ad7b057373e4e6c026fab9b7e5eebc2069b410cf` |
| 05-ending | `b7a0a49bf205d87e8d4e1bc98d6440a204bddd3ed7a32e3db57f62abf9a8abf0` |
| 06-reproducible | `3a22e35d07106d2e8b82aa4f9a718fb6551b5cb4739d87f5203a43dbdc44ac37` |

## 2. ローカル環境の準備

- .NET SDK 8 (クラウドでは 8.0.134 を使用)
- Unity 6.3 LTS (エディタの版は Unity Hub で確認し、`unity/StatuteCity/ProjectSettings/ProjectVersion.txt` の仮の値 `6000.3.0f1` を実際の版に書き換える)
- Linux でヘッドレス検査をする場合は `xvfb-run` (スクショに描画が必要なため)

```
git clone https://github.com/sh-sunfaded/statute_city
cd statute_city
dotnet test                      # 138件すべて緑になることを確認
```

## 3. 次にやること (優先順)

### 3.1 S2の残り: Unity上での確認 (W1ゲートの条件)

1. Core と Bridge の DLL を Unity プロジェクトへコピーする:
   ```
   ./scripts/sync-unity-plugins.sh
   ```
   (Windows で bash がない場合は、`dotnet build src/StatuteCity.Bridge -c Release` の後、`src/StatuteCity.Core/bin/Release/netstandard2.1/StatuteCity.Core.dll` と `src/StatuteCity.Bridge/bin/Release/netstandard2.1/StatuteCity.Bridge.dll` を `unity/StatuteCity/Assets/Plugins/StatuteCity/` へ手でコピーする)
2. Unity Hub で `unity/StatuteCity` を開き、コンパイルエラーがないことを確認する。Unity側スクリプトは UnityEngine なしで C# 9 構文と Core/Bridge API の整合だけを確かめてあり、Unity APIの呼び方は未検証。疑わしい箇所:
   - `FindAnyObjectByType` (Unity 2023.1 以降の API)
   - `Shader.Find("Sprites/Default")` がプレイヤービルドで null にならないか
   - `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`
3. エディタで再生し、Console に `[StatuteCity.Bridge] ... bridge listening on 127.0.0.1:<port>` が出ること、`Application.persistentDataPath/bridge.json` ができることを確認する。エディタ再生中のブリッジに対してもバッチを流せる:
   ```
   dotnet build
   dotnet tools/StatuteCity.BatchCheck/bin/Debug/net8.0/StatuteCity.BatchCheck.dll --attach <persistentDataPath>/bridge.json --require-screenshot \
     -- dotnet tools/StatuteCity.BridgeHost/bin/Debug/net8.0/StatuteCity.BridgeHost.dll --bridge-json {bridgeJson}
   ```
   (`--attach` はプロセスAにエディタを使い、⑥のプロセスBだけ `--` 以降のコマンドで起動する)
4. プレイヤーをビルドし、`-batchmode` で6本 + スクショを通す (W1ゲートの本番):
   ```
   Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildLinux
   dotnet tools/StatuteCity.BatchCheck/bin/Debug/net8.0/StatuteCity.BatchCheck.dll --require-screenshot --startup-timeout 180 --report out/batch-report.json \
     -- xvfb-run -a unity/StatuteCity/Build/Linux/StatuteCity.x86_64 -batchmode -logFile - -bridgeJson {bridgeJson}
   ```
   Windows は `BuildWindows` と `unity/StatuteCity/Build/Windows/StatuteCity.exe` を使う (xvfb-run は不要)。`-nographics` を付けるとスクショは 503 になる。
5. 出力されたPNG (レポートの `screenshot.detail` にパス) を目視する。3ゾーンのタイル、16本の重みバー、右上のターン・脱法・エンディング表示が出ていれば合格。
6. **Unity上のハッシュがこの表と一致することが最重要**。ずれた場合は決定論の破れで、疑う順は (a) NFKC正規化 (`string.Normalize`) の Unicode 版の差、(b) IL2CPP で埋め込みリソース (`data/*.json`) が読めているか、(c) それ以外のコア挙動。`--state` 付きの Runner (`dotnet run --project tools/StatuteCity.Runner -- --state tests/batch/06-reproducible.json`) と Unity の `/state` の canonical JSON を突き合わせると差分の場所が分かる。

**期限**: 設計書§9では、12/18 時点で S2 が未着手ならスクショ目視を W1 ゲートから外す判断を前倒しする。ブリッジ自体は完成しているので「未着手」ではないが、Unity での確認が 12/19 までに通らない場合はこの判断を行う。

### 3.2 W1中の実測 (設計書§7、duet L3/L5)

- 脱法閾値15の確定: 模擬プレイで run 長の分布を測り、`data/balance.json` の `lawLimit`/`lawRearm` を決める。値を変えると `tests/batch/02-loophole.json` などの期待値が変わるので、意図した変化であることを確かめてから `stateHash` を再計算する (手順は `tests/batch/README.md`)。
- SLM 0.5B q4 のテスト機 (motorola edge 40 neo) での計測: 初回トークンまでの時間、生成速度、メモリ、連続実行時の発熱。12/22 の S3 モック判断に使う。

### 3.3 W2

- S3 SLM薄層 (残り): 実モデル (0.5B q4) の組み込みと、実機での応答時間 (3〜6秒)・メモリ・発熱の計測、描写の画面表示。境界とモックは完了済みで、`ISlmProvider` を実装して `BridgeOptions.SlmProvider` に渡せば差し込める (`docs/s3-slm.md`)。12/22 の判断では、計測が基準を下回ればモックのまま出す。
- S4 CI (残り): セルフホストランナーを登録し (`docs/s4-ci.md` の準備手順)、リポジトリ変数 `UNITY_LINUX_PATH` / `UNITY_WINDOWS_PATH` を設定して、`main` への push で全ジョブが緑になることを確かめる。ワークフローとスクリプトは完成済み。
- S5 Android (残り): 下書き Release (v0.1.0) の内容を確認して公開する。Google Play に出すなら、リリース keystore を作って Secrets (`ANDROID_KEYSTORE_BASE64` ほか) に入れ、アプリ ID (`com.DefaultCompany.StatuteCity`) を決め直す。`release.yml` はセルフホストランナー (`android` ラベルで端末つき) の登録後に初めて動かせる。

## 4. リポジトリの地図

| パス | 内容 |
|---|---|
| `spec/` | 設計書 v0.6、S1厳密仕様書 (正本は canvas。矛盾時は canvas が上位) |
| `src/StatuteCity.Core/` | 決定論コア (netstandard2.1 + C# 9、外部パッケージなし) |
| `src/StatuteCity.Bridge/` | 検査ブリッジ (同上、UnityEngine非依存) |
| `data/` | `balance.json`・`keywords.json`・`endings.json` (Core.dll に埋め込まれる) |
| `tests/StatuteCity.Core.Tests/` | 単体・性質・ブリッジ・E2Eテスト |
| `tests/batch/` | バッチ6本の入力と期待値 |
| `tools/StatuteCity.Runner/` | シナリオ1本を流してハッシュを出すCLI |
| `tools/StatuteCity.BridgeHost/` | ヘッドレスのブリッジホスト |
| `tools/StatuteCity.BatchCheck/` | ブリッジ経由のバッチ検査CLI |
| `tools/StatuteCity.Testing/` | シナリオ判定・クライアントの共用部 |
| `unity/StatuteCity/` | Unityプロジェクト (最小構成) |
| `scripts/sync-unity-plugins.sh` | Core/Bridge DLL を Unity へコピー |
| `docs/s1-implementation-notes.md` | S1で仕様を解釈・追加した14項目 |
| `docs/s2-bridge.md` | ブリッジのAPI、ステータスコード、スレッド、実行方法 |

## 5. 守ること

- コア (`src/StatuteCity.Core`) の決定論規約: Ordinal比較、NFKC、最長一致+優先順位、ソート済み走査、固定小数点の整数のみ、SplitMix64のみ、例外を投げず Result。`DeterminismGuardTests` が浮動小数点・`GetHashCode`・`Dictionary`/`HashSet`・カルチャ依存比較・時刻・UnityEngine の混入を静的に検出する。
- Core と Bridge は C# 9 まで (Unity 6.3 の制約)。csproj の `LangVersion 9` がコンパイル時に弾く。テスト・ツールは net8.0 で新しい構文を使ってよい。
- Unity 側に表示用の float を置くのはよいが、float をコアへ戻さない。
- Unity は `Assets/Plugins/StatuteCity/` の DLL を使う。コアを直したら `sync-unity-plugins.sh` を必ず再実行する (DLL はコミットしない)。
- `data/*.json` を変えて状態が変わったら、`tests/batch` の `stateHash` を再計算する。
- コード・コメント・コミットメッセージは一般文体。

## 6. 未決・確認待ちの判断

S1/S2 で仕様にない点をこちらで決めたもの。正本 canvas と照合し、違っていれば直す。

1. Δは投入ターンに1回だけ加算 (有効な間の再加算なし)
2. 階層: ターン内は最上位のみ有効。ターン間は厳密に上位/下位のときだけ無効化し、同階層は共存
3. 地図歪みは毎ターンの重み更新直後に適用。ゾーンの担当軸は暫定 (工業=軸9、商業=軸11、住宅=軸8)
4. イベント歪みの代表軸は |w| 最大の軸。超過数に掛ける `eventExcessUnit` (暫定100) を新設
5. PRNG は Reset 時のゾーン指標の揺らぎにのみ使用
6. 隠しエンディング「法の楽園」(101) は20ターン到達を条件に追加 (なければ条文12本で簡単に成立してしまうため)
7. ステータスコードは 401/400/500/503 に 403/404/405/413 を追加。終了済みrunへの /law は 400 (`run_ended`)。mcvs 本体は参照できず、エラー本文の形式はこのリポジトリで定めた
8. ブリッジはエディタ・Development Build・`-batchmode`・`-bridge` 指定時のみ起動 (リリースビルドでは起動しない)
9. エンディングの座標 (参照点12・隠し4) は暫定値

詳細は `docs/s1-implementation-notes.md` と `docs/s2-bridge.md`。
10. (2026-12-15 追記) `ProjectVersion.txt` は実際の版 `6000.3.28f1` に更新した。Unityが `Packages/manifest.json` にLinux用ツールチェーン (`com.unity.sdk.linux-x86_64`、`com.unity.toolchain.linux-x86_64-linux`) を自動追加したので、そのまま採用した。
11. (同上) Unityが生成した `.meta`、`ProjectSettings/*.asset`、`Packages/packages-lock.json` をコミットした。`.gitignore` にあった `Editor.meta`/`Scripts.meta` の除外は、フォルダのmetaだけ欠けて差分が出続けるので外した。ビルドスクリプトが作る `Scenes/` と、エディタの `_Recovery/` はコミットしない。
12. (同上) スクショで、ゾーン名の文字がタイル下端に重なっている。内容の確認には支障がないので手を入れていない。
13. (同上) IL2CPP も Linux スタンドアロンで確認した。`BuildPlayer.BuildLinuxIl2cpp` を追加し (出力 `Build/LinuxIl2cpp/`)、`BuildLinux` はビルドごとに Mono を明示するようにした。IL2CPP のプレイヤーでもバッチ6本が全緑でハッシュは Mono と同一。Android (ARM64) での確認は S5 に残る。
14. (2026-12-15 追記) Windows ビルドも Linux 上の wine で確認した (バッチ6本が全緑、ハッシュは Linux と同一)。実機の Windows では未確認。
15. (同上) Android 実機 (motorola edge 40 neo) でも確認した。`BuildPlayer.BuildAndroid` (IL2CPP / ARM64 / Development、INTERNET 権限を強制) で作った APK で、バッチ6本が全緑、ハッシュは他と同一、スクショも通った。実機用に `scripts/android-bridge-launch.sh` を追加した。端末ではアプリを2つ同時に動かせないため、BatchCheck のスクショをプロセス B の起動前に移した (仕様の変更ではなく順序の調整)。Unity に Android モジュール (Android Build Support、SDK/NDK、OpenJDK 17) を入れた。
16. (2026-12-15 追記) S3 は「境界とモック」を先に作る方針 (A) で進めた。SLM の答えは助言に限り、ゲーム状態に適用しない (適用するとリプレイに応答ログが必須になるため)。描写は 1〜200 文字・制御文字と `<` `>` なし、解釈ヒントは `{"axis":-1〜15,"direction":"up|down|none"}` のみ許可し、外れたらテンプレートの答えに差し替える。タイムアウトは 6 秒。実モデルは手元に 0.5B の GGUF がなく未組み込み (`~/aozora-slm` は約 400 万パラメータの文字単位モデルで重みなし)。`StatuteCity.Slm.dll` も `sync-unity-plugins.sh` でコピーする。
17. (2026-12-15 追記) S4 は、手順を `scripts/ci/run-checks.sh` に集約し、ワークフローはそれを呼ぶだけにした (手元と CI で同じ手順になる)。全ジョブをセルフホストにした (GitHub ホストランナーは 2026-12-15 に課金エラー「アカウントの支払い失敗または利用上限」でジョブが開始されなかったため。アカウントの Billing の確認が必要)。バッチ検査は `--with-slm --require-screenshot` で流す。fork 由来の PR では Unity ジョブを動かさない。ランナーはこちらでは登録していない (常駐してワークフローのコードを実行するため、登録はユーザーの判断)。
18. (2026-12-15 追記) S5: 成果物は debug キーで署名したテスター配布用。リリース版 (非 Development) にはブリッジがなく、モバイルでは `-bridge` を渡しても Development Build 以外では起動しない (設計書 §6 の `-bridge` による起動はデスクトップだけの扱いに変更)。このため実機のバッチ検査レポートは、同じコミットの Development APK で取る。リリース版にも INTERNET 権限が付いている (ブリッジのコードがソケットを使うため Unity の自動判定で付く)。GitHub Release は下書きで作ってあり、公開はしていない。`gh release create` は短縮ハッシュを `--target` に受け付けない (完全な SHA が要る)。
