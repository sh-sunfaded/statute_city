---
name: "statute-city-desk-proto-prompt"
title: "Statute City 本格机UI試作プロンプト v1.1"
type: "text/markdown"
---

# Statute City 本格机UI試作プロンプト v1.1 (2026-12-18)

このプロンプトは、AIコーディングエージェントにそのまま渡して、机のUIを「机の上で作業しているような本格的なUI」に試作改修させるためのもの (演出全部盛り、配置は試作で再検討可、試作ファースト)。正本はこのcanvas。repo `sh-sunfaded/statute_city` の `prompts/` にも同期する。

---

## プロンプト本文 (ここから下をそのまま渡す)

あなたは Unity 6.3 LTS (.NET 8) 製ゲーム「Statute City」の机のUIを、「机の上で作業しているような本格的なUI」に試作改修する。対象repo: `sh-sunfaded/statute_city` (main)。現行は uGUI のカラム机プロト (コミット `205df154`)。方針: 前作 imperial-decree はTS描画の制約があったが、今回はUnityに制約がないので、diegetic な「机の上の作業」感を演出全部盛りで試作する。

### 必読の参照 (この順で読むこと)

1. `spec/statute-city-ui-spec-v1.0.md` (正本) の §1〜§9 と、§11「本格机UI試作方針」(2026-12-18 採決 D6〜D8。このタスクの方針の正本)
2. `docs/ui-desk.md` (現行 uGUI 実装メモ。構成表・決定の読み・検査手順)
3. `docs/device-check-edge40neo.md` の実機検収記録 (ブランチ `feat/device-check-edge40neo`、コミット `44b2589b8`。発見事項9件と配置決定「2列+タブ既定」)
4. 前作 `sh-sunfaded/imperial-decree` の `src/ui/theme.ts` / `src/ui/desk/deskConstants.ts` / `src/ui/panels/` (配色とレイアウト数値の基準。権利は本人に属するので流用フリー)

### 試作すること (D6: 演出全部盛り)

- 3Dの机 (`Resources/Ui/Desk/Wood.jpg`、ambientCG Wood066 CC0) を斜め上からのパースカメラで見せ、紙パネルが机の上に「乗っている」構図にする
- 紙パネルに厚み (端がわずかに見える程度) と落ち影をつける。realtime影は禁止 (ブロブ影か焼き影)
- 朱判子を物理スタンプ風にする: 押下で沈み込み、朱インクがにじむ演出 (`PaperArt.cs` でコード描画)
- ポインタ位置によるうっすらパララックス (数px)。「動きを減らす」設定で無効化
- 照明: 机の上のデスクランプ風の暖色ライト。モバイルでは焼き込み (baked) 前提。realtime point light とその影は使わない
- DOF (被写界深度): 設定項目「奥行きのぼかし」を追加し、モバイル既定off / PC・エディタ既定on。「動きを減らす」や性能の自動調整が入ったらoffに倒れる
- 効果音: 押印・紙めくり・タブ切替に CC0 の音をつける (ライセンスファイルを同梱し `docs/assets.md` に追記)。ミュート設定つき
- キーボード表示中は机ごと持ち上げて、入力欄と朱判子が隠れないようにする (実機検収の発見6の対策)

### 配置 (D7: 試作で再検討可)

- 自動判定でこの端末 (960x432dp) は「2列+タブ」になる方向で試作し、設定「配置」で 1列+タブ / 3列 と実機スクショで見比べられるようにする
- 実機検収の発見1〜5 (3列で新聞本文が見出しに重なる、1列・2列でRIA見込みが見えない、3列で台帳詳細ラベルが切れる、D4の省略文言が画面下端で見切れる、文字1.3で残り字数行が切れる) はこの試作で直す

### 禁止・制約 (試作でも維持)

- レンダーパイプラインはビルトインのまま (URP不使用)。URPへの移行は別判断なのでしない
- ゲームロジック (コア/ブリッジ/バッチ) には一切触れない。stateHash 不変、バッチ8本全緑、dotnet test 全緑がDoD
- モバイル性能: 実機 edge 40 neo で 60fps 目標 (最低45fps) を `dumpsys SurfaceFlinger --latency` で計測して記録すること。realme影なし、ライトは焼き、ポストプロセスはDOFのみ (モバイル既定off)
- 横画面固定・セーフエリア内・タップ領域は指で押せること・文字は最小10px相当で読めること
- アセットは無料 + CC0/OFL のみ。ライセンス本文を Assets 内に同梱し `docs/assets.md` と一致させる
- トウィーンは自作の `Tweens.cs` のみ。DOTween は入れない
- main への直接 push は禁止。専用ブランチ (例: `feat/desk-proto-v11`) で作業し、完了後に push して「pushしたよ」と報告する

### 検収 (Definition of Done)

- バッチ8本全緑 + stateHash 不変 + dotnet test 全緑
- `scripts/ci/run-checks.sh linux` と `linux-release` が全緑 (スクショ検査含む)
- 実機 edge 40 neo: `scripts/ci/android-device-check.sh` で `{"errors":[],"ok":true}`、チェックリスト再走、fps計測、スクショ一式
- 発見事項1〜5の修正を実機スクショで確認
- 結果を `docs/ui-desk.md` と実機検収記録に追記

以上。わからないことがあれば設計書を必ず確認してから実装すること。設計書と矛盾する実装はしないこと。

---

## メモ (プロンプトの使い方)

- このプロンプトはコーディングエージェントに渡す想定。渡すときは「プロンプト本文」のセクションだけを抜き出す
- 実機での確認が必要な部分があるので、edge 40 neo を USB 接続したマシンで動かす
- 変更履歴はこのcanvasの末尾に追記する

- 2026-12-18: v1.1作成。D6〜D8 (演出全部盛り・配置は試作で再検討可・試作ファースト) を反映。調査ループ10 (Unityモバイル描画コスト) の制約を技術制約に反映- 2026-12-18: v1.2 (Linux PC優先版) に supersede された。Android実機対応はD9により後回し