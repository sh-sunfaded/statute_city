# Statute City

[English](README.md) | 日本語

建物を置く代わりに、法律を書いて街を動かすターン制の都市シミュレーションです。Unityで作っています。

「工場の排出規制を強化する。」のように普通の日本語で条文を書くと、ゲームが内容を読み取り、街に反映します。法律を重ねるほど街や経済は歪んでいき、その偏りによって結末が変わります。

> **開発中です。** 完成版はまだ公開していません。

- 条文の入力は日本語だけです。画面は日本語と英語に対応しています。
- 街への影響はAIを使わずに計算するので、同じ条件で同じ法律を書けば同じ結果になります。
- 街の描写文には、任意でGemini APIを使えます。キーがなければ定型文になり、そのまま遊べます。

## 開発環境で動かす

.NET SDK 8とUnity 6000.3.28f1が必要です。

```sh
git clone https://github.com/sh-sunfaded/statute_city
cd statute_city
dotnet test
./scripts/sync-unity-plugins.sh   # ゲームの計算部分をUnityに取り込む
```

そのあと、Unity Hubで `unity/StatuteCity` を開いて再生します。`src/` を変更した時は、`sync-unity-plugins.sh` をもう一度実行してください。

## 構成

| パス | 内容 |
|---|---|
| `src/StatuteCity.Core/` | 条文の解釈と街の計算。Unityに依存しません |
| `src/StatuteCity.Slm/` | 描写文の生成(Geminiと定型文) |
| `src/StatuteCity.Bridge/` | 自動テストからゲームを操作するためのローカルAPI |
| `unity/StatuteCity/` | Unityプロジェクト |
| `data/` | 調整値、キーワード、結末のデータ |
| `spec/` | 設計書 |

使っている素材の一覧は[docs/assets.md](docs/assets.md)にあります。

## ライセンス

[MPL-2.0](LICENSE)
