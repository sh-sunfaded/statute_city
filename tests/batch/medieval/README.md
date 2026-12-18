# 中世版バッチ検査シナリオ

`rulesetId` と `stateVersion` を明示した中世版シナリオ。`tests/batch/` の旧8本は変更しない。各ファイルは別プロセス2回の `stateHash` 一致を検査し、`--with-slm` 指定時は叙述と解釈の前後でハッシュ不変を検査する。`stateHash` は中世状態の正規JSONから計算した固定期待値とする。

| ファイル | 検査 |
|---|---|
| `m01-normal.json` | 通常進行と20ターン終了 |
| `m02-fiscal-market.json` | 財政、信用、商業、通商、交通 |
| `m03-fire-repair.json` | 建築防災、治安、住宅、技術 |
| `m04-water-environment.json` | 水、衛生、環境、資源動力 |
| `m05-craft-guild.json` | ギルド、土地利用、救貧、文化、技術 |
| `m06-ending-path.json` | 終了判定とエンディング |
| `m07-separate-repro.json` | 別プロセス再現一致 |
| `m08-slm-immutable.json` | SLM呼出し前後の状態ハッシュ不変 |
