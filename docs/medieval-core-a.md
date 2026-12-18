# 中世都市コア 計画A 実装記録

## 概要

Statute City の中世都市拡張について、実装計画 v0.1 の計画A (タスクA1〜A9) を実施した記録。
中世版コアは新しい `Medieval*` 型とファイルだけで実装し、現行の `Constants.AxisCount=16`、
`Constants.ZoneCount=3`、`Engine`、`GameState`、`StateSerializer`、`MapDiorama`、`DioramaLayout`、
`data/keywords.json`、`data/endings.json`、`data/balance.json`、現行テスト、`tests/batch/` の8本と
期待stateHashは変更していない。コアは整数と既存の `FixedPoint` のみを使い、`float`、`double`、
`decimal`、`System.Random`、`Guid`、現在時刻、ソートしない辞書列挙、`GetHashCode` を使わない。

## ブランチと base commit

- ブランチ: `feat/medieval-city-core-a`
- base commit: `998c7c6144bfaaaee3748e4ea06629a447bd2f1b`
- main への直接 push と merge は行っていない。

## コミット一覧

- `ccbfc54776938f55bafccc944ea7e8eaaeb07ca2` A1: 中世版の定数と状態型を固定する
- `c7ec199f46107860678a80641e4967c716190231` A2: balance と地区データを読み込む
- `d512e1506694af91b254330da03143cff295a16d` A3: シードから初期都市を生成する
- `5a5c3626fc95eb300991d3ba64e362a106888883` A4: 正規JSONと状態ハッシュを固定する
- `8280ca42fabb503de47982318099e326b301f74b` A5: 条文を中世版16軸へ写像する
- `4e2c0f3fcbeb4156cd3ee611a07b165d73a99ac0` A6: 道路と水のネットワークを実装する
- `773bb992666c22dc10e01906e34db03654dc00f8` A7: 地価、人口、新築と用途転換を実装する
- `47dced581411e92b68e6896d90758f9e799c1710` A8: 老朽化、災害、修繕、因果記録、エンディングを完成させる
- `ab64c26065307e6d959fa3fa3e336d766dd5c93c` A9: 20ターンのgoldenと現行回帰を固定する

本ドキュメントの追加コミットはこの一覧の後に続く。

## タスク別 RED / GREEN 記録

基本コマンドは `DOTNET_ROLL_FORWARD=Major dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj --filter FullyQualifiedName~<テストクラス> --nologo`。
全テスト数は A1 開始前が 344 件、A9 完了後が 379 件、レビュー修正後が 380 件。

### A1 定数と状態型

- 対象: `MedievalConstants.cs`、`MedievalModel.cs`、`MedievalModelTests.cs`
- RED: `MedievalModelTests` を追加して実行。`MedievalConstants`、`MedievalState` などの型がなく CS0246 / CS0103 で失敗。
- GREEN: 定数と状態型、深い Clone、`InitialConstants_MatchApprovedShape`、`Clone_DoesNotShareMutableCollections` を追加。全 346 件通過。
- commit: `ccbfc54776938f55bafccc944ea7e8eaaeb07ca2`

### A2 A専用 balance と地区データ

- 対象: `MedievalCoreData.cs`、`Fixtures/medieval-balance.json`、`Fixtures/medieval-districts.json`、`MedievalCoreDataTests.cs`
- RED: `MedievalCoreDataTests` を追加。`MedievalCoreData` と fixture がなく失敗。
- GREEN: 8地区、重複ID、区画数48、合計384、負の費用、軸範囲の検証を追加。`FromJson_ReturnsEightApprovedDistricts`、`FromJson_RejectsDuplicateDistrictIds` を含め全 350 件通過。
- commit: `c7ec199f46107860678a80641e4967c716190231`

### A3 初期都市生成

- 対象: `MedievalCityGenerator.cs`、`MedievalModel.cs`、`MedievalCityGeneratorTests.cs`
- RED: `MedievalCityGeneratorTests` を追加。`MedievalCityGenerator` がなく失敗。
- GREEN: 河川・水路、道路、市場、井戸、橋、城下、道路と水のグラフ、区画、初期240棟、空き区画144、区画あたり1棟、安定IDを実装。`SameSeed_ProducesIdenticalCity`、`InitialCity_Has240BuildingsAnd144EmptyParcels`、`BuildingIds_AreStableWhenGenerationOrderChanges` を含め全 353 件通過。A4 完了後に比較を正規シリアライザへ統一。
- commit: `d512e1506694af91b254330da03143cff295a16d`

### A4 正規JSONと状態ハッシュ

- 対象: `MedievalStateSerializer.cs`、`MedievalStateSerializerTests.cs`、`Golden/medieval-city-seed4242.json`
- RED: `MedievalStateSerializerTests` を追加。`MedievalStateSerializer` と golden がなく失敗。
- GREEN: 固定フィールド順の正規JSON、SHA-256、読み込み検証、rulesetId と stateVersion の不一致拒否を実装。`CanonicalJson_HasStableFieldOrder`、`RoundTrip_PreservesHash`、`Restore_RejectsWrongRulesetOrVersion`、`LegacyHash_RemainsUnchanged` を含め全 357 件通過。golden hash は `e97e18d0ac23dd47bbda93b5ba7f220371a7549111743a08da2929b86bfefb6f`。
- commit: `5a5c3626fc95eb300991d3ba64e362a106888883`

### A5 条文解析と16軸写像

- 対象: `MedievalStatuteParser.cs`、`MedievalCoreData.cs`、`Fixtures/medieval-keywords.json`、`MedievalStatuteParserTests.cs`
- RED: `MedievalStatuteParserTests` を追加。パーサと keywords fixture がなく失敗。
- GREEN: NFKC、タグ、階層、期限、曖昧さ、ナッジ、優先度と順序の写像を実装。`Parser_MapsEveryApprovedAxisId`、`Parser_UsesPriorityThenOrdinal`、`Parser_AppliesHierarchyAndSunset`、`Parser_DoesNotReuseLegacyKeywordValues` を含め全 361 件通過。
- commit: `8280ca42fabb503de47982318099e326b301f74b`

### A6 道路と水のネットワーク

- 対象: `MedievalRoadNetwork.cs`、`MedievalWaterNetwork.cs`、`MedievalNetworkTests.cs`
- RED: `MedievalNetworkTests` を追加。ネットワーク型がなく失敗。
- GREEN: 最短路の距離とノードIDによる同点解消、封鎖、橋、容量、料金、井戸、水路、供給、水質、排水、固定順の汚染伝播を実装。`RoadPath_BreaksTiesByNodeId`、`RoadBlockade_IsolatesExpectedDistrict`、`BridgeRemoval_RecomputesAccess`、`WellDepletion_ReducesSupply`、`WaterPollution_PropagatesInFixedOrder` を含め全 366 件通過。
- commit: `4e2c0f3fcbeb4156cd3ee611a07b165d73a99ac0`

### A7 地価、人口、新築、用途転換

- 対象: `MedievalDevelopmentSimulation.cs`、`MedievalEngine.cs`、`MedievalDevelopmentTests.cs`
- RED: `MedievalDevelopmentTests` を追加して実行。`MedievalEngine` と `MedievalDevelopmentSimulation` がなく CS0246 で失敗。
- GREEN: 設計書§5の順序1〜5、地区ルール、固定小数点の税と維持費、点検義務、地価、人口、需要、新築、用途転換を実装。`Development_AppliesStepsInSpecifiedOrder`、`LandValue_RespondsToAccessWaterAndPollution`、`Construction_IsDeterministicAndRespectsOneBuildingPerParcel`、`TaxesAndUpkeep_UseFixedPoint` を含め全 370 件通過。テスト側の維持費期待値を処理順に合わせて直前ターンの棟数へ修正した。レビューで優先用途テンプレートを持たない地区の用途転換を拒否する `Conversion_RequiresTemplateForPreferredUse` を追加し、`Convert` が優先用途のテンプレートだけを使うよう修正した。
- commit: `773bb992666c22dc10e01906e34db03654dc00f8`

### A8 老朽化、災害、修繕、因果記録、エンディング

- 対象: `MedievalDisasterSimulation.cs`、`MedievalEndingJudge.cs`、`MedievalEngine.cs`、`MedievalCoreData.cs`、`MedievalDevelopmentSimulation.cs`、`Fixtures/medieval-endings.json`、`MedievalDisasterTests.cs`、`MedievalEndingTests.cs`
- RED: 2テストクラスを追加して実行。`FromJson` の4引数版、`MedievalDisasterSimulation`、`Endings`、`MedievalEndingJudge` と終了条件型がなく CS1501 / CS0103 / CS1061 / CS0246 で失敗。
- GREEN: 材料別老朽化、点検による半減、修繕、火災と洪水の危険度と発生の分離、建物ID順の SplitMix64 消費、脱法イベント、因果記録、20ターン目と閾値、参照点最近傍と同点の小さいID優先、隠し条件を実装。`AgingAndRepair_AreDeterministic`、`FireAndFlood_UseFixedPrngOrder`、`CausalLedger_LinksLawNetworkAndOutcome`、`Turn20AndThreshold_SelectExpectedEnding`、`HiddenConditions_UseMedievalMetrics` を含め全 375 件通過。テスト側のターン進行期待値と平均状態の条件を修正した。状態スキーマは変更していないため A4 golden は更新していない。
- commit: `47dced581411e92b68e6896d90758f9e799c1710`

### A9 20ターン golden と現行回帰

- 対象: `MedievalEngineTests.cs`、`MedievalDeterminismTests.cs`、`TestSupport.cs`、`Fixtures/medieval-keywords.json`、`Golden/medieval-20turn-final.json`、`Golden/medieval-20turn-summary.json`
- RED: `MedievalEngineTests` と `MedievalDeterminismTests` を追加して実行。golden がなく `FileNotFoundException` で失敗。あわせてデターミニズムテストのターン添字期待値を修正した。
- GREEN: A専用の20ターン条文列を固定し、初期盤面は A4 の `medieval-city-seed4242.json` と一致させた。中間ターンごとに地区、建物、ネットワーク、水ノード、因果記録、災害、修繕、脱法イベントを記録し、最終状態は A4 正規JSONから生成した。`TwentyTurns_MatchFixedTestGolden` と `LegacySuiteAndLegacyBatchHashes_RemainGreen`、デターミニズム検査を含め全 379 件通過。レビュー修正後に 380 件通過。最終 hash は `fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e`。代表条文列で道路封鎖、水質悪化、火災、洪水、新築、修繕、用途転換、脱法イベントが発生することを確認している。
- 注記: 代表シナリオで道路封鎖と水質悪化を条文から起こすため、A専用の `medieval-keywords.json` に `道路封鎖`、`汚水放流`、`清流復旧` を追加した。A5 の既存検査は全て通過している。
- commit: `ab64c26065307e6d959fa3fa3e336d766dd5c93c`

## 変更ファイル一覧

新規コアファイル:

- `src/StatuteCity.Core/MedievalCityGenerator.cs`
- `src/StatuteCity.Core/MedievalConstants.cs`
- `src/StatuteCity.Core/MedievalCoreData.cs`
- `src/StatuteCity.Core/MedievalDevelopmentSimulation.cs`
- `src/StatuteCity.Core/MedievalDisasterSimulation.cs`
- `src/StatuteCity.Core/MedievalEndingJudge.cs`
- `src/StatuteCity.Core/MedievalEngine.cs`
- `src/StatuteCity.Core/MedievalModel.cs`
- `src/StatuteCity.Core/MedievalRoadNetwork.cs`
- `src/StatuteCity.Core/MedievalStateSerializer.cs`
- `src/StatuteCity.Core/MedievalStatuteParser.cs`
- `src/StatuteCity.Core/MedievalWaterNetwork.cs`

新規テストとA専用データ:

- `tests/StatuteCity.Core.Tests/Fixtures/medieval-balance.json`
- `tests/StatuteCity.Core.Tests/Fixtures/medieval-districts.json`
- `tests/StatuteCity.Core.Tests/Fixtures/medieval-endings.json`
- `tests/StatuteCity.Core.Tests/Fixtures/medieval-keywords.json`
- `tests/StatuteCity.Core.Tests/Golden/medieval-20turn-final.json`
- `tests/StatuteCity.Core.Tests/Golden/medieval-20turn-summary.json`
- `tests/StatuteCity.Core.Tests/Golden/medieval-city-seed4242.json`
- `tests/StatuteCity.Core.Tests/MedievalCityGeneratorTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalCoreDataTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalDeterminismTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalDevelopmentTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalDisasterTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalEndingTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalEngineTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalModelTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalNetworkTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalStateSerializerTests.cs`
- `tests/StatuteCity.Core.Tests/MedievalStatuteParserTests.cs`

既存ファイルへの変更:

- `tests/StatuteCity.Core.Tests/TestSupport.cs`: A専用 fixture と golden の読み込み、代表20ターン条文列のヘルパーを追加。既存ヘルパーと既存テストの挙動は変えていない。
- `.github/workflows/release.yml`: 既存の workflow file issue を修正し、secrets を `if` 条件で直接参照せずステップ内の環境変数で判定するようにした。あわせて外部アクションをコミットSHAで固定した。リリース処理の内容は変えていない。SonarCloud の組織行数上限を避けるため、SonarCloud のプロジェクト設定でこのファイルを解析対象外にしている。

変更していないもの:

- 現行 `src/StatuteCity.Core` の既存ファイル
- `data/*.json`、`scripts/`、Unity プロジェクト、`tools/`、`tests/batch/` の8本
- `spec/` と `docs/plans/` の設計書と実装計画
- `StatuteCity.Core.csproj` の埋め込みリソース設定

## A専用データと本番未決事項

計画Aで追加した balance、地区、keywords、endings、20ターン golden はすべて
`tests/StatuteCity.Core.Tests/` 配下の A専用テストデータであり、本番データではない。
本番の `data/medieval-*.json` と csproj への埋め込み設定は作っていない。中世版の個別値
(キーワード辞書、エンディング参照点、隠し条件、建物別コスト、災害頻度、修繕費、初期シード) は
設計書の未決事項どおり C1 の採決まで保留であり、この実装の検査用数値を承認済みとみなさない。
火災と洪水の危険度式、地価と需要の整数式、ナッジの差分倍率 800/1000、修繕費用と復元量の適用は
A専用の検査用数値に基づく実装であり、本番調整は最初の模擬プレイで行う前提である。

## fixture と golden の SHA-256

- `tests/StatuteCity.Core.Tests/Fixtures/medieval-balance.json`: `bae165fccc1b306939a55750337b6c0f8bc7d0f9cc6aa34f80256717e5888565`
- `tests/StatuteCity.Core.Tests/Fixtures/medieval-districts.json`: `546c91bdded1e128df1165fbec4f238de01cb811fc49e8c888c14328cf03adcd`
- `tests/StatuteCity.Core.Tests/Fixtures/medieval-keywords.json`: `4308f55749b561ae381b7b3b1a8cd1f92f89f77c0b0ee09e16e9c6239725a6fe`
- `tests/StatuteCity.Core.Tests/Fixtures/medieval-endings.json`: `b82199752e2324429524e126a74aea72cb990e23de8092d51cb4fd9f5c97afe3`
- `tests/StatuteCity.Core.Tests/Golden/medieval-city-seed4242.json` ファイル: `2b8a9d431cb5c12d06d3732fd8d4cff6872399195330bb492f340daa12bfd2ea`
- 初期状態の正規JSONハッシュ: `e97e18d0ac23dd47bbda93b5ba7f220371a7549111743a08da2929b86bfefb6f`
- `tests/StatuteCity.Core.Tests/Golden/medieval-20turn-final.json`: `fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e`
- `tests/StatuteCity.Core.Tests/Golden/medieval-20turn-summary.json`: `29d431ca355e0482e17aa39b5768544b111df4f005dcf7145f24f12ec1cd6636`
- 現行 `data/keywords.json`: `f380450263c5e2950d61fd4e7f62f251bd5934aa7250eaea595e665dd0540e53`
- 現行 `data/endings.json`: `39b30c1dbaa1aee128dbf9402c971012d1ae25285f85cf9d6af6e490b1c78052`
- 現行 `data/balance.json`: `f9fdbca065e1980a71d09d4541c0c61ff99c723a389511984cc15e7c566060c9`

## テスト・検査結果

- `DOTNET_ROLL_FORWARD=Major dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj --nologo`: 380 件通過、失敗0、スキップ0。
- `DOTNET_ROLL_FORWARD=Major UNITY=... UNITY_WRAPPER=... scripts/ci/run-checks.sh linux`: ALL GREEN。8本の batch はすべて PASS。
- `DOTNET_ROLL_FORWARD=Major UNITY=... UNITY_WRAPPER=... scripts/ci/run-checks.sh linux-release`: ALL GREEN。8本の batch はすべて PASS。

現行 stateHash 8本:

- `01-normal.json`: `4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2`
- `02-loophole.json`: `439080a2d3e8d147591af4a13c94ce131d0a9bac2a408b20e7592e6abf622e42`
- `03-hierarchy.json`: `ff3b6013d6cd22b7323dedbc0c6b42e929ecbb1f6c7c6a20e98f8b1c8c830d6f`
- `04-sunset.json`: `1d3c2d9baa9467798ecdb85c56e0c8925c54c9611a3d73a316fa4269016666b7`
- `05-ending.json`: `cfddf2e18d1a574bd6be045b15efcc5cef926f9b63952c69130b61ac0b0b5050`
- `06-reproducible.json`: `10fbd22f885c84918b49fb82bf30a1e062a2600cab76cdbd65a843ab522c8f61`
- `07-rule-distortion.json`: `88c843b20333323c2aaf0ed62c3b81adc70f74e34de84fe575e0414f91b4a0c7`
- `08-economic-distortion.json`: `11730130792006a9800750108801e96965a257d61fbd6de40bed4cfc90418772`

## 未実施・未確認

- 計画Aの必須検査である .NET テスト、`run-checks.sh linux`、`run-checks.sh linux-release` はすべて実施し成功した。
- 計画Bの Unity 地図、計画Cの橋渡し、SLM、机UI、本番コンテンツ、中世版 batch、別プロセス検査、`tests/batch/medieval/` は計画Aの対象外であり未実施。中世コアは .NET テストだけで検査した。
- 本番の `data/medieval-*.json` と埋め込み設定は C1 待ちのため未作成。

## 未決事項・仕様矛盾

- 中世版の本番キーワード、エンディング参照点、隠し条件、建物別コスト、平衡値は設計書の未決事項であり、C1 で採決する必要がある。A専用データの値は本番承認ではない。
- 設計書§5の順序6〜8や災害、修繕、脱法、エンディングの具体的な整数式と係数は設計書に個別値がなく、A専用 balance の項目を使って実装した。本番でどの程度の頻度と強さにするかは最初の模擬プレイで調整する必要がある。
- 計画Aの対象ファイル記載には `MedievalDevelopmentSimulation.cs` が A8 の対象として明記されていないが、A8 で因果記録を追加するためこのファイルを小さく更新した。
- A9 の代表シナリオで道路封鎖と水質悪化を条文から発生させるため、A専用の `medieval-keywords.json` に3語を追加した。本番キーワードの確定ではない。
- 仕様書と実装計画の記述を変更する必要は見つかっていない。

## 2026-12-18 追記: 計画A 独立検収記録 (計画B B0)

計画Bの開始前に、計画Aの main マージ後の基準コミットで検収をやり直した記録。計画Aの実装コードは変更していない。

### 基準コミットとコミット一覧の補完

- 実際の基準コミット: `68ab1d6bb6fe9a32420296d9788a2de81ff0df35` (PR #3 のマージコミット)
- `998c7c6144bfaaaee3748e4ea06629a447bd2f1b` が祖先に含まれることを確認。
- 上記のコミット一覧に未記載だった後続コミットを履歴を消さずに次のとおり補う。
  - `c2bad8ac21190436f01ae301968c85ddc325cf8e` 2026-12-18 A7: 用途転換を優先用途テンプレートがある地区に限定する
  - `e813b6ce91175e989c5807e5a8f87103bfb0af5f` 2026-12-18 CI: リリースworkflowのsecrets条件を修正する
  - `6883b826840eab9b6cf84c4ffeec230665c7a2b9` 2026-12-18 CI: リリースworkflowのアクションをコミットSHAで固定する
  - `10ebc07322531086e7707aad5d07cd59f897033c` 2026-12-18 CI: リリースworkflow修正の記録を更新する
  - `aa74611b3172b54fa65b5b528639e625cad4eee2` 2026-12-18 CI: SonarCloudの解析対象外設定を記録する

### 独立再実行した検査

- `scripts/sync-unity-plugins.sh`: 成功。Core DLL の SHA-256 は `688ce80a4fc749da49a2189b43aa684ce8bd0e945a697a99350e10ed32b6f5dd` で Release 出力と一致。
- `DOTNET_ROLL_FORWARD=Major dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj --nologo`: 380 件通過、失敗0、スキップ0。
- `UNITY=... UNITY_WRAPPER=... scripts/ci/run-checks.sh linux`: ALL GREEN。batch 8本と 06 の再現性確認が PASS。
- `UNITY=... UNITY_WRAPPER=... scripts/ci/run-checks.sh linux-release`: ALL GREEN。batch 8本と 06 の再現性確認が PASS。
- 現行 stateHash 8本は次を再確認した。
  - `01-normal.json`: `4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2`
  - `02-loophole.json`: `439080a2d3e8d147591af4a13c94ce131d0a9bac2a408b20e7592e6abf622e42`
  - `03-hierarchy.json`: `ff3b6013d6cd22b7323dedbc0c6b42e929ecbb1f6c7c6a20e98f8b1c8c830d6f`
  - `04-sunset.json`: `1d3c2d9baa9467798ecdb85c56e0c8925c54c9611a3d73a316fa4269016666b7`
  - `05-ending.json`: `cfddf2e18d1a574bd6be045b15efcc5cef926f9b63952c69130b61ac0b0b5050`
  - `06-reproducible.json`: `10fbd22f885c84918b49fb82bf30a1e062a2600cab76cdbd65a843ab522c8f61`
  - `07-rule-distortion.json`: `88c843b20333323c2aaf0ed62c3b81adc70f74e34de84fe575e0414f91b4a0c7`
  - `08-economic-distortion.json`: `11730130792006a9800750108801e96965a257d61fbd6de40bed4cfc90418772`

### 変更範囲の確認

`998c7c6144bfaaaee3748e4ea06629a447bd2f1b..68ab1d6bb6fe9a32420296d9788a2de81ff0df35` の差分は次の例外だけだった。

- 計画Aで許可された新規 `Medieval*` コアとテスト、A専用 fixture と golden、`TestSupport.cs` への追加、`docs/medieval-core-a.md`
- 公開用手順の変更である `.github/workflows/release.yml`。これは別判断で残す例外とし、計画Aの検査成功の証拠には使わない。リリースworkflowは実行しておらず、Android リリースの動作は未検証。
- `data/`、`src/StatuteCity.Core/StatuteCity.Core.csproj`、既存コア (`Engine`、`GameState`、`StateSerializer` など)、Unity、Bridge、SLM、UI、`tools/`、`scripts/`、`tests/batch/` の8本と期待hashに差分はない。現行 `data/keywords.json`、`data/endings.json`、`data/balance.json` の SHA-256 は上記の記録値のまま。

### A9 20ターン golden の再計算

独立した検証プログラムで A専用 fixture を読み込み、同じ seed 4242 と条文列を実行して `MedievalStateSerializer.Hash` で再計算した。

- 初期状態 hash: `e97e18d0ac23dd47bbda93b5ba7f220371a7549111743a08da2929b86bfefb6f`
- 最終状態 hash: `fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e`
- golden 最終JSONから読み戻した状態の hash も上記と一致し、正規JSON全体も一致。
- 20ターンすべての中間 hash、W、地区、建物、ネットワークの記録が golden summary と一致。
- 設計書§5の順序について、各ターンで次を確認した (800項目、不一致0)。
  - 重みの減衰とΔ加算の結果が W と一致する (順序1〜2)。
  - 税率は更新後 W を使い、税収は直前ターンの地価を使う (順序3が5より前)。
  - 水需要は直前ターンの建物数と人口を使う (順序4が5より前)。
- 20ターン目に休止せず終了し、endingId 6 が記録と一致。最終状態は `RunEnded=true`、`Turn=20`。

### 未実施・未確認

- リリースworkflow (`release.yml`) は実行しておらず、Android リリースと実機確認は未検証。
- 中世版の別プロセス検査と中世版 batch は計画C C5 の担当のため未実施。
- 計画Bの3D地図、Editor自己検査、性能計測、日英と文字スケールの受入はこの追記の後で実施する。
