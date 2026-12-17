# 机の UI (uGUI) 実装メモ

UI詳細設計書 v1.0 (2026-12-18 改訂) と決定 D1〜D5 の実装。前作 imperial-decree の theme.ts / styles.css / deskConstants.ts / panels の値を写した。正本は設計書で、ここは実装の読みと検査手順の記録。

## 構成

| ファイル (`unity/StatuteCity/Assets/StatuteCity/`) | 内容 |
|---|---|
| `Scripts/Ui/DeskView.cs` | カメラ・Canvas (Screen Space - Camera)・ヘッダ52と右上HUD・3列/2列+タブ/1列+タブの配置・トースト・演出スキップ (D4)・性能の自動調整 |
| `Scripts/Ui/DocumentPanel.cs` | 左: 条文入力 (Noto Sans JP, D5)、RIA見込み (Engine.Preview。状態を変えない)、残り字数、朱判子 72 と押印 1000ms |
| `Scripts/Ui/MapPanel.cs` | 中央: 3ゾーンのタイル (地色は手動固定 D3)、グリフ、ゾーン名 (タイル上部)、指標と解釈、凡例 (色見本+グリフ+名称) |
| `Scripts/Ui/NewspaperPanel.cs` | 右上: -0.6°、masthead + 二重線、見出し23、2段組本文 (TMP の linked text)、脱法時の警告 (D2) |
| `Scripts/Ui/LedgerPanel.cs` | 右下: 台帳16軸の3層 (D1)、重みバー、脱法閾値の pips |
| `Scripts/Ui/UiTheme.cs` / `DeskConstants.cs` | 配色・書体サイズ / レイアウトと演出の数値 |
| `Scripts/Ui/PaperArt.cs` | 紙・影・判子・pips・警告の三角などのテクスチャをコードで描く |
| `Scripts/Ui/Tweens.cs` | DOTween の代わりの小さなトウィーン |
| `Scripts/Ui/UiSettings.cs` | 動きを減らす・文字スケール・配置 (PlayerPrefs) と `Resources/Ui/ui-tuning.json` |
| `Editor/UiAssetSetup.cs` | フォントアセット (動的 SDF) の作成とテクスチャの取り込み設定。BuildPlayer が毎回呼ぶ |

`CityView` (自前メッシュの地図) は使わなくなった。`SlmPanel` は描写の帯とトーストを机 (新聞・紙のトースト) に渡し、設定画面 (IMGUI) だけを残した。設定画面に「動きを減らす」「文字 1/1.15/1.3」「配置 自動/3列/2列/1列」を足した。

## 決定の読み

- D1: 即時 = 財政 (軸0)・治安 (軸5)・脱法閾値 (有効条文数/15 の pips と脱法回数)。要確認 = 経済 (1 金融・9 商業産業・11 外交通商・12 雇用労働) と社会 (6 福祉・8 人口住宅・13 社会保障)。詳細 = 残り7軸 (2・3・4・7・10・14・15) を折りたたみ。**経済・社会への軸の振り分けは軸名からの解釈**。折りたたみ中も7本は小さな縦バーで見せ、16本のバーが常に見える (§9 の検査項目)。
- D2: 直前のターンに脱法が発火していると、新聞の紙のフェードを止め、見出しの上に警告 (警告色の枠・三角の印・文言) を出し、サブ見出しを隠して場所を空ける。押印演出は変えない。机のモノクロ化はしない。
- D3: 住宅 = housing #D9C9A3、商業 = economy #C9AD7A、工業 = infrastructure #B8B39A。前作に「工業」がないので、工業は infrastructure の地色にした (読み)。
- D4: `ui-tuning.json` の `repeatSkipFromTurn` (5) 以降、押印・紙のフェード中は机全体がタップを受け、タップで演出を終わらせる (右下に「タップで演出を省略」)。
- D5: 新聞はすべて Serif (見出し Bold、本文 Light)、条文入力は Sans。
- 残り字数: コアには条文の長さの上限がないので、UI 側の目安として `ui-tuning.json` の `statuteCharLimit` (200) を超える行は押印させない。**200 は仮の値**。
- 地図: 指標が初期値の何倍かでグリフの数 (1〜12) を決め、1.25 倍以上で密な記号 (長屋・倉庫) に替える。このターンに増えた分は薄く (0.45、普請中)。

## 検査の手順

```
# 1. フォントアセットと TMP の準備 (初回のみ。TMP Essentials は Assets/TextMesh Pro に入れてある)
Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.UiAssetSetup.Run
# 2. 開発版・リリース版でバッチ8本 + スクショ
UNITY=... scripts/ci/run-checks.sh linux
UNITY=... scripts/ci/run-checks.sh linux-release
```

- `-batchmode` のプレイヤーには窓がなく Screen が 640x480 を返すので、机は仮想画面 (既定 1280x720、拡大率 1) に配置し、カメラはその大きさのテクスチャに描く。`-deskWidth 2400 -deskHeight 1080 -deskScale 2.5` で edge 40 neo 相当 (960x432dp、1列+タブ) を撮れる。
- 撮影の確認用に `-uiTextScale 0|1|2`、`-uiLayout 0..3`、`-uiReduceMotion` で設定を一時的に上書きできる (保存しない)。
- バッチでは演出は即座に終わる (スクショが途中のフェードを写さないため)。
- この環境には .NET 8 ランタイムがなく .NET 10 だけなので、BatchCheck と dotnet test は `DOTNET_ROLL_FORWARD=Major` で動かした。

## 未実装・未確認

- 結果スタック (ResultStack、紙の束をめくる 3段) は未実装。
- 判子の煙・紙吹雪 (Kenney Particle Pack) と効果音は入れていない。
- 実機 (motorola edge 40 neo) での確認は未実施。2列+タブ/1列+タブと「3列のまま縮小」のどちらにするかは実機で決める (設定の「配置」で切り替えられる)。
- 条文入力の RIA 表示・押印のアニメーション・タブ切替はバッチ (ブリッジ経由で入力しない) では写らない。エディタか実機で触って確かめる。
