---
name: "statute-city-device-check-prompt-v13"
title: "Statute City 実機チェック後続プロンプト v1.3"
type: "text/markdown"
---

# Statute City 実機チェック後続プロンプト v1.3 (2026-12-18)

このプロンプトは、motorola edge 40 neo を USB 接続したマシン上で動くAIコーディングエージェントにそのまま渡して、本格机UIのAndroid実機後続タスク (D9) を実施させるためのもの。v1.0 (実機チェックのみ) と違い、今回は指定のUI修正も同じブランチで行い、実機で検収する。正本はこのcanvas。repo `sh-sunfaded/statute_city` の `prompts/` にも同期する。

---

## プロンプト本文 (ここから下をそのまま渡す)

あなたは motorola edge 40 neo (Android 15、横画面 2400x1080 = 960x432dp) を USB 接続したマシン上で動くAIコーディングエージェントだ。Unity 6.3 LTS (.NET 8) 製ゲーム「Statute City」の本格机UI (uGUI) について、Android実機の後続タスク (設計書 v1.2 §11 の D9) を実施する。対象repo: `sh-sunfaded/statute_city` (main)。

### 必読の参照 (この順で読むこと)

1. `spec/statute-city-ui-spec-v1.0.md` (現在 v1.2。§9 検査DoD、§11 の D9 と後続タスク一覧、§12 の PC試運転結果と発見F1〜F10の直し)
2. `docs/device-check-edge40neo.md` (v1.0 実機検収の全記録。発見1〜9 と配置の決定「2列+タブ既定にする方針、ただし発見2・5の修正が先」)
3. `docs/ui-desk.md` (実装メモ。「PC試運転」節と「未実装・未確認」節。未確認: トースト、IME経由の日本語入力、実機fps、DOFモバイル既定off、キーボード持ち上げ、セーフエリア微調整、2列+タブ実機判定)
4. `docs/s5-android.md` (Android配信。署名は debug キー、アプリIDは `com.DefaultCompany.StatuteCity`)
5. `scripts/ci/android-release.sh` と `scripts/ci/android-device-check.sh` と `scripts/ci/run-checks.sh` (環境変数と終了コードは各スクリプト冒頭コメント参照)
6. `HANDOVER.md` の項目22〜25 (実機関連の既知事象: IMGUIはスクショに写らない、端末のテキスト欄はキーボードを閉じるまで文字を返さない、など)

### 環境の注意

- 最初に `adb devices` が `device` を返すことを確認する。返らなければ中断してその旨を報告する
- Unity の実行ファイルは環境変数 `UNITY` で渡す。この環境には .NET 8 ランタイムがなく .NET 10 のみなので、BatchCheck と dotnet test は `DOTNET_ROLL_FORWARD=Major` 付きで動かす
- IMGUI (設定画面) は screencap に写らない。uGUI の机だけが写る。設定画面の確認は手元で目視・操作して行い、結果を文章で記録する
- `adb shell input text` は ASCII のみ。日本語の入力はクリップボード経由 (端末のクリップボードに日本語文字列を送る手段があれば使う) か、人の手で入力する。無理なら「未確認」として記録する

### 作業ブランチ

専用ブランチ (例: `feat/device-check-edge40neo-v13`) を main から切って作業する。main への直接 push は禁止。

### フェーズ1: UI修正 (この4項目。UIのみ。コア/ブリッジ/バッチには一切触れない)

1. **DOF (DeskLens のぼかし) のモバイル既定off**: プラットフォーム判定で、Android 実機では既定 off、PC/エディタでは既定 on のままにする (`UiSettings` / `ui-tuning.json` の既定値をプラットフォームで分ける)。設定画面からは切替可能のまま
2. **キーボード表示時に机を持ち上げる (v1.0発見6)**: 条文入力欄 (TMP_InputField) のフォーカス時に、ソフトキーボードの高さ分だけ机 (DeskStage) を上に持ち上げ、入力欄と朱判子がキーボードに隠れないようにする。フォーカスが外れたら戻す。「動きを減らす」時は持ち上げもアニメ短縮
3. **セーフエリア微調整 (v1.0発見4ほか)**: 「タップで演出を省略」の札 (現在ヘッダー中央)、ヘッダ、右上HUD、トースト領域がすべてセーフエリア内に収まるようにする。必要なら `UiMetrics` のセーフエリア計算を調整する
4. **配置の既定をこの端末で 2列+タブに (v1.0の配置決定の条件)**: `DeskView` の配置判定 (2列下限は 900、v1.1で変更済み) が 960x432dp で 2列+タブになることを確認し、ならないなら閾値または dp 換算を調整する。あわせて 2列+タブで書類パネル下端の切れ (旧発見2・5) が出ないかバッチの仮想画面 (`-deskWidth 2400 -deskHeight 1080 -deskScale 2.5`) で確認し、出るなら修正する

フェーズ1の回帰確認 (必須): `scripts/ci/run-checks.sh linux` 全緑かつ stateHash 不変、`DOTNET_ROLL_FORWARD=Major dotnet test` 全緑。stateHash が変わったらコアに触れているので即座に戻す。

### フェーズ2: 実機ビルドと自動検査

1. `UNITY=... VERIFY_DEVICE=1 scripts/ci/android-release.sh` を実行する。出力は `out/android-release/` (AAB / .apks / universal APK / `device-screen-release.png` / `device-check.log` / SHA256SUMS)。失敗したらログの末尾を読んで原因を記録する
2. `UNITY=... scripts/ci/android-device-check.sh` を実行する。`out/android-device/batch-report.json` が `{"errors":[],"ok":true}` かつ終了コード 0、`screenshot.png` が取れていること

### フェーズ3: 実機で目視・操作チェック

スクショは `adb exec-out screencap -p > out/device-check-v13/<名前>.png` で保存する。fps は `adb shell dumpsys gfxinfo com.DefaultCompany.StatuteCity framestats` (取れなければ `dumpsys SurfaceFlinger --latency`)、クラッシュは `adb logcat -d` で確認する。

チェックリスト (v1.0の14項目の再確認 + 後続項目。結果は pass/fail/未確認 と証跡を表に記録する):

- v1.0チェックリスト全14項目 (特に v1.0で fail/未確認だったもの: #9 RIA見込みが 1列・2列で見えるか、#11 脱法時に新聞の紙フェードが実際に止まるか (連続スクショで確認)、#12 5ターン以降の演出省略の札がセーフエリア内に収まるか、かつ机タップで演出が省略されるか)
- 配置: 自動で 2列+タブになるか。1列+タブ、3列との見比べ (書類パネル下端の切れがないか)
- fps 実測: リリース版 (または Development APK と注記つき) で、台帳スクロール中と押印演出中の両方を測り、目安 45fps 以上か記録する
- キーボード: 条文入力欄をタップしてソフトキーボードを出したとき、机が持ち上がって入力欄と朱判子が見えるか (スクショ)。日本語が入力できれば条文を入れて RIA 見込みを確認する
- DOF: 既定でぼかしが off か (ランプは点くか)。設定で on に切り替わるか
- セーフエリア: 全要素がセーフエリア内か (ヘッダ、HUD、省略札、トースト領域)
- トースト: 実機で出せる条件があれば試す (本物のキーは使わない運用)。出せなければ未確認のまま
- 縦回転しないこと、200字超過で押印できないこと

### フェーズ4: 記録と報告

- `docs/device-check-edge40neo.md` の末尾に「後続実機検収 (v1.3、2026-12-18)」として、フェーズ1の修正内容 (コミットハッシュつき)、フェーズ3のチェックリスト表、fps計測結果、発見事項の一覧を追記する
- 専用ブランチにコミットして push し、「pushしたよ」と報告する

### 禁止・注意

- ゲームロジック (コア/ブリッジ/バッチ) には一切触れない。stateHash は不変のままにすること (run-checks で毎回確認)
- main への直接 push は禁止
- 署名は debug キーのまま (テスター配布用)。リリース用 keystore には触れない
- 実機で新たに見つかったUIの問題は、その場で直さず「発見事項」として一覧にまとめる (ただしフェーズ1の4項目の微調整は別)

### 検収 (このタスクの完了条件)

- フェーズ1の4項目の修正が専用ブランチにあり、run-checks linux 全緑 + stateHash 不変 + dotnet test 全緑
- フェーズ2の手順1・2が全緑 (または失敗原因が記録されていること)
- フェーズ3のチェックリスト全項目に pass/fail/未確認 と証跡の記録があること (fps計測と配置の決定を含む)
- 発見事項の一覧があること
- `docs/device-check-edge40neo.md` に後続検収記録が追記され、専用ブランチに push 済みで「pushしたよ」と報告していること

わからないことがあれば手順書と設計書を必ず確認してから動くこと。手順書・設計書と矛盾する作業はしないこと。

---

## メモ (プロンプトの使い方)

- このプロンプトは、edge 40 neo を USB 接続したマシン上で動くコーディングエージェントに渡す想定。渡すときは「プロンプト本文」のセクションだけを抜き出す
- 実機が接続されていない環境ではフェーズ2以降が実行できない (その場合はフェーズ1までを行い、中断した旨を報告する)
- 変更履歴はこのcanvasの末尾に追記する

- 2026-12-18: v1.3作成。v1.0 (実機チェックのみ) の後続として、D9の後続タスク (DOFモバイル既定off、キーボード持ち上げ=発見6、セーフエリア微調整=発見4、2列+タブ既定化と発見2・5の確認、実機fps計測、IME日本語入力とトーストの確認) をフェーズ1〜3に整理。PC試運転 (feat/pc-play-check、main eba7427f1c) 済みのmainが対象
