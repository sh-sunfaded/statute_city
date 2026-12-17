# 設計書 v0.8 差分ノート (2026-12-17)

正本canvas「Statute City 設計書」は v0.8 に更新済み。v0.7からの差分は §12 (UI方針) の新設のみ:

1. UIは前作「勅令都市」(repo sh-sunfaded/imperial-decree) の「机の上の書類と、広げた地図」を積極踏襲する。前作は自作で権利が本人に属するため流用はフリー。配色 (desk #3B2A1A / paper #E8DCC0 / ink #2B1D0E / 朱 #A63A2E ほか低彩度パレット)、書体 (Noto Serif JP / Noto Sans JP, OFL)、朱色の判子ボタン、測量図風マップ、台帳レイアウトを写す
2. Unity の無料アセットを積極活用する。Asset Store の無料アセットと CC0/OFL 素材のみ使用し、ライセンスファイルは Assets 内に同梱、一覧は docs/assets.md に記録。候補: TextMesh Pro (公式無料), Kenney UI Pack / Fantasy UI Borders / Particle Pack (CC0), DOTween (無料), ambientCG テクスチャ (CC0), Noto 系フォント (OFL)。有料アセットは購入しない
3. 書類風UIは uGUI (Canvas) で実装する。リリースビルドの stripEngineCode は 0 のまま。W2仕様書 §9 のスクショ検査と連動して見た目を検収する

矛盾時はcanvas正本が上位。
