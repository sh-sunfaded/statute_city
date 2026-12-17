# 設計書 v0.8 差分ノート: 調査ループ9 (2026-12-17)

テーマ: 色設計 / アニメーション / HUD情報階層 / Papers Please実験群。前半2クエリは rinka 経由 Semantic Scholar、同サイトの rate limit 後は web 検索に切替。

## クエリと件数

1. Okabe Ito categorical palette colorblind map legend → 初回 0 件 (空振り)。短縮して colorblind safe palette data visualization categorical → 58 件 (Semantic Scholar)
2. game UI animation motion player comprehension → 158 件 (Semantic Scholar)
3. serious game HUD information hierarchy load → web 検索 (Semantic Scholar rate limit のため)
4. document bureaucracy game player experiment cognitive load → web 検索

## フック (反映先: UI詳細設計書 §1・配色節)

1. Li et al. 2023 (Journal of Vision, DOI 10.1007/s12650-022-00905-z): 隣接カテゴリの色割り当て最適化 → ゾーン地色は隣接対比を考慮。Zheng et al. 2022 (DOI 10.1007/s41095-021-0258-0): クラス識別のユーザー実験でSOTA同等。Jing et al. 2024 (STAR Protocols, DOI 10.1016/j.xpro.2024.103062)
2. Normoyle & Jörg 2018 (DOI 10.1002/cav.1731): アニメーションはプレイヤー知覚に影響 → 演出最小限、「動きを減らす」維持。Luna et al. 2025 CHI (DOI 10.1145/3706598.3713678): 視覚以外のキューも併用。Peng 2025 (DOI 10.54254/2755-2721/2025.ld28097): UIの感情デザインが意思決定を深める
3. npj Heritage Science 2025 (DOI 10.1038/s40494-025-02133-8): CLT基盤の3層注釈モデルで認知過負荷を軽減 → 台帳16軸を重要度3層に階層化
4. FDG 2025 (DOI 10.1145/3723498.3723797): Papers Please + 日記プロンプトで批判的意識。Morrissette 2017 (Game Studies): 官僚制の「鉄の檻」、倦怠感が肝 → 反復UIは退屈さも演出

## 検査

編集した設計 canvas 2 枚に kensa 相当 (python3 不在のため grep 代替) を実施、全項目 0 件クリア。

正本は設計 canvas「Statute City 設計書 v0.8」§11 および canvas「Statute City UI詳細設計書 v1.0」§1・§10。
