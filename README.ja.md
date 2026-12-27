# Statute City

[English](README.md) | 日本語

「Statute City」は開発中のUnityゲームです。プレイヤーが法律を箇条書きで記述し、それを解釈して都市開発シミュレーションと官僚マネジメントをターン制で進めます。

## 実装されているもの

- `UnityEngine` に依存しない決定論の `C#` コア
- `127.0.0.1` だけで待ち受ける `Bearer` 認証付きの検査ブリッジ、ヘッドレスホスト、バッチ検査
- `Linux`、`Windows`、`Android` 用のUnityビルドスクリプト
- テンプレートへフォールバックする助言用の `SLM` 層。決定論のゲーム状態を直接変えるものではありません

完成したリリースではなく、開発中のスナップショットです。検証範囲と残りの作業は [HANDOVER.md](HANDOVER.md) にあります。

## ドキュメント

- [設計書 v0.10](spec/statute-city-design-v0.10.md)
- [W2仕様書 v2.1](spec/statute-city-w2-spec-v2.1.md)
- [検査ブリッジ](docs/s2-bridge.md)
- [SLM層](docs/s3-slm.md)
- [CI](docs/s4-ci.md)と[Androidビルド](docs/s5-android.md)

## コアのテスト

```sh
dotnet test
```

## ライセンス

[MPL-2.0](LICENSE)
