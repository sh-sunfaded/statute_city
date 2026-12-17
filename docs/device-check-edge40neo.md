# 実機チェック手順 (motorola edge 40 neo)

対象: 机のUI (uGUI) プロトタイプ (main `205df154` 時点)。DoD は UI詳細設計書 v1.0 §9 項目3 と `docs/ui-desk.md` の未確認項目。

## 0. 前提

- 実機 (edge 40 neo) を USB 接続したマシンで実行する。`adb devices` が `device` を返すこと。
- `UNITY` に Unity 6000.3.28f1 の実行ファイルパスを入れる (環境変数の一覧は各スクリプト冒頭参照)。
- 今回の配布物は debug キー署名 (テスター配布用)。アプリIDは `com.DefaultCompany.StatuteCity`。

## 1. リリース版の配布物を作って実機で起動確認

```sh
UNITY=... VERIFY_DEVICE=1 scripts/ci/android-release.sh
```

出力は `out/android-release/`: AAB / .apks / universal APK / `device-screen-release.png` / `device-check.log` / SHA256SUMS。
自動確認される項目: DEBUGGABLE でないこと、起動12秒後もプロセス生存、logcat にクラッシュなし、`-bridge` 付きで起動しても `bridge.json` ができないこと、screencap が空でないこと。

## 2. Development APK でバッチ検査 (同じコミット)

```sh
UNITY=... scripts/ci/android-device-check.sh
```

出力は `out/android-device/`: `batch-report.json` (`{"errors":[],"ok":true}` が必須)、`batch.log`、`screenshot.png`、`StatuteCity-dev.apk`。終了コード 0 = 全緑。

参考: バッチの仮想画面で edge 40 neo 相当 (960x432dp、1列+タブ) を先に撮ることもできる。`-deskWidth 2400 -deskHeight 1080 -deskScale 2.5` (`docs/ui-desk.md`)。

## 3. 目視・操作チェックリスト

スクショ: `adb exec-out screencap -p > desk.png` (横画面固定)。fps は `adb shell dumpsys gfxinfo com.DefaultCompany.StatuteCity framestats` の percentile を見る (目安 45fps 以上)。

- [ ] 20:9横画面で全要素がセーフエリア内に収まる (ヘッダと右上HUDを含む)
- [ ] 3ゾーン名・台帳の16本バー・右上HUDが重ならず読める (D1: 即時3軸+要確認8軸+折りたたみ中も小バーで16本が見える)
- [ ] カラム配置が左=書類、中央=地図、右=新聞+台帳になっている
- [ ] 朱判子ボタンが朱色の円形で見える
- [ ] 新聞パネルに SLM 描写 (または定型文) が収まっている
- [ ] 条文入力は Sans、新聞は Serif (D5)。文字が最小10px相当で読める
- [ ] タップ領域が指で押せる (朱判子・タブ・折りたたみ)
- [ ] 縦回転しないこと
- [ ] 条文入力 → RIA見込み (Engine.Preview) → 押印 (朱判子72、1000ms)
- [ ] タブ切替が動く (1列+タブ想定)。「2列+タブ/1列+タブ」と「3列のまま縮小」のどちらにするかをここで決める
- [ ] 脱法時: 新聞の紙フェードが止まり警告枠が出る (D2)、押印演出は維持
- [ ] 5ターン以降: 押印・紙フェード中に机全体タップで演出を省略 (D4)、右下に「タップで演出を省略」
- [ ] 設定画面の「動きを減らす」「文字 1/1.15/1.3」「配置 自動/3列/2列/1列」が効く
- [ ] 残り字数: 200字を超えると押印させない (仮の値、ui-tuning.json)

## 4. 結果の残し方

スクショとログは `out/` ごと残し、チェック結果はこのファイル末尾の「実機検収記録」に追記して push する。

## 実機検収記録

(未実施)
