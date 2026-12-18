# 中世都市3D地図 計画B 実装・検査記録

## 基準コミットとブランチ

- 実際の基準コミット: `68ab1d6bb6fe9a32420296d9788a2de81ff0df35` (PR #3 のマージコミット)
- ブランチ: `feat/medieval-city-map-b`
- PR: https://github.com/sh-sunfaded/statute_city/pull/4
- main への直接 push と merge は行っていない。計画Bの作業はこの専用ブランチだけで行った。
- 基準コミットに `998c7c6144bfaaaee3748e4ea06629a447bd2f1b` が含まれることを確認し、計画Aの独立検収を B0 として先に実施した。

## 変更ファイル一覧

新規Uiスクリプトと対応 .meta:

- `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapLayers.cs`
- `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapLayout.cs`
- `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapMeshBuilder.cs`
- `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapView.cs`
- `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapCamera.cs`
- `unity/StatuteCity/Assets/StatuteCity/Scripts/Ui/MedievalMapMetrics.cs`

新規Editor自己検査と対応 .meta:

- `unity/StatuteCity/Assets/StatuteCity/Editor/MedievalMapSelfCheck.cs`

既存ファイルへの最小変更:

- `unity/StatuteCity/Assets/StatuteCity/Editor/StatuteCity.Editor.asmdef`: `StatuteCity.Game` 参照を追加。既存の `Unity.TextMeshPro` 参照と他の設定は残した。Editor から画面側と公開スナップショット型を参照するため。
- `unity/StatuteCity/Assets/StatuteCity/Resources/Ui/strings.json`: `medieval.*` の地図操作・層・地区・凡例の日英24キーを両言語へ追加。既存147キーの鍵と値は不変。
- `docs/medieval-core-a.md`: B0 の独立検収記録を日付付きで追記。
- `docs/medieval-map-check.md`: 本記録。

新規の記録資料 (無視規約の対象外):

- `docs/medieval-map/` の代表スクリーンショット10枚、`metrics.json`、`building-types.json`、`selfcheck-report.json`

変更していないもの:

- `src/StatuteCity.Core`、`src/StatuteCity.Slm`、`src/StatuteCity.Bridge`、`tools/`、`scripts/`、`data/`、`tests/batch/`、`.github/workflows/release.yml`、`spec/`、`docs/plans/`
- 現行の `MapDiorama.cs`、`DioramaLayout.cs`、`DioramaArt.cs`、`DioramaGlyphs.cs`、`DioramaPrng.cs`、`DeskView.cs`、`BridgeBootstrap.cs`、`UiSettings.cs` (自己検査で SHA-256 を確認)
- `unity/StatuteCity/Packages/manifest.json`、新しいパッケージ、有料アセット、外部素材

## B0 計画A独立検収の要約

詳細は `docs/medieval-core-a.md` の「2026-12-18 追記: 計画A 独立検収記録 (計画B B0)」を参照。計画Aの自己報告、B0の独立再実行、Bの新規検査を分けて記録する。

- コマンド: `scripts/sync-unity-plugins.sh`、`DOTNET_ROLL_FORWARD=Major dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj --nologo`、`scripts/ci/run-checks.sh linux`、`scripts/ci/run-checks.sh linux-release`
- 結果: Core DLL SHA-256 一致、.NET 380件通過 (失敗0、スキップ0)、linux と linux-release は ALL GREEN
- A9 20ターン golden を `MedievalStateSerializer.Hash` で独立再計算し、最終 hash `fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e` と一致。中間20ターンの hash と地区・建物・ネットワーク記録も一致し、順序検査800項目は不一致0。
- 変更範囲は計画Aで許可された Medieval*、A専用 fixture と golden、`TestSupport.cs` への追加、`docs/medieval-core-a.md`、公開用手順の `release.yml` だけ。`release.yml` は別判断の例外で、リリースworkflowは実行していない。
- commit: `b4263f1c00342fb9a5d030cd440522e7a4c89624`

## タスク別 RED / GREEN 記録

Editor自己検査の基本コマンド:

```
UNITY=/home/user/Unity/Hub/Editor/6000.3.28f1/Editor/Unity
UNITY_WRAPPER=/nix/store/j9vl5gc7lrwjidjp8vkskf67mkgz4d3a-unityhub-fhs-env-3.22.5/bin/unityhub-fhs-env
${UNITY_WRAPPER} "$UNITY" -batchmode -quit -projectPath unity/StatuteCity \
  -executeMethod StatuteCity.EditorTools.MedievalMapSelfCheck.Run \
  -logFile out/medieval-map/selfcheck.log
```

-nographics は付けていない。ディスプレイは `DISPLAY=:0`。Editor は batchmode のため実ウィンドウは 640x480 と報告するが、自己検査の画面と録画は仮想画面 1280x720、カメラ描画はオフスクリーン 1280x720。Unity `6000.3.28f1`、描画バックエンド `OpenGLCore`、GPU `AMD Radeon 860M Graphics (radeonsi, krackan1, ACO, DRM 3.64, 7.3.4)`、Linux 7.3 NixOS 26.11 64bit。

### B1 公開用スナップショットと配置

- RED: 自己検査へ B1 の3検査を追加して実行。初期の検査本体が未実装のため `layout not implemented yet` と `snapshot not implemented yet` で3件失敗。
- GREEN: 実装後に区画ID解析と入力順検査の検査側の誤りを直し、3件 PASS。384区画の一意性、配置の入力順非依存、公開欄の allowlist、隠れた値の非干渉を確認。
- 対象: `MedievalMapLayers.cs`、`MedievalMapLayout.cs`、`MedievalMapSelfCheck.cs`
- commit: `de94bd6d5cedc18829bcfe937c61813e695ca3c9`

### B2 結合メッシュ

- RED: 自己検査へ B2 の3検査を追加して実行。`MedievalMapView` などの型がなく CS0246 で失敗。
- GREEN: 結合メッシュ、地区別の近景・遠景メッシュ、材料グループ、30種類の対応表、井戸・橋・荷車、ブロブ影、自己検査の画面撮影を実装。6件 PASS。初期240棟と最大384棟の GameObject 数、建物用 GameObject 0、三角形数を記録。
- 対象: `MedievalMapMeshBuilder.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`
- commit: `64b0ab7e76fe207ebc0e6d97e57b700cc8be6d6a`

### B3 全市・地区表示とカメラ操作

- 初回実行: 検査コードの `TextWrappingModes.Wrap` が存在せずコンパイルエラー。修正後に実行して3件 PASS。
- 注意: B3 は実装と検査を同じ作業単位で追加したため、機能未実装だけによる RED を単独では取得していない。GREEN の検査内容は `Camera_ClampsPanZoomAndRotation`、`DistrictSelection_DoesNotChangeStateHash`、`CityAndDistrictScreenshots_AreDistinct`。
- 結果: カメラのパン・ズーム・回転・地区選択・全市復帰が範囲内に収まり、操作前後の `MedievalStateSerializer.Hash` が不変、全市と地区のスクリーンショットが別画像であることを確認。極端な入力でもカメラが地図外へ出ないことを記録。
- 対象: `MedievalMapCamera.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`
- commit: `974f330e4703d83344224e310df543f2d8c6695c`

### B4 情報層

- RED: B4 の3検査を追加して実行。`wrong legend key for layer Normal` と `risk layer must show inspected, confirmed disaster and repair information` で失敗。隠れた値の非干渉検査はスタブ状態でも通っていたため、実装後に再確認した。
- GREEN: 通常・道路・水・地価・危険度のマーカーと凡例、形状併用、選択層だけの表示、点検済み・確定履歴だけの危険度層、層別スクリーンショットを実装し12件 PASS。
- 対象: `MedievalMapLayers.cs`、`MedievalMapMeshBuilder.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`
- commit: `29e7955dffff2d16144a14efe5ef792f7be52046`

### B5 遠景簡略化と性能計測

- RED: B5 の2検査を追加して実行。`MedievalMapMetricSample` などがなく CS0246 で失敗。
- GREEN: 遠景メッシュ切替、地区ごとの表示切替、計測クラス、生フレーム時間の記録を実装。14件 PASS。Editor の同一PC条件で初期240棟・最大384棟とも平均60fps以上を確認。
- 対象: `MedievalMapMetrics.cs`、`MedievalMapMeshBuilder.cs`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`、`docs/medieval-map-check.md`
- commit: `189de4ba46c378262e3b7483b2ea62b5ddf29306`

### B6 日英、文字スケール、受け入れ

- RED: B6 の3検査を追加して実行。`Strings_HaveMatchingJaAndEnKeys` は `missing en map string: medieval.title`、`Labels_FitAtAllApprovedTextScales` は `legend string missing for ja/scale0/Normal/city` で失敗。`LegacyMap_RemainsUnchanged` は既存資産が不変のため最初から PASS だった (ガード検査)。
- GREEN: `strings.json` へ日英24キーを追加し、既存147キーの値とキー集合が不変であること、全17検査が PASS することを確認。ラベルの矩形計算を画面投影からレイアウト矩形へ直し、全市と全8地区の計270組合せ (2言語、3文字スケール、5層、全市+8地区) で文字の重なり・画面外・操作領域の重なりがないことを機械検査した。60枚の組合せスクリーンショットを `out/medieval-map/` へ保存した。既存 MapDiorama 系ファイルの SHA-256 と既定言語 `en` も不変。
- 対象: `strings.json`、`MedievalMapView.cs`、`MedievalMapSelfCheck.cs`
- commit: `5ef29552d55f6e824600f0883e2cfaab6fcfec11`

## 公開 view model の allowlist

`MedievalMapLayers.CaptureSnapshot(MedievalState)` が唯一の生状態の入口で、次だけを公開スナップショットへ写す。

- ルート: `Turn`、`RunEnded`、`Districts`、`Parcels`、`Buildings`、`Roads`、`WaterNodes`、`Disasters`、`Repairs`
- 地区: `Id`、`Name`、`LandValue`、`RoadConnected`、`RoadDistance`、`RoadCapacity`、`WaterSupply`、`WaterDemand`、`WaterShortage`、`WaterPollution`、`WaterQuality`
- 区画: `Id`、`DistrictId`、`Col`、`Row`、`BuildingId`
- 建物: `Id`、`DistrictId`、`ParcelId`、`Type`、`Material`、`Use`、`Inspected`、`ObservedCondition`
- 道路: `Id`、`From`、`To`、`IsBridge`、`BridgeIntact`、`Blocked`
- 水ノード: `Id`、`DistrictId`、`Kind`、`Supply`、`WaterAmount`、`Pollution`、`Quality`
- 確定した災害履歴: `Turn`、`Kind`、`DistrictId`、`BuildingId`、`Damage`、`Destroyed`
- 確定した修繕履歴: `Turn`、`BuildingId`、`DistrictId`、`Cost`、`RestoredTo`

除外するもの: W、条文、内部の因果記録、Treasury、Seed と疑似乱数生成器の状態、Turn より先の未来の履歴、災害の内部 Risk と Roll、未点検の生 Condition。`ObservedCondition` は点検済み (`InspectedTurn > 0` かつ処理済みターン以下) の建物だけに設定し、未点検なら null。自分自身の `MedievalState` を MeshBuilder、Camera、情報層、ラベルへ渡さない。カメラ操作前後の状態 hash は不変。

層のマーカーは `MedievalOverlayMarker` の `Kind`、`Id`、`DistrictId`、`SubKind`、`Shape`、`Value`、`LabelKey` だけを持つ。危険度層は点検済み建物の `ObservedCondition`、確定した災害履歴、確定した修繕履歴だけを使う。色だけに頼らず、リング、十字、柱、菱形、波、炎、四角などの形状と凡例の文字を併用する。

## 30種類の建物の網羅

初期 seed 4242 の240棟に30種類すべてが含まれ、最大384棟の検査場面では既存テンプレートと安定IDだけを使って複製した (`MedievalMapSelfCheck.BuildMaximumState`)。fixture と golden は変更していない。対応表の生データは `docs/medieval-map/building-types.json`。

| 建物種類 | 視覚家族 | 作り分けの要点 |
|---|---|---|
| house | house | 切妻屋根の木骨家屋 |
| tenement | house | 背の高い木骨長屋 |
| merchanthouse | merchant | 日除け付きのれんが商家 |
| market | merchant | 縞日除けの露店 |
| tavern | house | 吊り看板付き家屋 |
| inn | house | 別棟付き宿屋 |
| tradinghouse | merchant | 小塔付きれんが商館 |
| workshop | workshop | 煙突付き木骨工房 |
| smithy | workshop | 煙突付き石造鍛冶場 |
| sawmill | workshop | 丸太置き場付き製材所 |
| watermill | workshop | 水車付き製粉所 |
| mill | workshop | 帆付き塔屋 |
| warehouse | warehouse | 大きな扉の倉庫 |
| woodshed | house | 低い片流れの薪小屋 |
| stable | house | 柵付きの低い厩 |
| castle | castle | 隅塔付き石造天守 |
| townhall | civic | 鐘塔付き石造役所 |
| barracks | civic | 長い石造兵舎 |
| gatehouse | civic | 二本塔の関所 |
| temple | temple | 尖塔付き寺院 |
| school | civic | 切妻屋根のれんが学校 |
| infirmary | civic | 煙突付き施療院 |
| graveyard | temple | 低い囲いと墓標 |
| wellhouse | civic | 屋根付き井戸屋 |
| sharedwell | civic | 石の共同井戸 |
| farm | farm | 農家と畝 |
| pasture | farm | 柵と低い小屋 |
| pier | pier | 支柱付き木桟橋 |
| dock | pier | 木甲板と荷箱 |
| sluice | civic | 石造の水門 |

## fixture と golden の SHA-256

計画Bでは fixture と golden を変更していない。基準時点の値は次のとおり。

- `medieval-balance.json`: `bae165fccc1b306939a55750337b6c0f8bc7d0f9cc6aa34f80256717e5888565`
- `medieval-districts.json`: `546c91bdded1e128df1165fbec4f238de01cb811fc49e8c888c14328cf03adcd`
- `medieval-keywords.json`: `4308f55749b561ae381b7b3b1a8cd1f92f89f77c0b0ee09e16e9c6239725a6fe`
- `medieval-endings.json`: `b82199752e2324429524e126a74aea72cb990e23de8092d51cb4fd9f5c97afe3`
- `medieval-city-seed4242.json`: `2b8a9d431cb5c12d06d3732fd8d4cff6872399195330bb492f340daa12bfd2ea`
- `medieval-20turn-final.json`: `fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e`
- `medieval-20turn-summary.json`: `29d431ca355e0482e17aa39b5768544b111df4f005dcf7145f24f12ec1cd6636`

## スクリーンショット

実行時の出力先は `out/medieval-map/` (無視規約の対象)。PR から参照できる代表画像と生記録は `docs/medieval-map/` に保存した。

代表画像:

- `docs/medieval-map/city_normal_ja.png`: 全市、通常、日本語、文字スケール1
- `docs/medieval-map/city_normal_en_scale130.png`: 全市、通常、英語、文字スケール1.3
- `docs/medieval-map/city_roads_ja.png`: 全市、道路、日本語、文字スケール1
- `docs/medieval-map/city_water_en_scale130.png`: 全市、水、英語、文字スケール1.3
- `docs/medieval-map/city_landvalue_ja_scale130.png`: 全市、地価、日本語、文字スケール1.3
- `docs/medieval-map/city_risk_ja_scale130.png`: 全市、危険度、日本語、文字スケール1.3
- `docs/medieval-map/district_market_normal_ja_scale115.png`: 市場地区、通常、日本語、文字スケール1.15
- `docs/medieval-map/district_market_normal_en_scale130.png`: 市場地区、通常、英語、文字スケール1.3
- `docs/medieval-map/district_market_water_en_scale115.png`: 市場地区、水、英語、文字スケール1.15
- `docs/medieval-map/risk_inspected_ja.png`: 点検済み建物と確定災害・修繕を1件ずつ持つ検査状態の危険度層

目視した組合せ (画像を実際に開いて確認):

- 全市 normal 英語 1.3 (`city_normal_en_scale130.png`)
- 全市 roads 日本語 1.0 (`city_roads_ja.png`)
- 全市 water 英語 1.3 (`city_water_en_scale130.png`)
- 全市 landvalue 日本語 1.3 (`city_landvalue_ja_scale130.png`)
- 全市 risk 日本語 1.3 (`city_risk_ja_scale130.png`)
- 市場地区 normal 日本語 1.15 (`district_market_normal_ja_scale115.png`)
- 市場地区 water 英語 1.15 (`district_market_water_en_scale115.png`)
- 点検済み状態の risk 日本語 1.0 (`risk_inspected_ja.png`)

未目視の組合せ: 上記以外の53枚の `out/medieval-map/fit_*.png` と、`docs/medieval-map/city_normal_ja.png`、`docs/medieval-map/district_market_normal_en_scale130.png` は機械検査のみで、画像の目視は未実施。全市と全8地区の270組合せは機械検査でラベル境界と操作領域を確認済み。

## 性能の生記録と計測環境 (B5)

Editor 自己検査の `MedievalMapMetrics.Measure` で、同一のカメラ条件 (全市、Normal 層、日本語、文字スケール1、1280x720 オフスクリーン) のまま、ウォームアップ30フレームの後、120フレームを同期描画して計測した。生のフレーム時間配列を含む完全な記録は `docs/medieval-map/metrics.json` に置く。

- 実行環境: Unity `6000.3.28f1`、Editor (batchmode)、Linux 7.3 NixOS 26.11 64bit、16 論理プロセッサ、グラフィックス `AMD Radeon 860M Graphics (radeonsi, krackan1, ACO, DRM 3.64, 7.3.4)`、バックエンド `OpenGLCore`
- 描画条件: 1280x720、MSAAなし (antiAliasing=1)、計測中のみ `QualitySettings.vSyncCount=0`、`Application.targetFrameRate=-1`、目標60fps
- 初期240棟: GameObject 90、建物用 GameObject 0、Renderer 20、有効 Renderer 12、近景三角形 10220、遠景三角形 4016、平均 `0.2980` ms、最短 `0.0814` ms、P95 `1.3130` ms、最大 `1.4448` ms、`3355.66` fps
- 最大384棟: GameObject 90、建物用 GameObject 0、Renderer 20、有効 Renderer 12、近景三角形 16186、遠景三角形 6320、平均 `0.2967` ms、最短 `0.0855` ms、P95 `1.3314` ms、最大 `1.5179` ms、`3370.08` fps
- 判定: Editor の同一PC条件で平均 fps が60以上。`PcScene_Meets60FpsTarget` は pass。
- 未測定: リリース版プレイヤーの性能、実機モバイル45fps、他PC。Editor の数値はリリース版の達成を意味しない。モバイル実機計測は C6 に残す。

## 最終検査結果

- `DOTNET_ROLL_FORWARD=Major dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj --nologo`: 380件通過、失敗0、スキップ0
- Editor自己検査 (`MedievalMapSelfCheck.Run`): 17件すべて PASS。`docs/medieval-map/selfcheck-report.json` に同じ結果を保存。
- `scripts/ci/run-checks.sh linux`: ALL GREEN。現行 batch 8本と再現性確認が PASS。
- `scripts/ci/run-checks.sh linux-release`: ALL GREEN。現行 batch 8本と再現性確認が PASS。
- 現行 stateHash 8本:
  - `01-normal.json`: `4b81fdab7b77a2488aad876bf62886204001b3191d5383f57d53051f88a8b4f2`
  - `02-loophole.json`: `439080a2d3e8d147591af4a13c94ce131d0a9bac2a408b20e7592e6abf622e42`
  - `03-hierarchy.json`: `ff3b6013d6cd22b7323dedbc0c6b42e929ecbb1f6c7c6a20e98f8b1c8c830d6f`
  - `04-sunset.json`: `1d3c2d9baa9467798ecdb85c56e0c8925c54c9611a3d73a316fa4269016666b7`
  - `05-ending.json`: `cfddf2e18d1a574bd6be045b15efcc5cef926f9b63952c69130b61ac0b0b5050`
  - `06-reproducible.json`: `10fbd22f885c84918b49fb82bf30a1e062a2600cab76cdbd65a843ab522c8f61`
  - `07-rule-distortion.json`: `88c843b20333323c2aaf0ed62c3b81adc70f74e34de84fe575e0414f91b4a0c7`
  - `08-economic-distortion.json`: `11730130792006a9800750108801e96965a257d61fbd6de40bed4cfc90418772`
- A9 golden 再計算: B0 で `MedievalStateSerializer.Hash` により `fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e` を独立確認。計画Bでは core と golden を変更していない。

## 未実施・未確認

- リリース版プレイヤーでの性能計測と、モバイル実機の45fps計測は未実施 (C6)。Windows、IL2CPP、Android のビルド/実行も未実施。
- 計画Cの橋渡し、SLM、机UIへの組込み、本番コンテンツ、中世版 batch、別プロセス検査、`tests/batch/medieval/` は対象外で未実施。
- `BridgeBootstrap` と `DeskView` へ `MedievalMapView` を登録していない。既定の起動時挙動は変えていない。
- B3 は実装と検査を同時に追加したため、機能未実装のみによる RED を単独では記録していない。B3 の初回実行は検査コードのコンパイルエラーで、修正後に GREEN を確認した。
- `docs/medieval-map/` のうち目視した8枚以外の代表画像と、`out/medieval-map/` の53枚は目視未実施。
- 基準ブランチの `.github/workflows/release.yml` は別判断で残す例外であり、本ブランチでは変更していない。リリースworkflowは実行していない。
- Unity の動的フォントアセットは自己検査実行で作業ツリー上に一時的な更新が出ることがあるため、コミット対象から除外して基準内容へ戻した。

## 未決事項・仕様矛盾

- 設計書と実装計画に反する仕様矛盾は見つかっていない。設計書と実装計画は編集していない。
- 中世版の本番キーワード、エンディング、建物コスト、平衡値は引き続き未決 (C1)。計画Aの A専用 fixture を本番値として扱っていない。
- 危険度層のマーカー形状と凡例文、地価層の地区ラベルへの数値併記は、既存の低彩度パレットと凡例規約を継承したBの実装判断。
- 性能の目標は設計書§8のとおり PC 60fps とモバイル実機45fps。Editor の数値だけではリリース版やモバイルの達成とはみなさない。
