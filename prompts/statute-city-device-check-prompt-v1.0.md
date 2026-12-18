---
name: "statute-city-device-check-prompt"
title: "Statute City 実機チェック実行プロンプト v1.0"
type: "text/markdown"
---

# Statute City 実機チェック実行プロンプト v1.0 (2026-12-18)

このプロンプトは、motorola edge 40 neo を USB 接続したマシン上で動くAIコーディングエージェントにそのまま渡して、机のUI (uGUI) プロトタイプの実機チェックを実施させるためのもの。正本はこのcanvas。repo `sh-sunfaded/statute_city` の `prompts/` にも同期する。

---

## プロンプト本文 (ここから下をそのまま渡す)

あなたは motorola edge 40 neo (Android、横画面 20:9) を USB 接続したマシン上で動くAIコーディングエージェントだ。Unity 6.3 LTS (.NET 8) 製ゲーム「Statute City」の机のUI (uGUI) プロトタイプについて、実機チェックを実施し、結果を記録して報告する。対象repo: `sh-sunfaded/statute_city` (main。実機チェック手順書はコミット `c7a1eb6` で追加済み)。

### 必読の参照 (この順で読むこと)

1. `docs/device-check-edge40neo.md` (実機チェック手順書。このタスクの正本。手順・チェックリスト・記録欄を含む)
2. `spec/statute-city-ui-spec-v1.0.md` の §9 (検査 DoD。項目3が実機検収の基準)
3. `docs/ui-desk.md` (机のUI実装メモ。未実装・未確認の一覧。仮想画面での edge 40 neo 相当スクショの撮り方もここ)
4. `docs/s5-android.md` (Android配信。署名は debug キー、アプリIDは `com.DefaultCompany.StatuteCity`)
5. `scripts/ci/android-release.sh` と `scripts/ci/android-device-check.sh` (環境変数と終了コードは各スクリプト冒頭コメント参照)
6. `HANDOVER.md` の項目22〜25 (実機関連の既知事象: IMGUIはスクショに写らない、端末のテキスト欄はキーボードを閉じるまで文字を返さない、など)

### 環境の注意

- 最初に `adb devices` が `device` を返すことを確認する。返らなければ中断してその旨を報告する
- Unity の実行ファイルは環境変数 `UNITY` で渡す。この環境には .NET 8 ランタイムがなく .NET 10 のみなので、BatchCheck と dotnet test は `DOTNET_ROLL_FORWARD=Major` 付きで動かす
- IMGUI (設定画面) は screencap に写らない。uGUI の机だけが写る。設定画面の確認は手元で目視・操作して行い、結果を文章で記録する

### 実施手順

1. `UNITY=... VERIFY_DEVICE=1 scripts/ci/android-release.sh` を実行する。出力は `out/android-release/` (AAB / .apks / universal APK / `device-screen-release.png` / `device-check.log` / SHA256SUMS)。失敗したらログの末尾を読んで原因を記録する
2. `UNITY=... scripts/ci/android-device-check.sh` を実行する。`out/android-device/batch-report.json` が `{"errors":[],"ok":true}` かつ終了コード 0、`screenshot.png` が取れていること
3. 参考: バッチの仮想画面で edge 40 neo 相当 (960x432dp、1列+タブ) のスクショも撮れる (`-deskWidth 2400 -deskHeight 1080 -deskScale 2.5`。`docs/ui-desk.md` 参照)
4. 実機を手で操作してチェックリストを埋める。スクショは `adb exec-out screencap -p > out/device-check/<名前>.png` で保存する。fps は `adb shell dumpsys gfxinfo com.DefaultCompany.StatuteCity framestats`、クラッシュは `adb logcat -d` で確認する
5. `docs/device-check-edge40neo.md` §3 のチェックリスト全項目に pass/fail と証跡 (スクショ名・ログの該当行) を記入し、「実機検収記録」欄に結果を追記する
6. 未確認だった配置を決定する: 「2列+タブ/1列+タブ」と「3列のまま縮小」を実機で触り比べ、既定値をどちらにするか決めて記録する (設定の「配置」で切替可能)

### 禁止・注意

- ゲームロジック (コア/ブリッジ/バッチ) には一切触れない。stateHash は不変のままにすること
- main への直接 push は禁止。作業は専用ブランチ (例: `feat/device-check-edge40neo`) で行い、完了後に push して「pushしたよ」と報告する
- 実機確認で見つかったUIの問題は、その場で直さず「発見事項」として一覧にまとめる (修正は別タスク。ただし明らかな1行の事故なら直してよい。その場合はコミットメッセージに明記する)
- 署名は debug キーのまま (テスター配布用)。リリース用 keystore には触れない

### 検収 (このタスクの完了条件)

- 手順1・2が全緑 (または失敗原因が記録されていること)
- チェックリスト全項目に記録があること
- 配置の決定が記録されていること
- 発見事項の一覧があること
- `docs/device-check-edge40neo.md` の実機検収記録が埋まっており、専用ブランチに push 済みで「pushしたよ」と報告していること

わからないことがあれば手順書と設計書を必ず確認してから動くこと。手順書・設計書と矛盾する作業はしないこと。

---

## メモ (プロンプトの使い方)

- このプロンプトは、edge 40 neo を USB 接続したマシン上で動くコーディングエージェントに渡す想定。渡すときは「プロンプト本文」のセクションだけを抜き出す
- 実機が接続されていない環境では実行できない (手順1で中断する)
- 変更履歴はこのcanvasの末尾に追記する

- 2026-12-18: v1.0作成。実機チェック手順書 (c7a1eb6) と UI詳細設計書 v1.0 §9-3 に対応