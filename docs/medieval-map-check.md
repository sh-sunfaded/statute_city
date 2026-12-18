# 中世都市3D地図 計画B 実装・検査記録

## 基準コミットとブランチ

- 実際の基準コミット: `68ab1d6bb6fe9a32420296d9788a2de81ff0df35` (PR #3 のマージコミット)
- ブランチ: `feat/medieval-city-map-b`
- main への直接 push と merge は行っていない。
- 計画Aの独立検収記録は `docs/medieval-core-a.md` の「2026-12-18 追記: 計画A 独立検収記録 (計画B B0)」にあり、本書の B の記録とは分ける。

## B0 計画A独立検収の要約

詳細は `docs/medieval-core-a.md` の B0 追記を参照。

- `scripts/sync-unity-plugins.sh` 成功 (Core DLL と Release 出力の SHA-256 一致)
- `DOTNET_ROLL_FORWARD=Major dotnet test tests/StatuteCity.Core.Tests/StatuteCity.Core.Tests.csproj --nologo`: 380 件通過、失敗0、スキップ0
- `scripts/ci/run-checks.sh linux` と `linux-release`: ALL GREEN、現行8本の stateHash 不変
- 変更範囲は計画Aで許可された新規 Medieval*、A専用 fixture と golden、`TestSupport.cs` への追加、`docs/medieval-core-a.md`、公開用手順の `release.yml` だけ。リリース実行は未検証。
- A9 20ターン golden の最終 hash を `MedievalStateSerializer.Hash` で独立再計算し、`fbd3fc37ac9a382ee98b5ee433bf78e9383592d37c432ff0eb0a1e32b51f3b1e` と一致。中間20ターンの hash と地区・建物・ネットワークの記録も一致 (800項目、不一致0)。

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

除外するもの: W、条文、内部の因果記録、Treasury、Seed と疑似乱数生成器の状態、Turn より先の未来の履歴、災害の内部 Risk と Roll、未点検の生 Condition。`ObservedCondition` は点検済み (`InspectedTurn > 0` かつ処理済みターン以下) の建物だけに設定し、未点検なら null。

層のマーカーは `MedievalOverlayMarker` の `Kind`、`Id`、`DistrictId`、`SubKind`、`Shape`、`Value`、`LabelKey` だけを持つ。危険度層は点検済み建物の `ObservedCondition`、確定した災害履歴、確定した修繕履歴だけを使う。

## 30種類の建物の網羅

初期 seed 4242 の240棟に30種類すべてが含まれ、最大384棟の検査場面でも同じテンプレートと安定IDだけを使って複製した。`MedievalMapMeshBuilder.TypeMappings` の対応表は次のとおり (生データは実行時の `out/medieval-map/building-types.json`)。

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

## スクリーンショット

実行時の出力先は `out/medieval-map/` (無視規約の対象)。代表画像は PR から参照できるよう `docs/medieval-map/` に別途保存する。目視した組合せと未目視の組合せは B6 の節に分けて記録する。

## 性能の生記録と計測環境 (B5)

Editor 自己検査の `MedievalMapMetrics.Measure` で、同一のカメラ条件 (全市、Normal 層、日本語、文字スケール1、1280x720 オフスクリーン) のまま、ウォームアップ30フレームの後、120フレームを同期描画して計測した。生のフレーム時間配列を含む完全な記録は実行時の `out/medieval-map/metrics.json` と `docs/medieval-map/metrics.json` に置く。

- 実行環境: Unity `6000.3.28f1`、Editor (batchmode)、Linux 7.3 NixOS 26.11 64bit、16 論理プロセッサ、グラフィックス `AMD Radeon 860M Graphics (radeonsi, krackan1, ACO, DRM 3.64, 7.3.4)`、バックエンド `OpenGLCore`
- 描画目標: 1280x720、MSAA なし (antiAliasing=1)、計測中のみ `QualitySettings.vSyncCount=0`、`Application.targetFrameRate=-1`、目標60fps
- 初期240棟: GameObject 90、建物用 GameObject 0、Renderer 20、有効 Renderer 12、近景三角形 10220、遠景三角形 4016、平均 `0.3102` ms、最短 `0.0800` ms、P95 `1.3756` ms、最大 `1.5003` ms、`3224.12` fps
- 最大384棟: GameObject 90、建物用 GameObject 0、Renderer 20、有効 Renderer 12、近景三角形 16186、遠景三角形 6320、平均 `0.3004` ms、最短 `0.0852` ms、P95 `1.3056` ms、最大 `1.4637` ms、`3328.95` fps
- 判定: Editor の同一PC条件で平均 fps が60以上。`PcScene_Meets60FpsTarget` は pass。
- 未測定: リリース版プレイヤーの性能、実機モバイル45fps、他PC。Editor の数値はリリース版の達成を意味しない。モバイル実機計測は C6 に残す。
