# バッチ検査シナリオ

S1仕様書§13・設計書§6のバッチ検査6本と、W2仕様書 v2.0 §3 で加えた歪み2種の検証2本 (計8本)。`BatchScenarioTests` がコアを直接呼んで検査し、`StatuteCity.BatchCheck` (S2) が同じファイルを検査ブリッジ経由で流す。判定は両者とも `ScenarioChecker` で行う。`separateProcess: true` のシナリオは別プロセスでもう一度流してハッシュを比べる。

| ファイル | 検査 |
|---|---|
| `01-normal.json` | ①正常系: 重みの蓄積 (ターン単位の減衰、否定表現の既知の誤読を含む) |
| `02-loophole.json` | ②脱法: 有効条文16本目で1回、20本目で再発火 |
| `03-hierarchy.json` | ③階層上書き |
| `04-sunset.json` | ④サンセット期限切れ |
| `05-ending.json` | ⑤エンディング分岐 (最近傍の参照点ID) |
| `06-reproducible.json` | ⑥別プロセス再実行一致 (`separateProcess: true`) |
| `07-rule-distortion.json` | ⑦ルール歪み: 重みがゾーンの解釈厳格度を動かす。曖昧さで係数が増える |
| `08-economic-distortion.json` | ⑧経済歪み: 財政軸の重みが+300以上で効果が1.5倍になる |

## 形式

```json
{
  "name": "normal",
  "description": "...",
  "seed": 42,
  "turns": [["条文1", "条文2"], ["条文3"]],
  "expect": {
    "turn": 4, "runEnded": false, "endingId": null, "loopholeCount": 0, "validCount": 5,
    "w": [16個の整数],
    "strictness": [3ゾーンの解釈厳格度], "indicators": [3ゾーンの指標],
    "statutes": { "s1-1": { "isValid": false, "invalidReason": 2 } },
    "stateHash": "canonical JSONのSHA-256 (小文字16進)"
  }
}
```

`turns` の各要素が1回の `/law` (1ターン) に当たる。`expect` のうち `stateHash` 以外は省略できる。`statutes` のフィールド名は canonical JSON のキーと同じ。

## 期待ハッシュの更新

`stateHash` は `data/*.json` の内容にも依存する。辞書や調整値を変えて状態が変わった場合は、変化が意図どおりであることを確認してから次で再計算する:

```
dotnet run --project tools/StatuteCity.Runner -- tests/batch/01-normal.json
```
