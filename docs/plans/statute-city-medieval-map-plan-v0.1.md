# Statute City 中世都市地図拡張 実装計画 v0.1

2026-12-18 作成。これは実装計画案で、実装開始や成果物の公開を許可するものではない。仕様の正本は Canvas〈Statute City 中世都市地図拡張設計書 v1.0〉とする。計画へ承認と着手指示があったときだけ、以下の順で実装する。

## 1. 計画の分け方と完了順

独立して検査できる3本に分ける。

| 計画 | 担当 | 単独で検査できる成果物 | 着手条件 |
|---|---|---|---|
| A. 決定論コア計画 | 中世都市の状態、生成、条文、ネットワーク、都市変化、災害、エンディング | Unityを使わない .NET のコアとテスト | 計画承認とAの着手指示 |
| B. 3D地図計画 | 全市と地区の3D地図、操作、情報層、描画負荷 | Aの状態を入力とするUnity地図とEditor自己検査 | A完了、かつBの着手指示 |
| C. 統合・コンテンツ計画 | 本番データ、橋渡し、新聞表現、机UI、バッチ、平衡と性能 | 現行版と中世版を切り替えられる統合版 | AとBの受け入れが緑、かつCの着手指示 |

AとBを終えるまで現行スプリントへ混ぜない。Cも既定は現行版のままとし、中世版は明示的なルールセット指定でだけ起動する。

## 2. 全計画共通の規約

1. 各タスクはテストを先に書き、想定した理由で`RED`を確認してから実装し、`GREEN`と既存検査の緑を確認して1コミット以上に分ける。
2. 実装は専用ブランチで行い、mainへ直接pushしない。計画の一部だけを実装した場合も、未実装を完了と書かない。
3. 現行の `Constants.AxisCount=16` と `Constants.ZoneCount=3`、`Engine`、`GameState`、`StateSerializer`、`MapDiorama`、`DioramaLayout` の既存の振る舞いを変えない。中世版は新しい型とファイルへ追加する。
4. コアは整数と固定小数点だけを使う。Unityの`float`は座標と描画だけに使い、コアへ戻さない。
5. 集合の走査順、同点解消、疑似乱数生成器の使用順を固定する。最短経路は距離、次にノードID順とする。
6. `rulesetId="medieval-city-v1"`、`stateVersion=2` を全状態と読込検査に持たせる。不一致を黙って変換しない。
7. 現行の8本のバッチ期待ハッシュを変更しない。中世版のシナリオと期待ハッシュを別のディレクトリへ追加する。
8. 有料アセットと追加パッケージを増やさない。ビルトインRP、手続き的メッシュ、既存のCC0/OFL素材、焼き込みの頂点色、ブロブ影を使い、realtime影は使わない。
9. SLMは確定済みで公開してよい状態から新聞文と条文への助言を作る。都市状態、災害、建物、法律の効果を変更させない。
10. I-32を継承する。空き区画は表示してよいが、隠れた空洞、未調査の劣化、未発生の災害、未点検の内部危険度を外見・ラベル・新聞へ出さない。
11. 基本検査は `dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj` とする。Unityを含む検査は `scripts/ci/run-checks.sh linux` と `linux-release` を使い、実行できない環境では未実施と記録する。

## 3. ファイル構造マップ

### 3.1 計画A: コア

既存から再利用するのは、副作用のない `FixedPoint.cs`、`SplitMix64.cs`、`Json.cs`、`TextNormalizer.cs`、`Result.cs`、`Model.cs` の条文型だけとする。現行の `Engine.cs` へ中世分岐を入れない。

| ファイル | 責任 |
|---|---|
| `src/StatuteCity.Core/MedievalConstants.cs` | ruleset ID、stateVersion、16軸、8地区、48区画、20ターンの定数 |
| `src/StatuteCity.Core/MedievalModel.cs` | 状態、地区、区画、建物、道路と水のグラフ、履歴、ターン報告、複製 |
| `src/StatuteCity.Core/MedievalCoreData.cs` | balance、地区、キーワード、エンディングの読込と検証 |
| `src/StatuteCity.Core/MedievalCityGenerator.cs` | シードからの初期都市生成と安定ID |
| `src/StatuteCity.Core/MedievalStateSerializer.cs` | 正規JSON、SHA-256、保存と読込、版の拒否 |
| `src/StatuteCity.Core/MedievalStatuteParser.cs` | 正規化、タグ、階層、期限、16軸への写像 |
| `src/StatuteCity.Core/MedievalRoadNetwork.cs` | 道路グラフ、最短経路、容量、封鎖と橋 |
| `src/StatuteCity.Core/MedievalWaterNetwork.cs` | 井戸と水路、供給量、水質、枯渇と汚染 |
| `src/StatuteCity.Core/MedievalDevelopmentSimulation.cs` | 用途、地価、税、人口、需要、新築と用途転換 |
| `src/StatuteCity.Core/MedievalDisasterSimulation.cs` | 老朽化、点検、修繕、火災、洪水、因果記録 |
| `src/StatuteCity.Core/MedievalEndingJudge.cs` | 20ターン終了、終了閾値、参照点と隠し条件 |
| `src/StatuteCity.Core/MedievalEngine.cs` | 設計書§5の順序だけを担当する統合器 |
| `tests/StatuteCity.Core.Tests/Fixtures/medieval-balance.json` | A専用の整数平衡値。本番へそのまま昇格させない |
| `tests/StatuteCity.Core.Tests/Fixtures/medieval-districts.json` | 承認済み8地区の構造とA専用の生成パラメータ |
| `tests/StatuteCity.Core.Tests/Fixtures/medieval-keywords.json` | A専用の16軸写像。個別値の採決済み本番データではない |
| `tests/StatuteCity.Core.Tests/Fixtures/medieval-endings.json` | A専用の参照点と隠し条件。個別値の採決済み本番データではない |
| `tests/StatuteCity.Core.Tests/Medieval*Tests.cs` | タスクごとの`RED`-`GREEN`と回帰検査 |

### 3.2 計画B: 3D地図

| ファイル | 責任 |
|---|---|
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapView.cs` | 地図の根、状態の受取、全市と地区の切替 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapLayout.cs` | 区画座標、カメラ範囲、地区境界、LOD距離の純関数 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapMeshBuilder.cs` | 建物と地形の手続き的メッシュ、結合、頂点色、ブロブ影 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapCamera.cs` | パン、ズーム、回転制限、地区選択 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapLayers.cs` | 公開用スナップショットと道路・水・地価・危険度の層 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapMetrics.cs` | 描画オブジェクト数とフレーム時間の記録 |
| `unity/StatuteCity/Assets/StatuteCity/Editor/MedievalMapSelfCheck.cs` | 追加パッケージを使わない `-executeMethod` 自己検査とスクショ |
| `unity/StatuteCity/Assets/StatuteCity/Resources/Ui/strings.json` | 地図操作と情報層の日英文言 |
| `docs/medieval-map-check.md` | スクショ、性能、実測済みと未測定の記録 |

新規スクリプトに対応する `.meta` もUnityの生成結果をそのまま同梱する。

### 3.3 計画C: 統合

| ファイル | 責任 |
|---|---|
| `data/medieval-balance.json` | C1とC6で採決した本番の整数平衡値 |
| `data/medieval-districts.json` | 本番の8地区と生成パラメータ |
| `data/medieval-keywords.json` | 採決した本番の16軸キーワードと優先順位 |
| `data/medieval-endings.json` | 採決した本番の参照点と隠し条件 |
| `src/StatuteCity.Core/StatuteCity.Core.csproj` | 4個の本番データを既存データと別名で埋め込む |
| `src/StatuteCity.Bridge/MedievalBridgeSession.cs` | 中世版のreset、law、restore、revision |
| `src/StatuteCity.Bridge/MedievalBridgeRouter.cs` | 現行と同じ検査端点を中世版の型で提供 |
| `src/StatuteCity.Bridge/MedievalBridgeServer.cs` | 中世版の組立。現行 `BridgeServer` は変更しない |
| `src/StatuteCity.Bridge/BridgeOptions.cs` | 省略時の現行版を変えない、明示的な`ruleset`選択を追加 |
| `tools/StatuteCity.BridgeHost/Program.cs` | rulesetに応じた組立だけを分岐 |
| `src/StatuteCity.Slm/SlmTypes.cs` | ruleset、turn、stateHash、公開`stateJson`を追加。既存の`GameState`欄は残す |
| `src/StatuteCity.Slm/MedievalSlmPrompts.cs` | 確定済み公開状態だけから新聞依頼を作る |
| `src/StatuteCity.Slm/MedievalTemplateSlmProvider.cs` | GameStateを作らない中世版のtemplate fallback |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/BridgeBootstrap.cs` | 既定を現行版のままにする組立分岐 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalDeskView.cs` | 中世版の机とタブの組立 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalDocumentPanel.cs` | 中世版の条文入力と`RIA`見込み |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalNewspaperPanel.cs` | 確定後の新聞表示 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalLedgerPanel.cs` | 開発者モードだけの中世版16軸 |
| `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalSlmPanel.cs` | 中世版の新聞生成と設定 |
| `tools/StatuteCity.Testing/Scenario.cs` | 省略可能な`rulesetId`を読み、既存`scenario`は既定のままにする |
| `tools/StatuteCity.Testing/BatchRunner.cs` | `ruleset`の起動引数と、返されたIDの検査を追加 |
| `tests/batch/medieval/` | 中世版専用の`scenario`と期待ハッシュ |
| `docs/medieval-city.md` | 実装、検査、平衡、未測定の記録 |

## 4. 計画A: 決定論コア

### Task A1: 中世版の定数と状態型を固定する

- **狙い**: 現行の3ゾーン型を変えずに、8地区と384区画を表現する状態契約を作る。
- **対象ファイル**: `MedievalConstants.cs`、`MedievalModel.cs`、`tests/StatuteCity.Core.Tests/MedievalModelTests.cs`。
- **変更内容**: ruleset ID、stateVersion=2、16軸、8地区、地区毎48区画、20ターンを定義する。地区、区画、建物、道路辺、水ノード、災害履歴、修繕履歴、因果記録、条文、ターン報告を定義し、`Clone` を深い複製にする。現行 `GameState` は継承せず、現行定数も変更しない。
- **証明するテスト**:
  - `RED`: `InitialConstants_MatchApprovedShape` と `Clone_DoesNotShareMutableCollections` を追加し、型がない状態で失敗させる。
  - `GREEN`: 軸数16、地区数8、区画総数384、ターン上限20、rulesetと版の一致を検査し、複製後の原状態が変わらないことを確認する。既存テストも全緑にする。

### Task A2: `balance`と地区データを読み込む

- **狙い**: 数値と地区定義をコードへ散らさず、不正なデータを起動時に拒否する。
- **対象ファイル**: `MedievalCoreData.cs`、`tests/StatuteCity.Core.Tests/Fixtures/medieval-balance.json`、`tests/StatuteCity.Core.Tests/Fixtures/medieval-districts.json`、`MedievalCoreDataTests.cs`。
- **変更内容**: A専用の検査用データの整数だけの`balance`と、承認済み8地区の初期役割・生成パラメータを`FromJson`で読み込む。地区IDと区画数の重複、欠落、範囲外を拒否する。この段階では本番dataと埋め込み設定を作らない。
- **証明するテスト**:
  - `RED`: `FromJson_ReturnsEightApprovedDistricts` と `FromJson_RejectsDuplicateDistrictIds` を追加して失敗させる。
  - `GREEN`: A専用の検査用データで8地区と各48区画を確認し、重複ID、負のコスト、範囲外の軸IDを拒否することを確認する。現行 `CoreData.LoadEmbedded` の結果も変わらないことを確認する。検査用データの数値を本番確定とみなさない。

### Task A3: シードから初期都市を生成する

- **狙い**: 河川、街道、市場、井戸、橋、城郭、240棟を決定論的に配置する。
- **対象ファイル**: `MedievalCityGenerator.cs`、`MedievalModel.cs`、`MedievalCityGeneratorTests.cs`。
- **変更内容**: 地区テンプレートとseedから道路・水グラフと区画を生成する。建物IDは生成順ではなく `district-id/parcel-id/building-type` の安定した文字列にする。初期240棟、空き144区画とし、1区画1棟を守る。浮動小数点を使わない。
- **証明するテスト**:
  - `RED`: `SameSeed_ProducesIdenticalCity`、`InitialCity_Has240BuildingsAnd144EmptyParcels`、`BuildingIds_AreStableWhenGenerationOrderChanges` を追加して失敗させる。
  - `GREEN`: 同じseedの正規JSONが一致し、初期数と空き数が一致し、IDが位置と用途から再現できることを確認する。異なるseedでは期待する地形だけが変わることも記録する。

### Task A4: 正規JSONと状態ハッシュを固定する

- **狙い**: 保存、読込、別プロセス比較の土台を凍結する。
- **対象ファイル**: `MedievalStateSerializer.cs`、`MedievalStateSerializerTests.cs`。
- **変更内容**: rulesetId、stateVersion、seed、turn、16軸、地区、区画、建物、グラフ、履歴を固定順で出力する。SHA-256は既存の共通実装を再利用する。読込時は`ruleset`と版、必須欄、ID一意性、配列長を検査し、不一致を明示的なエラーにする。
- **証明するテスト**:
  - `RED`: `CanonicalJson_HasStableFieldOrder`、`RoundTrip_PreservesHash`、`Restore_RejectsWrongRulesetOrVersion`、`LegacyHash_RemainsUnchanged` を追加して失敗させる。
  - `GREEN`: golden JSONとgolden hashを固定し、往復で完全一致することを確認する。現行 `StateSerializer` の既存goldenも全一致させる。以後の状態変更はこのタスクのgoldenを故意に更新したコミットだけで行う。

### Task A5: 条文を中世版16軸へ写像する

- **狙い**: 現行のキーワードとエンディングの意味を流用せず、条文解析だけを中世版へ置き換える。
- **対象ファイル**: `MedievalStatuteParser.cs`、`MedievalCoreData.cs`、`tests/StatuteCity.Core.Tests/Fixtures/medieval-keywords.json`、`MedievalStatuteParserTests.cs`。
- **変更内容**: NFKC正規化、タグ解析、階層1〜3、期限、曖昧さ、nudgeを扱う。キーワードは優先順位、次に文字列順で決定し、軸ID 0〜15へ写像する。A専用の検査用キーワードだけを使い、本番dataと埋め込み設定はC1へ残す。現行 `data/keywords.json` は変更しない。
- **証明するテスト**:
  - `RED`: `Parser_MapsEveryApprovedAxisId`、`Parser_UsesPriorityThenOrdinal`、`Parser_AppliesHierarchyAndSunset`、`Parser_DoesNotReuseLegacyKeywordValues` を追加して失敗させる。
  - `GREEN`: 16軸全てに少なくとも1個の検査用キーワードがあり、同点と階層・期限が仕様どおりで、現行辞書のハッシュが不変であることを確認する。検査用キーワードを本番確定とみなさない。

### Task A6: 道路と水のネットワークを実装する

- **狙い**: 交通と用水を、見た目ではなく決定論的なグラフ計算にする。
- **対象ファイル**: `MedievalRoadNetwork.cs`、`MedievalWaterNetwork.cs`、`MedievalNetworkTests.cs`。
- **変更内容**: 道路は距離、容量、通行料、橋、封鎖を扱う。最短経路は距離、次にノードID順で解く。水は井戸・水路の供給量、水量、水質、排水を扱い、複雑な流体計算はしない。ノードと辺はID順に走査する。
- **証明するテスト**:
  - `RED`: `RoadPath_BreaksTiesByNodeId`、`RoadBlockade_IsolatesExpectedDistrict`、`BridgeRemoval_RecomputesAccess`、`WellDepletion_ReducesSupply`、`WaterPollution_PropagatesInFixedOrder` を追加して失敗させる。
  - `GREEN`: 同点、封鎖、橋の消失、枯渇、汚染の期待値が全て一致し、走査順を変えても結果が変わらないことを確認する。

### Task A7: 地価、人口、新築と用途転換を実装する

- **狙い**: 法律とネットワークの結果が、都市の形と暮らしへ伝わるターン処理を作る。
- **対象ファイル**: `MedievalDevelopmentSimulation.cs`、`MedievalEngine.cs`、`MedievalDevelopmentTests.cs`。
- **変更内容**: 設計書§5の順序1〜5を実装する。用途地域、税、維持費、点検義務を適用し、交通・用水・用途・公害・居住魅力から地価を整数計算する。人口と建築需要を更新し、新築と用途転換を地価と需要、次に安定ID順で決める。災害とエンディングはA8へ分離する。
- **証明するテスト**:
  - `RED`: `Development_AppliesStepsInSpecifiedOrder`、`LandValue_RespondsToAccessWaterAndPollution`、`Construction_IsDeterministicAndRespectsOneBuildingPerParcel`、`TaxesAndUpkeep_UseFixedPoint` を追加して失敗させる。
  - `GREEN`: 同じ入力で地価・人口・建物が一致し、最大384棟を超えず、空き区画への新築と用途転換が期待どおりで、現行テストが全緑であることを確認する。

### Task A8: 老朽化、災害、修繕、因果記録、エンディングを完成させる

- **狙い**: 20ターンを最後まで実行でき、結果の原因を後からたどれるコアにする。
- **対象ファイル**: `MedievalDisasterSimulation.cs`、`MedievalEndingJudge.cs`、`MedievalEngine.cs`、`MedievalCoreData.cs`、`tests/StatuteCity.Core.Tests/Fixtures/medieval-endings.json`、`MedievalDisasterTests.cs`、`MedievalEndingTests.cs`。
- **変更内容**: 設計書§5の順序6〜8を実装する。築年と材料から老朽化し、点検と修繕を適用する。火災と洪水は危険度と発生を分け、`seed`付き`PRNG`を固定順で使う。脱法イベントと原因・結果の因果記録を追加する。20ターン目と終了閾値、中世版の参照点と隠し条件を判定する。参照点と隠し条件にはA専用の検査用データを使い、本番dataと埋め込み設定はC1へ残す。
- **証明するテスト**:
  - `RED`: `AgingAndRepair_AreDeterministic`、`FireAndFlood_UseFixedPrngOrder`、`CausalLedger_LinksLawNetworkAndOutcome`、`Turn20AndThreshold_SelectExpectedEnding`、`HiddenConditions_UseMedievalMetrics` を追加して失敗させる。
  - `GREEN`: 検査用データの範囲で、火災、洪水、修繕、20ターン終了、通常と隠しエンディングが期待どおりで、同じseedと条文列から同じ因果記録とhashが得られることを確認する。本番の参照点と平衡値を承認済みとはみなさない。

### Task A9: 20ターンの`golden`と現行回帰を固定する

- **狙い**: A単独で、Unityを使わない .NET コアとして受け入れ可能な状態にする。
- **対象ファイル**: `MedievalEngineTests.cs`、`MedievalDeterminismTests.cs`、`TestSupport.cs`、Aで作った`golden`。
- **変更内容**: 初期盤面、道路封鎖、水質悪化、火災、洪水、新築、修繕を含む代表的な20ターン条文列を固定する。期待hashはA4の正規JSONから生成し、結果だけでなく中間の地区・建物・ネットワーク状態も記録する。A専用の検査用データによる`golden`で、本番平衡の承認を代替しない。現行版のファイルと期待値は変更しない。
- **証明するテスト**:
  - `RED`: `TwentyTurns_MatchFixedTestGolden` と `LegacySuiteAndLegacyBatchHashes_RemainGreen` を追加し、中世実装がない状態で`RED`を確認する。
  - `GREEN`: 同じseedと条文列で状態hashと中間状態が全一致し、少しでも条文を変えると期待どおりに結果が変わることを確認する。中世コアは .NET テストだけで検査し、現行回帰は既存の .NET テストとUnityを使う現行8本の`batch`を併用する。両方が全緑ならA完了とする。中世版の別プロセス検査はC5で閉じる。

## 5. 計画B: 3D地図

### Task B1: 公開用地図スナップショットと配置を固定する

- **狙い**: コアの内部状態をそのまま描画せず、公開してよい情報だけを地図へ渡す。
- **対象ファイル**: `MedievalMapLayers.cs`、`MedievalMapLayout.cs`、`MedievalMapSelfCheck.cs`。
- **変更内容**: 地区、区画、建物の公開欄だけを持つview modelを作る。論理IDから配置を決め、全市と地区のカメラ範囲を純関数で計算する。未調査の劣化、未発生の災害、隠れた空洞、内部`PRNG`状態を含めない。
- **証明するテスト**:
  - `RED`: Editor自己検査に `Layout_Has384UniqueStableParcels` と `PublicSnapshot_ExcludesHiddenInformation` を追加して失敗させる。
  - `GREEN`: 384区画の位置とIDが一意で再現でき、公開view modelに禁止欄がなく、同じ状態から同じ配置が得られることを確認する。

### Task B2: 数百棟を結合メッシュで描く

- **狙い**: 個別オブジェクトをばらまかず、中世の建物が判別できる全市地図を作る。
- **対象ファイル**: `MedievalMapMeshBuilder.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`。
- **変更内容**: 家屋、商家、工房、倉庫、寺院、公共建築を屋根・木組み・石壁で作り分け、井戸、橋、荷車を配置する。地区と材料ごとに結合し、頂点色とブロブ影を使う。realtime影と追加パッケージを使わない。
- **証明するテスト**:
  - `RED`: `MeshBuilder_CombinesByDistrictAndMaterial`、`InitialAndMaximumMaps_ReportObjectCounts`、`CityScreenshot_ContainsApprovedBuildingTypes` を追加して失敗させる。
  - `GREEN`: 初期240棟と最大384棟で建物毎の`GameObject`が作られず、地区ごとの結合メッシュと遠景用簡略メッシュになることを確認する。全市スクショを目視検査へ保存する。オブジェクト数の上限はB5の実測で決めるため、このタスクでは初期と最大の数を報告するだけとする。

### Task B3: 全市表示、地区表示、カメラ操作を実装する

- **狙い**: 大きな地図でも、見たい地区へ迷わず移動できるようにする。
- **対象ファイル**: `MedievalMapCamera.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`。
- **変更内容**: パン、ズーム、限定的な回転、地区選択、全市へ戻る操作を実装する。回転角度とズーム範囲を制限し、地区選択時はカメラ範囲とラベルをその地区へ合わせる。操作は表示だけに閉じ、コア状態を変更しない。
- **証明するテスト**:
  - `RED`: `Camera_ClampsPanZoomAndRotation`、`DistrictSelection_DoesNotChangeStateHash`、`CityAndDistrictScreenshots_AreDistinct` を追加して失敗させる。
  - `GREEN`: 操作前後で`stateHash`が不変で、制限を超えないことと、全市・地区のスクショが期待どおりであることを確認する。

### Task B4: 道路・水・地価・危険度の層を分ける

- **狙い**: 情報を盛りすぎず、かつ隠れた情報を漏らさない層切替を作る。
- **対象ファイル**: `MedievalMapLayers.cs`、`MedievalMapMeshBuilder.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`。
- **変更内容**: 通常、道路、水、地価、危険度を切り替える。危険度層は点検済み・観察済みの情報と確定した履歴だけを集計し、未点検の内部値は出さない。色だけに頼らず、形状・記号・ラベルを併用する。
- **証明するテスト**:
  - `RED`: `Layers_ShowOnlySelectedInformation`、`RiskLayer_ExcludesUninspectedValues`、`HiddenDeteriorationAndFutureDisasters_AreNotVisible` を追加して失敗させる。
  - `GREEN`: 各層の公開欄とスクショが一致し、隠れた劣化と未発生の災害を通常表示・危険度層・ラベルのいずれからも読み取れないことを確認する。

### Task B5: 遠景簡略化と性能計測を入れる

- **狙い**: 見た目の目標を、実測できる形へ落とす。
- **対象ファイル**: `MedievalMapMeshBuilder.cs`、`MedievalMapView.cs`、`MedievalMapMetrics.cs`、`MedievalMapSelfCheck.cs`、`docs/medieval-map-check.md`。
- **変更内容**: 遠景の簡略メッシュと地区ごとの表示切替を入れ、描画オブジェクト数、フレーム時間、フレーム/秒を記録する。PCでは初期240棟と最大384棟を計測し、Editorか開発版かリリース版かを必ず記録する。モバイル実機の数値は、実測するまで未確認と書く。
- **証明するテスト**:
  - `RED`: `Metrics_ReportInitialAndMaximumScene` と `PcScene_Meets60FpsTarget` を追加し、最適化前の結果を保存する。
  - `GREEN`: 同じPC条件でPC 60フレーム/秒目標を達成し、初期と最大の数値と計測環境を記録する。未達なら`GREEN`とみなさず、結合単位と遠景簡略化を見直す。Editorの数値をリリース版の達成とみなさない。リリース版とモバイル45フレーム/秒はC6の実機計測まで未測定のままにする。

### Task B6: 日英、文字スケール、地図の受け入れを閉じる

- **狙い**: 操作文言とラベルを、現行UIの利用条件でも読めるようにする。
- **対象ファイル**: `strings.json`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`、`docs/medieval-map-check.md`。
- **変更内容**: 地図操作と層の名前を日英へ追加し、既存の文字スケールと「動きを減らす」設定を継承する。ラベルの重なりと操作不能を防ぐ。現行 `MapDiorama` には手を付けない。
- **証明するテスト**:
  - `RED`: `Strings_HaveMatchingJaAndEnKeys`、`Labels_FitAtAllApprovedTextScales`、`LegacyMap_RemainsUnchanged` を追加して失敗させる。
  - `GREEN`: 日英、文字スケール1・1.15・1.3、全市・地区・各層のスクショで重なりと操作不能がないことを確認する。`dotnet test`、現行版の `run-checks linux` と `linux-release` が全緑ならB完了とする。

## 6. 計画C: 統合・コンテンツ

### Task C1: 中世版の本番コンテンツを検査する

- **狙い**: A専用の検査値をそのまま昇格させず、採決できる具体的なキーワード、エンディング、建物コストをそろえる。
- **対象ファイル**: `data/medieval-keywords.json`、`data/medieval-endings.json`、`data/medieval-balance.json`、`data/medieval-districts.json`、`src/StatuteCity.Core/StatuteCity.Core.csproj`、`MedievalContentTests.cs`。
- **変更内容**: 16軸全てのkeywords、通常と隠しのエンディング、建物別のコスト・維持費・材料・築年・用途を具体化する。現行値の複写ではなく、中世版の意味で再計算する。個別値は未決2として、案と理由を採決してから本番dataへ確定する。採決後だけ4個のファイルを `StatuteCity.Data.medieval-balance.json`、`StatuteCity.Data.medieval-districts.json`、`StatuteCity.Data.medieval-keywords.json`、`StatuteCity.Data.medieval-endings.json` の名前で埋め込み、`MedievalCoreData.LoadEmbedded` を完成させる。
- **証明するテスト**:
  - `RED`: `Content_CoversAll16Axes`、`EndingPoints_AreLength16AndFinite`、`HiddenConditions_ReferenceValidMetrics`、`BuildingCosts_AreNonNegativeFixedPoint`、`LoadEmbedded_LoadsApprovedMedievalData` を追加して失敗させる。
  - `GREEN`: 採決済みデータで全検査と埋め込み読込が通り、現行の `keywords.json` と `endings.json` のhashが不変であることを確認する。採決前の仮値を本番確定と書かない。

### Task C2: 中世版の橋渡しと保存・読込を接続する

- **狙い**: 現行と同じ検査端点を保ちながら、中世版を明示的に起動できるようにする。
- **対象ファイル**: `MedievalBridgeSession.cs`、`MedievalBridgeRouter.cs`、`MedievalBridgeServer.cs`、`BridgeOptions.cs`、`tools/StatuteCity.BridgeHost/Program.cs`、`MedievalBridgeTests.cs`。
- **変更内容**: `/health`、`/state`、`/law`、`/reset`、`/restore`、`/screenshot`、`/log`、`/narrate`、`/interpret`、`/slmlog` を中世版の型で提供する。旧版にも `/restore` を残し、旧版と中世版の両方で `rulesetId` と `stateVersion` の不一致を拒否する。`/state`へ`rulesetId`と`stateVersion`を返す。起動引数で中世版を選んだときだけ中世サーバーを組立て、省略時は現行サーバーのままにする。保存読込の版不一致を拒否する。
- **証明するテスト**:
  - `RED`: `MedievalBridge_ResetLawStateAndRestoreWork`、`StateResponse_IncludesRulesetAndVersion`、`MismatchedRestore_IsRejected`、`DefaultHost_RemainsLegacy` を追加して失敗させる。
  - `GREEN`: 中世版のreset・law・state・restoreが通り、現行 `BridgeTests` と現行batch 8本が全緑で、既定起動の応答が変わらないことを確認する。

### Task C3: 新聞表現と条文助言をSLMへ接続する

- **狙い**: 都市の決定をSLMへ渡さず、確定後の新聞表現と条文への助言だけを生成する。
- **対象ファイル**: `SlmTypes.cs`、`MedievalSlmPrompts.cs`、`MedievalTemplateSlmProvider.cs`、`MedievalBridgeRouter.cs`、`MedievalSlmTests.cs`。
- **変更内容**: `SlmRequest`へ`rulesetId`、`turn`、`stateHash`、公開`stateJson`を追加する。既存の`GameState`欄と現行`provider`は残す。中世版の依頼は公開スナップショットだけを作り、`primary`が使えないときは`MedievalTemplateSlmProvider`が確定事実から新聞文と条文への助言を作る。`/narrate` と `/interpret` の前後で状態を変更しない。
- **証明するテスト**:
  - `RED`: `NarrationPrompt_ContainsOnlyConfirmedPublicFacts`、`SlmCall_DoesNotChangeStateHash`、`TemplateFallback_DoesNotRequireLegacyGameState`、`Interpretation_IsAdvisoryOnly` を追加して失敗させる。
  - `GREEN`: 依頼本文に隠れた劣化・未発生災害・内部`PRNG`がなく、`primary`と`fallback`の両方で`stateHash`が不変で、現行 `SlmTests` と `GeminiSlmTests` が全緑であることを確認する。

### Task C4: 中世版の机UIを組立てる

- **狙い**: A・B・C2・C3を、現行版とは別の明示的な画面としてつなぐ。
- **対象ファイル**: `BridgeBootstrap.cs`、`MedievalDeskView.cs`、`MedievalDocumentPanel.cs`、`MedievalNewspaperPanel.cs`、`MedievalLedgerPanel.cs`、`MedievalSlmPanel.cs`、`strings.json`。
- **変更内容**: ruleset選択に応じて現行 `DeskView` か中世 `MedievalDeskView` を組立てる。条文入力、`RIA`見込み、3D地図、新聞、開発者モードの16軸を接続する。D11の1行1条・50字、D12の台帳非表示既定、日英切替、既存の机・紙・フォント・設定を再利用する。既定起動は現行版のままにする。
- **証明するテスト**:
  - `RED`: `Bootstrap_DefaultKeepsLegacyDesk`、`MedievalDesk_SubmitsAndRendersOneTurn`、`DeveloperMode_ControlsMedievalLedger`、`Strings_HaveMatchingJaAndEnKeys` を追加して失敗させる。
  - `GREEN`: 中世版で条文入力から地図と新聞まで1ターンが通り、台帳が開発者モードでだけ出て、日英スクショが読めることを確認する。現行版のスクショとstateHash 8本も不変とする。

### Task C5: 中世版`batch`と別プロセス決定論を追加する

- **狙い**: 現行の期待値を保ったまま、中世版の再現性を外から証明する。
- **対象ファイル**: `tools/StatuteCity.Testing/Scenario.cs`、`BatchRunner.cs`、`tests/batch/medieval/`、`tests/batch/medieval/README.md`、`MedievalBatchTests.cs`。
- **変更内容**: `scenario`の省略可能な`rulesetId`を読み、中世版の起動引数と、返されたIDの検査を追加する。通常、道路封鎖、水質悪化、火災と洪水、新築と修繕、エンディング、再現性、SLM不変の`scenario`を `tests/batch/medieval/` へ追加する。報告JSONへ各シナリオの全ターンの`stateHashes`列を追加する。既存 `tests/batch/` の8本とREADMEは変更しない。
- **証明するテスト**:
  - `RED`: `MedievalScenarios_ReportMatchingRuleset`、`SeparateProcesses_ProduceSameStateHash`、`LegacyScenario_DefaultsRemainUnchanged` を追加して失敗させる。
  - `GREEN`: 別プロセス2回で全ターンの`stateHashes`が順序どおり`Ordinal`一致し、中世版`scenario`が全緑で、現行8本の期待hashと既存の報告fieldが不変であることを確認する。

### Task C6: 模擬プレイ、性能、最終回帰を閉じ、記録を同期する

- **狙い**: 設計書§8の受け入れ条件を実測で閉じ、未確認は未確認のまま明示する。
- **対象ファイル**: 中世版data、`MedievalMapMetrics.cs`、`docs/medieval-city.md`、`docs/medieval-map-check.md`、承認後に同期する `spec/` と `docs/plans/` の文書。
- **変更内容**: 最初の20ターン模擬プレイで火災・洪水の頻度、初期seed、修繕コスト、孤立地区、空き区画を測る。調整案は前後の数値と理由を添えて採決し、採決後にだけdataとgoldenを更新する。初期240棟と最大384棟のPC性能を再測し、モバイル45フレーム/秒は実機で測る。全スクショ、日英、文字スケール、現行版と中世版のbatch、.NETテストを実行する。
- **証明するテスト**:
  - `RED`: 受け入れ検査表を先に作り、未実装の項目を`fail`、未測定の項目を未測定として保存する。
  - `GREEN`: 設計書§8の全項目が`pass`で、現行版と中世版の検査が全緑で、実測値とスクショへの参照があることを確認する。実機を実行していない項目を`pass`にせず、C完了を主張しない。文書を公開する場合は別途指示された範囲だけを同期し、本文一致と禁止文字を再検査する。

## 7. 完了の定義

1. Aは、Unityなしで中世都市の20ターンとgolden hashを再現できる。
2. Bは、Aの状態から全市と地区の3D地図を操作でき、4種の情報層とI-32を検査できる。
3. Cは、現行版を既定のまま保ち、中世版を明示的に起動して、橋渡し・新聞・机UI・batchまで通せる。
4. 現行8本の期待hashと現行画面を変えていない。
5. 同じseedと条文列から別プロセスでも同じ`stateHash`が得られる。
6. PCとモバイルの実測を区別し、未測定の性能を達成済みと書かない。
7. 火災・洪水・修繕の平衡値とコンテンツの個別値は、必要な採決を済ませてから確定している。
8. 実装計画の承認、各計画の着手指示、成果物の公開指示を別々に記録している。