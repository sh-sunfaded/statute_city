# 設計書 v0.8 差分ノート: 調査ループ6 (2026-12-17)

テーマ: UI/プレイ体験「書類メタファーと信頼できない情報の反芻」。
Scholar Gateway 無料枠が枯渇した (コントロールクエリで確定、リセット 2027-01-01) ため、rinka 経由 Semantic Scholar の代替経路で 4 クエリを実施した (クエリは 5〜8 語の短さが鉄則)。

## クエリと件数

1. paperwork bureaucracy game player experience Papers Please → 23 件
2. misinformation game news literacy inoculation → 72 件 (長い版は 1 件のみ)
3. plain language law comprehensibility laypeople → 47 件
4. automation bias player reliance AI advisor game → 17 件

## フック (設計への反映先)

1. 書類ゲーム: Yap et al. 2015 player-side emergence (10.4018/IJGCMS.2015070101)、Çavuşoğlu & Çatak 2020 experiential spaces (10.1007/978-3-030-37643-7_19)、Kafer 2022 Gaming Borders (10.1215/00029831-9697057)、Ryabova 2021 invisible agency (10.1177/1555412014567229) → UI 詳細設計書 §1「机の上の書類」の学術的裏付け。invisible agency は官僚機構による歪み演出の根拠
2. 誤情報ゲーム: Leder et al. 2024 feedback exercises boost discernment (10.1037/xge0001603)、Abed et al. 2026 系統的マッピング 54 ゲーム (web シミュ/trivia 主流のギャップ)、Tang et al. 2025 Breaking the News (LLM が世論を演じる PvP, ACM HCII) → 新聞の三層情報+反芻の根拠、SLM 層が情報源になる設計の先行研究 (W2 §2)
3. plain language 法: Yeung & Leung 2015 (10.1558/IJSLL.V22I1.17224)、Ződi 2019 limits of plain legal language (10.1017/S1744552319000260)、Üveges 2022 ML で公式文書の難読箇所を検出 (10.2478/bjes-2022-0012) → 曖昧さ度メタ属性と RIA「当てにならない」設計 (§2) の根拠
4. AI 助言への依存: Cabitza et al. 2026 Calibrating Reliance (10.1609/aaai.v40i47.41457)、Maheshwary et al. 2025 Case 429 (CHI 2025) → RIA プレビューと SLM 助言は過信も不信も避ける提示に (W2 §2、§4.1)

## 検査

編集した設計 canvas 2 枚に対し kensa 相当の機械検査を実施 (python3 不在のため grep で代替: em ダッシュ/簡体字/全角英数/句読点重複)。em ダッシュ 1 件 (UI 詳細設計書 §1 の追記箇所) を検出し修正済み。全項目クリア。

正本は設計 canvas「Statute City 設計書 v0.8」§11 および canvas「Statute City UI詳細設計書 v1.0」§1。
