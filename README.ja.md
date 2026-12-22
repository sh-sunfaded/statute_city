# Statute City

[English](README.md) | 日本語

2週間スプリント (2026-12-14〜12-29) で制作するUnityゲーム「Statute City」のリポジトリ。
プレイヤーが法律を箇条書きで自由記述し、それを解釈して都市シミュレーションに適用する、都市開発シミュレーション × 官僚マネジメント (ターン制)。

## ドキュメント
- `HANDOVER.md` — 引き継ぎメモ (現在の状態、ローカルでの次の作業、未決の判断)
- `spec/statute-city-design-v0.6.md` — 設計書 v0.6 (正本canvas「Statute City 設計書」の鏡写し。ステージ構成S1〜S5まで明確化済み)
- `spec/statute-city-s1-core-spec.md` — S1厳密仕様書 (決定論コア v1.0。正本canvas「Statute City S1 厳密仕様書」の鏡写し)
- `duet/duet-brief.md` — duet用ブリーフ
- `duet/statute-city-v0.4-duet-result.md` — duetストレステスト結果 (設計書v0.4対象、v0.5で反映済み)

## S1 決定論コア

- `src/StatuteCity.Core/` — 純C#の決定論コア (netstandard2.1 + C# 9、UnityEngine非依存、asmdef同梱)
- `data/` — `balance.json` (調整値)・`keywords.json` (キーワード辞書)・`endings.json` (参照点12 + 隠し4、暫定座標)
- `tests/StatuteCity.Core.Tests/` — 単体・性質テスト、`tests/batch/` — バッチ検査6本の入力と期待値
- `tools/StatuteCity.Runner/` — バッチシナリオを流して状態ハッシュを出すCLI
- `docs/s1-implementation-notes.md` — 仕様の解釈と追加の記録

```
dotnet test
```

## S2 検査ブリッジ

- `src/StatuteCity.Bridge/` — ゲーム内蔵のローカルHTTPサーバー (127.0.0.1のみ、Bearer認証、bridge.json)。UnityEngine非依存
- `tools/StatuteCity.BridgeHost/` — Unityなしでブリッジを起動するヘッドレスホスト
- `tools/StatuteCity.BatchCheck/` — ブリッジ経由でバッチ検査6本を流すCLI
- `unity/StatuteCity/` — Unity側の接続層 (起動・メインスレッド・スクショ・簡易ビュー・ビルドスクリプト)
- `docs/s2-bridge.md` — API・ステータスコード・実行方法

## ライセンス
MPL-2.0 (LICENSE参照)
