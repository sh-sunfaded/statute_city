---
name: statute-city-proto-prompt
title: "Statute City プロトタイプ実装プロンプト v1.0"
type: text/markdown
---

# Statute City プロトタイプ実装プロンプト v1.0 (2026-12-18)

このプロンプトは、AIコーディングエージェントにそのまま渡して Statute City のUIプロトタイプを実装させるためのもの。正本はこのcanvas。repo `sh-sunfaded/statute_city` の `spec/` にも同期済み。

---

## プロンプト本文 (ここから下をそのまま渡す)

あなたは Unity 6.3 LTS (.NET 8) で動くゲーム「Statute City」のUIプロトタイプを実装する。方針: プロトタイプで最重要なのはUIで、「机の上の書類と広げた地図」という見た目を前作から深く引き写す。

### 必読の参照 (この順で読むこと)

1. repo `sh-sunfaded/statute_city` の `spec/statute-city-ui-spec-v1.0.md` (UI詳細設計書 v1.0。正本。画面構成・配色・タイポ表・コンポーネント詳細・レイアウト数値・アセット対応表・検査チェックリストをすべて含む)
2. repo `sh-sunfaded/statute_city` の `spec/design-v0.8*.md` (設計書 v0.8 と差分ノート群。§12 UI方針、§11 調査ループ6〜9統合と D1〜D5 決定を含む)
3. repo `sh-sunfaded/imperial-decree` の `docs/SPEC.md` §12、`docs/DECISIONS.md`、`src/ui/theme.ts`、`src/ui/styles.css`、`src/ui/desk/deskConstants.ts`、`src/ui/panels/`、`docs/screenshots/01〜17` (権利は本人に属するのでUI・配色・素材の流用はフリー。数値まで引き写す)

### 決定済み事項 (2026-12-18 採決、変更禁止)

- D1: 台帳16軸は重要度3層に階層化。即時=財政/治安/脱法閾値、要確認=経済/社会、詳細=折りたたみ
- D2: 脱法イベント時は新聞パネルの演出を停止して警告UIを強調するだけ。朱判子の押印演出は維持。机全体のモノクロ化はしない
- D3: ゾーン地色 (categoryTint) は手動パレット固定。隣接対比の自動割り当ては後続
- D4: 反復演出は5ターン以降スキップ可 (JSONの調整値として実装)
- D5: 媒体別書体。新聞パネルは見出しも本文も Noto Serif JP、書類パネルの条文入力は Noto Sans JP

### 技術制約

- Unity 6.3 LTS + .NET 8。書類風UIは uGUI (Canvas) で作る。IMGUI は既存の SLM 帯など現行部分のみに残す
- リリースビルドの `stripEngineCode` は 0 のまま (1にするとIMGUIが全消去される事故があったため)。uGUI がリリースでも描画されることをスクショ検査で確認する
- 横画面のみ許可、縦回転は無効。セーフエリアは現行 UiMetrics を維持。実機は edge 40 neo 横20:9 想定、1280px未満相当で2列+タブ、1100px未満で1列+タブ (モバイル横は3列のまま文字を小さくする案も許容、実機で決める)
- 無料アセットのみ: Asset Store 無料 + CC0/OFL のみ。候補は UI詳細設計書のアセット対応表どおり (TextMeshPro, Kenney UI Pack / Fantasy UI Borders / Particle Pack, DOTween, ambientCG, Noto Serif/Sans JP)。有料アセットは買わない。ライセンス本文を Assets 内に同梱し docs/assets.md と一致させる
- 配色は theme.ts から写植 (desk #3B2A1A / paper #E8DCC0 / ink #2B1D0E / 朱 #A63A2E ほか低彩度8色 + categoryTint)。新聞パネルは -0.6° 傾ける、見出し23px。朱判子ボタンは72px、1000ms のドン押印をDOTweenで。紙パネルは3層グラデ+影
- レイアウト数値は deskConstants.ts から写植 (focus 350ms / フェード400ms / 「動きを減らす」時120ms・200ms、文字スケール 1/1.15/1.3、45fps自動調整)。モーションは最小限で「動きを減らす」設定を実装
- 色覚多様性: ゾーン識別は色+形状+テキストラベル併用。凡例は色見本+名称の2重表記、警告は色だけでなく文言でも伝える
- 移行: CityView の自前メッシュ地図は uGUI 地図へ、SlmPanel は新聞風パネルへ。`stripEngineCode=0` を維持すること

### 実装する画面 (3カラム机レイアウト)

ヘッダ52dp / 左=書類パネル (条文入力、D5でSans) / 中央=地図 (ゾーンタイル、グリフ、ゾーン名) / 右=新聞パネル (masthead/見出し/2段組本文) + 台帳16軸 (D1の3層) + 右上HUD。脱法イベント時の警告UI (D2) も作る。

### 検収 (Definition of Done)

- バッチ8本すべて緑 + stateHash 不変 (UI改修でゲームロジックの決定論を壊していないこと)
- スクショ目視チェックリスト (UI詳細設計書 §9): 3ゾーン名・16本重みバー・右上HUDが重ならず読める、紙パネル上に配置されている、uGUIがリリースビルドでも描画される
- 実機 edge 40 neo 横画面で確認
- ライセンス同梱の確認

以上。わからないことがあれば設計書を必ず確認してから実装すること。設計書と矛盾する実装はしないこと。

---

## メモ (プロンプトの使い方)

- このプロンプトは Codestral 等のコーディングエージェントに渡す想定。渡すときは「プロンプト本文」のコードフェンス内だけを抜き出す
- 参照repoが読めない環境では、このcanvasの内容と spec の主要数値をプロンプトに展開して渡す
- 変更履歴はこのcanvasの末尾に追記する

- 2026-12-18: v1.0作成。D1〜D5決定済み (2026-12-18) を反映済み
