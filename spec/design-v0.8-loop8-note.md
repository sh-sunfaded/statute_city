# 設計書 v0.8 差分ノート: 調査ループ8 (2026-12-17)

テーマ: 他ゲームのUI (Papers Please / Beholder / シティビルダー / grand strategy)。rinka 経由 Semantic Scholar (結果は Semantic Scholar 由来)。

## クエリと件数

1. Papers Please game UX design bureaucracy → 40 件
2. Beholder surveillance game UI design analysis → 313 件 (Beholder特化は薄い、ほぼ空振り)
3. visual novel text UI readability display interface → 246 件 (ほぼ空振り)
4. city builder strategy game map UI readability → 4 件 (完全空振り)
5. grand strategy game UI information overload design → 80 件

## フック (反映先: UI詳細設計書 §1)

1. McKernan 2019 (Games and Culture, DOI 10.1177/1555412019893882)、Lohmeyer 2017 Press Start「Critical Making」(S2論文ページ)、Dubbelman 2017 DOI 10.1007/978-3-319-71027-3_27 (手続き反復=習熟と達成感) → 条文作成の反復UIは意図的に残す
2. Li 2026 DOI 10.62517/jike.202604203 (高負荷時は没入演出を抑え情報優先) → 脱法イベント時は新聞演出を止め警告UIに集中
3. Jin 2026 DOI 10.54254/2753-7064/2026.32673 (複雑すぎるUIは認知過負荷、単純すぎると没入低下) → 台帳16軸は情報を出しつつ低彩度でバランス維持
4. Silva et al. 2026 DOI 10.5753/sbgames_estendido.2026.25789 (UIローカライズの文化差)
5. 空振り3本 (Beholder監視UI・シティビルダー地図UI・VN本文UI) は差別化余地として記録

## 検査

編集した設計 canvas 2 枚に kensa 相当 (python3 不在のため grep 代替) を実施、全項目 0 件クリア。

正本は設計 canvas「Statute City 設計書 v0.8」§11 および canvas「Statute City UI詳細設計書 v1.0」§1・§10。
