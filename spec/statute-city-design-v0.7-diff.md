# 設計書 v0.7 差分ノート (2026-12-17、v2.1追記)

正本canvas「Statute City 設計書」は v0.7 に更新済み。v0.6からの差分は以下のみ:

1. SLM実モデル完成までの代替として Gemini API (gemini-3.5-flash-lite) をSLM層に差し込む方針を採決 (§7に追記)。ISlmProvider不変・実装のみ差し替え・決定論コア無傷
2. W2以降の残要素の詳細仕様は別ファイル spec/statute-city-w2-spec-v2.1.md (canvas「Statute City W2拡張仕様書 v2.1」が正本) に切り出し。v2.1では実装 (commit f35f8d6) に合わせ §4.5 キャプチャ減衰係数 1080→750 (900*5/6)、§2.8 基準文「6秒超過でモック」に訂正

矛盾時はcanvas正本が上位。
