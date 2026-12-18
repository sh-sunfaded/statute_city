---
name: "statute-city-desk-proto-prompt-v12"
title: "Statute City 本格机UI試作プロンプト v1.2 (Linux PC優先)"
type: "text/markdown"
---

# Statute City 本格机UI試作プロンプト v1.2 (2026-12-18、Linux PC優先版)

このプロンプトは、AIコーディングエージェントにそのまま渡して、机のUIを「机の上で作業しているような本格的なUI」に試作改修させるためのもの。v1.1 のスコープ変更版: **Android実機対応は後回し、まず Linux PC (バッチ仮想画面) で画面を完成させる** (D9)。正本はこのcanvas。repo `sh-sunfaded/statute_city` の `prompts/` にも同期する。v1.1 は本版に supersede される。

---

## プロンプト本文 (ここから下をそのまま渡す)

あなたは Unity 6.3 LTS (.NET 8) 製ゲーム「Statute City」の机のUIを、「机の上で作業しているような本格的なUI」に試作改修する。対象repo: `sh-sunfaded/statute_city` (main)。現行は uGUI のカラム机プロト (コミット `205df154`)。

**今回のスコープ (D9): Android実機での確認・計測は一切行わない (後続タスク)。まず Linux PC 上で画面を完成させることが目的。** 反復は `-batchmode` の仮想画面スクショ (`-deskWidth 2400 -deskHeight 1080 -deskScale 2.5` など `docs/ui-desk.md` 参照) と `scripts/ci/run-checks.sh linux` / `linux-release` で行う。

### 必読の参照 (この順で読むこと)

1. `spec/statute-city-ui-spec-v1.0.md` (正本) の §1〜§9 と、§11「本格机UI試作方針」(D6〜D9。D9が今回のスコープ)
2. `docs/ui-desk.md` (現行 uGUI 実装メモ。構成表・仮想画面スクショの撮り方・検査手順)
3. `docs/device-check-edge40neo.md` の実機検収記録 (ブランチ `feat/device-check-edge40neo`、`44b2589b8`。発見事項9件のうち見た目に関わるものはPCスクショでも直す。実機固有のもの (キーボード、セーフエリア) は後続)
4. 前作 `sh-sunfaded/imperial-decree` の `src/ui/theme.ts` / `src/ui/desk/deskConstants.ts` / `src/ui/panels/` (配色とレイアウト数値の基準。権利は本人に属するので流用フリー)

### 試作すること (D6: 演出全部盛り)

- 3Dの机 (`Resources/Ui/Desk/Wood.jpg`、ambientCG Wood066 CC0) を斜め上からのパースカメラで見せ、紙パネルが机の上に「乗っている」構図にする
- 紙パネルに厚み (端がわずかに見える程度) と落ち影。realtime影は使わずブロブ影または焼き影
- 朱判子を物理スタンプ風に: 押下で沈み込み、朱インクがにじむ演出 (`PaperArt.cs` でコード描画)
- ポインタ位置によるうっすらパララックス (数px)。「動きを減らす」設定で無効化
- 照明: デスクランプ風の暖色ライト。PCではリアルタイムでもよいが焼き込みでもよい (後続のモバイル最適化で焼きに寄せる前提)
- DOF (被写界深度): 今回はPCで既定onでよい («奥行きのぼかし» 設定つき、「動きを減らす」でoff)。モバイル既定off化は後続タスク
- 効果音: 押印・紙めくり・タブ切替に CC0 の音 (ライセンス同梱 + `docs/assets.md` に追記)。ミュート設定つき
- 実機固有の対策 (キーボード時の机持ち上げなど) は後続。ただしレイアウトは後続で崩れないよう、セーフエリアを意識した余白は残す

### 配置 (D7: PCの仮想画面で見比べ)

- 既定の仮想画面 1280x720 では3列を基本にする。`-deskWidth/-deskHeight/-deskScale` で 2列相当・1列相当のスクショも撮り、見比べて良い方を選ぶ (実機での最終決定は後続)
- 実機検収の発見1〜5 のうちPCスクショで直せるもの (3列で新聞本文が見出しに重なる、RIA見込みが見えない、台帳詳細ラベル切れ、D4省略文言の見切れ、文字1.3で残り字数行が切れる) はこの試作で直す

### 禁止・制約

- レンダーパイプラインはビルトインのまま (URP不使用)。URPへの移行は別判断なのでしない
- ゲームロジック (コア/ブリッジ/バッチ) には一切触れない。stateHash 不変、バッチ8本全緑、dotnet test 全緑がDoD
- 今回は Android ビルド・実機計測 (`android-release.sh` / `android-device-check.sh`) を走らせない
- アセットは無料 + CC0/OFL のみ。ライセンス本文を Assets 内に同梱し `docs/assets.md` と一致させる
- トウィーンは自作の `Tweens.cs` のみ。DOTween は入れない
- main への直接 push は禁止。専用ブランチ (例: `feat/desk-proto-v11`) で作業し、完了後に push して「pushしたよ」と報告する

### 検収 (Definition of Done)

- バッチ8本全緑 + stateHash 不変 + dotnet test 全緑
- `scripts/ci/run-checks.sh linux` と `linux-release` が全緑 (スクショ検査含む)
- 仮想画面スクショ (1280x720 の3列、2列相当、1列相当、文字スケール 1/1.15/1.3、「動きを減らす」on/off、DOF on/off) を `out/` に保存し、UI詳細設計書 §9 の目視チェックリストを埋める
- 発見事項1〜5のうちPCで直せるものの修正をスクショで確認
- 結果とスクショ一覧を `docs/ui-desk.md` に追記

以上。わからないことがあれば設計書を必ず確認してから実装すること。設計書と矛盾する実装はしないこと。

---

## メモ (プロンプトの使い方)

- このプロンプトは Linux PC 上のコーディングエージェントに渡す想定。渡すときは「プロンプト本文」のセクションだけを抜き出す
- v1.1 (実機込み) は本版 v1.2 に supersede。Android実機対応は別タスクで再開
- 変更履歴はこのcanvasの末尾に追記する

- 2026-12-18: v1.2作成。D9 (Android後回し、Linux PCの仮想画面で画面完成を優先) により v1.1 を supersede。DoDをバッチ全緑+PCスクショ目視に変更、実機計測は後続へ