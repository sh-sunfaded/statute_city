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

(チェック欄: [x] = pass、[ ] = fail または一部未確認。詳細は「実機検収記録」の表)

スクショ: `adb exec-out screencap -p > desk.png` (横画面固定)。fps は `adb shell dumpsys gfxinfo com.DefaultCompany.StatuteCity framestats` の percentile を見る (目安 45fps 以上)。

- [x] 20:9横画面で全要素がセーフエリア内に収まる (ヘッダと右上HUDを含む)
- [x] 3ゾーン名・台帳の16本バー・右上HUDが重ならず読める (D1: 即時3軸+要確認8軸+折りたたみ中も小バーで16本が見える)
- [x] カラム配置が左=書類、中央=地図、右=新聞+台帳になっている
- [x] 朱判子ボタンが朱色の円形で見える
- [x] 新聞パネルに SLM 描写 (または定型文) が収まっている
- [x] 条文入力は Sans、新聞は Serif (D5)。文字が最小10px相当で読める
- [x] タップ領域が指で押せる (朱判子・タブ・折りたたみ)
- [x] 縦回転しないこと
- [ ] 条文入力 → RIA見込み (Engine.Preview) → 押印 (朱判子72、1000ms)
- [x] タブ切替が動く (1列+タブ想定)。「2列+タブ/1列+タブ」と「3列のまま縮小」のどちらにするかをここで決める
- [x] 脱法時: 新聞の紙フェードが止まり警告枠が出る (D2)、押印演出は維持
- [ ] 5ターン以降: 押印・紙フェード中に机全体タップで演出を省略 (D4)、右下に「タップで演出を省略」
- [x] 設定画面の「動きを減らす」「文字 1/1.15/1.3」「配置 自動/3列/2列/1列」が効く
- [x] 残り字数: 200字を超えると押印させない (仮の値、ui-tuning.json)

## 4. 結果の残し方

スクショとログは `out/` ごと残し、チェック結果はこのファイル末尾の「実機検収記録」に追記して push する。

## 実機検収記録

実施: 2026-12-18、motorola edge 40 neo (Android 15、arm64-v8a、1080x2400 = 横 2400x1080)、コミット `018dd0c` (main) から作った専用ブランチ `feat/device-check-edge40neo`。ゲームのコア・ブリッジ・バッチには触れていない (stateHash 不変)。証跡の画像・ログは `out/device-check/` (git 管理外。サイズが大きいので push していない)。

### 手順1: リリース版 (`VERIFY_DEVICE=1 scripts/ci/android-release.sh`) → 全緑 (終了コード 0)

`out/android-release/device-check.log`: bundle から導入できた / 起動後もプロセス生存 (pid 11732) / logcat にクラッシュなし / `-bridge` を付けても bridge が開かない / screencap 1,186,317 バイト (`device-screen.png`)。debug キー署名。
SHA256: AAB `7f988a20…8966b`、.apks `596eddb0…7051f`、APK `76a4e3ec…52d23`。

### 手順2: Development APK のバッチ検査 (`scripts/ci/android-device-check.sh`) → 全緑 (終了コード 0)

`out/android-device/batch-report.json` は `{"errors":[],"ok":true,…}`、8 本 + ⑥[B] が PASS、stateHash は従来値のまま (01 `4b81fdab…b4f2`、05 `cfddf2e1…5050`、06 `10fbd22f…8c61`、07 `88c843b2…a0c7`、08 `11730130…8772`)。`screenshot.png` は取得済み。
バッチの仮想画面 (`-deskWidth 2400 -deskHeight 1080 -deskScale 2.5`) のスクショは撮っていない (実機を直接撮ったため)。

### 手順3: チェックリスト (自動の配置 = 1列+タブ。操作は `adb shell input` のタップ/スワイプ。文字は ASCII の数字だけ入力できた)

| # | 項目 | 結果 | 証跡 |
|---|---|---|---|
| 1 | 20:9 横画面でセーフエリアに収まる (ヘッダと右上HUD含む) | pass | 01-initial.png (左右 165px の余白、ヘッダ・設定ボタン・HUD とも内側) |
| 2 | 3ゾーン名・16本バー・HUD が重ならず読める (D1) | pass (1列+タブ)。ただし台帳は下にスクロールしないと詳細7本が見えない。3列では下端のラベルが切れる (発見 3) | 02-tab-map.png, 02-tab-ledger.png, 03-ledger-scrolled.png, 26-ledger-expand.png |
| 3 | カラム配置 左=書類 / 中央=地図 / 右=新聞+台帳 | pass (設定「3列」。自動では 1列+タブになる) | 15-layout-3col.png |
| 4 | 朱判子が朱色の円形 | pass | 01-initial.png |
| 5 | 新聞に SLM 描写 (または定型文) が収まる | pass (1列・2列。定型文。キーを消した状態なので Gemini の描写は出していない)。3列は本文が見出しに重なる (発見 1) | 02-tab-paper.png, 09-paper-after-stamp.png |
| 6 | 条文入力は Sans、新聞は Serif (D5)、最小10px相当で読める | pass (1列・2列)。3列の台帳の詳細ラベルは切れて読めない (発見 3) | 01-initial.png, 09-paper-after-stamp.png |
| 7 | タップ領域が指で押せる (朱判子・タブ・折りたたみ) | pass (朱判子・タブ・台帳の折りたたみ「+ 詳細」とも反応。ただし指ではなく adb のタップ) | 26-ledger-expand.png |
| 8 | 縦回転しない | pass (自動回転 ON + 縦向きへ変更要求でも横のまま) | 18-portrait-request.png |
| 9 | 条文入力 → RIA 見込み → 押印 (朱判子72、1000ms) | **fail (一部)**: 入力と押印 (ターンが進み、入力が消え、新聞が更新) は動く。押印の演出は 12-skip-hint.png に写る。RIA 見込みは 1列・2列では見えない (発見 2)。3列では「影響の見込み (RIA)」が出る | 05-typed.png, 08-after-stamp.png, 12-skip-hint.png, 15-layout-3col.png |
| 10 | タブ切替 (1列+タブ想定) と配置の決定 | pass。配置の決定は後述 | 02-tab-*.png, 15-layout-*.png |
| 11 | 脱法時: 紙フェードが止まり警告枠 (D2)、押印演出は維持 | pass (警告枠・三角・文言・サブ見出し非表示)。「紙フェードが止まる」ことは静止画では判定できず**未確認** | 23-paper-d2-late.png, 26-ledger-expand.png (16/15 と脱法1回) |
| 12 | 5ターン以降: 演出を机全体タップで省略 (D4)、右下に「タップで演出を省略」 | **一部 fail**: ターン6で文言は出るが、画面の下端で切れて半分しか見えない (発見 4)。タップで演出が終わるかは、タップ後 0.5 秒の画像に判子が薄く残っており**判定できなかった** | 12-skip-hint.png, 13-after-skip-tap.png |
| 13 | 設定「動きを減らす」「文字 1/1.15/1.3」「配置 自動/3列/2列/1列」が効く | pass (文字 1.3、配置 3列・2列・自動が効いた。1列は自動がそのまま1列なので個別には押していない。「動きを減らす」は切替で表示が変わることまで確認し、演出の違いは見ていない)。文字 1.3 では書類の残り字数行が下端で切れる (発見 5) | 14-settings.png, 15-layout-*.png, 17-scale13-auto.png |
| 14 | 残り字数: 200字を超えると押印させない | pass (201字で「残り -1 字 (超過)」、押印してもターン17のまま) | 24-over200-before.png, 25-over200-after-stamp.png |

fps (DoD §9-3、目安 45fps 以上): `dumpsys gfxinfo … framestats` は Unity (SurfaceView) では取れなかったので、`dumpsys SurfaceFlinger --latency` で台帳のスクロール中 126 フレームを測った。平均 16.7ms = **59.8fps**、33ms を超えたフレームは 0、最大 33.2ms。→ pass。ただしリリース版ではなく Development APK での測定で、条件は軽い (スクロール中心。押印演出中の測定はしていない)。
クラッシュ: `adb logcat -d` に FATAL / AndroidRuntime / `Could not produce` はなし (`WindowManager … DeadObjectException` は、アプリを入れ直した際の OS の警告)。

### 配置の決定

**既定を「2列+タブ」にする (今は自動 = この端末では「1列+タブ」)。**
- 3列のまま縮小: 一覧性は最も高いが、この端末 (960x432dp) では新聞の本文が見出しに重なり (発見 1)、台帳の下端ラベルが切れ (発見 3)、文字も小さい。実用に耐えない。
- 1列+タブ: 切れや重なりは出ないが、条文を書いたあと結果を見るのに毎回「地図」「新聞」へタブを切り替える。書く → 見る → 書くの繰り返しが核の遊びなので不便。
- 2列+タブ (左=地図、右=書類/新聞/台帳のタブ): 書きながら地図の指標が見え、押印後すぐ結果が見える。切れは書類パネルの下端 (残り字数行と RIA) に出る (発見 2・5) が、1列でも同じ部分が出ており、2列固有の欠点ではない。
- 条件: 2列の書類パネルの下端の切れ (発見 2・5) の修正が先。直らなければ、1列+タブを既定のままにする。
- 変更の仕方は別タスク。自動の判定 (`DeskView` の配置の閾値) を、960x432dp では 2列にする。この作業ではコードを変えていない。

### 発見事項 (修正は別タスク)

1. **3列: 新聞の本文が見出し・サブ見出しに重なり、パネルの外へはみ出す** (15-layout-3col.png)。本文の2段組が右カラムの幅に収まらない。
2. **1列・2列: 書類パネルの「影響の見込み (RIA)」が見えない**。残り字数行の下が切れて、RIA の欄が出ない (05, 06, 15-layout-2col.png)。3列では出る。条文を書いても見込みが確認できず、押印の判断材料が足りない。
3. **3列: 台帳の「詳細」7本の分野名が下端で切れる** (15-layout-3col.png)。バー自体は見える。
4. **D4 の「タップで演出を省略」が画面下端で切れる**。右下の「Development Build」の表示とも重なる (12-skip-hint.png)。セーフエリアの下端の内側に入れる。
5. **文字 1.3 で、書類の「残り字数」行が上下半分に切れる** (17-scale13-auto.png)。文字を大きくした人ほど読めない。
6. **日本語キーボードが入力欄と朱判子を隠す**。入力中の文字が見えず (05-typed.png)、押印するにはキーボードを閉じる必要がある。机全体を持ち上げるか、入力欄を上に寄せる。
7. (観察) 通知のヘッズアップやステータスバーがヘッダと重なる瞬間がある (01 の初回撮影)。OS 側の表示で、アプリ側の問題ではない。
8. (制約) 検査中に日本語の条文は入力できず (adb は ASCII のみ)、RIA の中身・Gemini の描写・条文の解釈結果は実機で見ていない。
9. (環境) 開始時の端末の電池は 7% (USB 給電あり)。性能の測定には影響していないと見ているが、熱・電池は測っていない。

### 後始末

端末のアプリは「配置 自動・文字 1・動きを減らす 切」に戻した (19-settings-restored.png で確認)。自動回転は ON にした。端末には Development APK が入ったまま (リリース版ではない)。
