# 素材と出典 (assets.md)

方針 (設計書 v0.8 §12 / UI詳細設計書 v1.0 §7): **Asset Store の無料アセットと CC0 / OFL のみ**。ライセンスが不明な素材は使わない。有料アセットは購入しない。導入した素材のライセンス本文は `unity/StatuteCity/Assets/StatuteCity/Resources/Licenses/` に同梱する (Resources に置くのでビルドにも入る)。この表とそのフォルダの中身は一致させる。

## 使用中

| 素材 | 用途 | 入手元 | 版・取得日 | ライセンス | 同梱ライセンス | Assets 内の場所 |
|---|---|---|---|---|---|---|
| Noto Serif JP (Light 300 / Regular 400 / Bold 700) | 新聞の見出しと本文 (D5)、台帳の値、判子の「令」、地図のゾーン名、題字 | github.com/notofonts/noto-cjk `Serif/SubsetOTF/JP/` (main) | 2026-12-18 取得 | SIL Open Font License 1.1 | `Licenses/OFL-Noto.txt` | `Assets/StatuteCity/Fonts/NotoSerifJP-*.otf` |
| Noto Sans JP (Regular 400 / Medium 500) | 条文入力 (D5)、ラベル、注記、ボタン | github.com/notofonts/noto-cjk `Sans/SubsetOTF/JP/` (main) | 2026-12-18 取得 | SIL Open Font License 1.1 | `Licenses/OFL-Noto.txt` | `Assets/StatuteCity/Fonts/NotoSansJP-*.otf` |
| ambientCG Wood066 (Color マップのみ、1K JPG) | 机の木目 (暗く着色して敷く) | ambientcg.com/view?id=Wood066 | 2026-12-18 取得 | CC0 1.0 Universal | `Licenses/CC0-1.0.txt` | `Assets/StatuteCity/Resources/Ui/Desk/Wood.jpg` |
| 建物の絵記号 5種 (residential / tenement / market / granary / workshop) | 地図 (D13 では地形模型の建物の箱の側面テクスチャ) と凡例 | 前作 imperial-decree `src/ui/map/glyphs/buildingGlyphs.ts` (本人作、CC0) を 96px の PNG に変換 | 2026-12-18 | CC0 1.0 Universal | `Licenses/CC0-1.0.txt` | `Assets/StatuteCity/Resources/Ui/Glyphs/*.png` |
| TextMesh Pro (com.unity.ugui 2.0.0 に同梱) と TMP Essential Resources | 文字描画 (SDF)、TMP Settings・シェーダー | Unity 公式パッケージ (エディタ同梱) | 2.0.0 | Unity Companion License (Unity 公式パッケージ) | パッケージ側の LICENSE.md | `Packages/manifest.json`、`Assets/TextMesh Pro/` |
| LiberationSans (TMP Essential Resources に含まれる) | TMP の既定フォント (日本語フォントが読めなかったときの最後の代替のみ) | TMP Essential Resources | 2.0.0 | SIL Open Font License 1.1 | `Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt` | `Assets/TextMesh Pro/Fonts/`、`Assets/TextMesh Pro/Resources/Fonts & Materials/` |

フォントの加工: 同梱サイズを抑えるため fontTools (pyftsubset) で JIS X 0208 の全文字 (第1・第2水準漢字と記号) とかな・英数・約物・矢印・図形記号に絞ったサブセットにした (OFL 1.1 は改変と再配布を許す。フォント内の名前表は変えていない)。条文に JIS X 0208 外の漢字を書くと豆腐 (□) になる。文字集合は `scripts/font-subset.sh` で再現できる。D10 (UI の日英切替) で必要な半角英数 U+0020〜U+007E は既に文字集合 (`scripts/font-subset-chars.py`) に含まれており、同梱の5本すべてに全 `ASCII` グリフがあることを確認したので再サブセットは不要だった。

## 自作 (外部素材なし)

| 表現 | 作り方 | ファイル |
|---|---|---|
| 紙 (3層グラデ・横罫・影)、判子の面 (放射グラデ)、印影、pips、警告の三角、机のビネット | 前作 styles.css の値をコードで描いたテクスチャ (`PaperArt`) | `Assets/StatuteCity/Scripts/Ui/PaperArt.cs` |
| 押印・フェードのアニメーション | 自作の小さなトウィーン (DOTween の代わり。UI詳細設計書 §7 2026-12-18) | `Assets/StatuteCity/Scripts/Ui/Tweens.cs` |
| 木目 (ambientCG が無いときの代替) | 前作 `.desk` の繰り返しグラデを描画 | `PaperArt.Wood` |
| 朱肉の輪と滲み (押印の印影、本格机UI試作 D6) | Perlin ノイズで縁を揺らした輪とにじみをコードで描画 | `PaperArt.InkRing` / `PaperArt.InkBleed` |
| 3D の机・紙の厚みと落ち影・ランプの光・奥行きのぼかし (D6) | ワールド空間の Canvas を机の面に寝かせ、パースカメラで見る。光とぼかしは自作のイメージエフェクト (ビルトイン `RP` の OnRenderImage、リアルタイム影なし) | `Scripts/Ui/DeskStage.cs`、`Scripts/Ui/DeskLens.cs`、`Resources/Ui/Shaders/DeskLens.shader` |
| 効果音 3種 (押印・紙めくり・タブ切替、D6) | numpy で合成した自作音 (外部の録音・素材なし)。作者がCC0で提供 (`Licenses/CC0-1.0.txt`)。`python3 scripts/make-sounds.py` で同じ波形を再生成できる (乱数の種は固定) | `Resources/Ui/Sounds/stamp.wav` / `paper.wav` / `tab.wav`、`scripts/make-sounds.py` |
| 地形模型 (ジオラマ、D13) | 机の上の台座 (Wood066)、3ゾーンの板・道路・水路・建物の箱 (Unity プリミティブ相当の自作メッシュ) とブロブ影 (実行時生成の 64px テクスチャ)。Unlit の自作シェーダー `Diorama.shader` と頂点色の焼き込みライティング。建物の側面テクスチャは上のグリフ PNG 5種を流用。建物記号17種のパス定義と配置・区画・道路・河川のロジックは前作 imperial-decree (本人作、CC0) の `src/ui/map/` から移植 (コードは Unity 用の C# で新規) | `Scripts/Ui/MapDiorama.cs`、`DioramaLayout.cs`、`DioramaArt.cs`、`DioramaGlyphs.cs`、`DioramaPrng.cs`、`Resources/Ui/Shaders/Diorama.shader` |

## 候補のまま未導入

| 素材 | 理由 |
|---|---|
| DOTween (Asset Store 無料) | Asset Store からの取得はプレイヤーのアカウントが要り自動化できないため、同じ数値の自作トウィーンにした (2026-12-18 ユーザー決定) |
| Kenney UI Pack / Fantasy UI Borders / Particle Pack (CC0) | 紙・額縁・ボタンはコードで描けたため P0 では不要。判子の煙・紙吹雪は未実装 |
| Kenney の効果音 (Interface Sounds / Impact Sounds、CC0) | 本格机UI試作 (D6) で候補にしたが、この環境から kenney.nl の取得が拒否された (HTTP 403)。設計書 §11 D6 の「CC0」は自作音のCC0提供で満たし、上の自作3種で代替した (2026-12-18)。後で差し替えるときは同じファイル名で置き換え、この表を更新する |
| EmojiOne のスプライト (TMP Essential Resources に含まれる) | ライセンスの記載が不明確なため使わない。TMP Settings の既定スプライトから外し、`Assets/TextMesh Pro/` から削除した (2026-12-18) |
