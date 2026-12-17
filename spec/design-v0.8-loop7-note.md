# 設計書 v0.8 差分ノート: 調査ループ7 (2026-12-17)

テーマ: UI/グラフィック面。rinka 経由 Semantic Scholar の代替経路 (Scholar Gateway 枠は 2027-01-01 リセットまで枯渇)。結果は Semantic Scholar 由来。

## クエリと件数

1. diegetic interface game document UI legibility → 26 件
2. serif typography screen reading comprehension legibility → 73 件
3. colorblind accessible game map visualization palette → 48 件 (地図特化は薄く空振り気味)
4. skeuomorphic paper interface game realism usability → 約 5180 件 (ノイズ多め、ほぼ空振り)

## フック (反映先: UI詳細設計書 §1・配色節・§4)

1. diegetic UI は RPG の没入を上げる (Rosyid et al. 2021, S2論文ページ)、VR では diegetic/non-diegetic に場面ごとの長短 (Köhle et al. 2021, DOI 10.1007/978-3-030-85613-7_1)、Hou 2026「But」(game-style UI を見せかけのエージェンシーの形式殻に, DOI 10.1145/3829341.3849991)
2. 画面読解でセリフ/サンセリフ差あり (Millhagen et al. 2026, DOI 10.1080/0144929x.2026.2678378) が、セリフ有無より「慣れ」が効く (Ho Sang & Petrarca 2026, DOI 10.34314/nm4n3852) → Serif は masthead/見出し寄りに限定、本文は Sans へ。Bionic Reading (Možina et al. 2025, DOI 10.1177/21582440251376158) は不採用メモ
3. 色覚多様性: 色単独に頼らずアイコン/ラベル/パターン併用 (Sharma 2023, Nelli 2024 Color Quest, PLoS ONE) → 配色節に「色+形状+ラベル併用」を追記
4. 抽象度はスペクトルで設計 (2025, DOI 10.1007/978-3-319-95162-1_31)、「机の上の書類」メタファーの抽象度の根拠。LLM×タンジブルUI fact-checking ゲーム (Tang & Singha 2024 A Mystery for You, CHI EA) は新聞インタラクションの先行例

## 検査

編集した設計 canvas 2 枚に kensa 相当の機械検査 (python3 不在のため grep 代替: emダッシュ/簡体字/全角英数/句読点重複)。全項目 0 件クリア。

正本は設計 canvas「Statute City 設計書 v0.8」§11 および canvas「Statute City UI詳細設計書 v1.0」§1・配色節・§10。
