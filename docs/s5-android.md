# S5 Android 配信

設計書 v0.6 §8・§9 (S5)。Android の AAB と、テスターが入れられる APK / `.apks` を作り、検査レポートを添えて GitHub Release に載せ、実機で起動を確かめる。

## 成果物

| ファイル | 内容 |
|---|---|
| `StatuteCity-<版>.aab` | リリース用 App Bundle (IL2CPP / ARM64 / 非 Development)。ストア提出用 |
| `StatuteCity-<版>-universal.apks` | bundletool の universal アーカイブ (`bundletool install-apks` で入れられる) |
| `StatuteCity-<版>.apk` | 上のアーカイブから取り出した universal APK。端末に `adb install` するか、ファイルを開いて入れられる (提供元不明アプリの許可が要る) |
| `batch-report-android.json` | 実機でのバッチ検査のレポート。Development APK で取る (下記) |
| `batch-screenshot-android.png` / `device-screen-release.png` | バッチ検査中のスクショ / リリース版を起動した画面 |
| `device-check.log` | 実機での起動確認のログ |
| `SHA256SUMS` | 上のファイルのチェックサム |

## 手順

```
UNITY=/path/to/Unity scripts/ci/android-release.sh          # AAB、.apks、APK、実機での起動確認
UNITY=/path/to/Unity scripts/ci/android-device-check.sh      # 実機でのバッチ検査 (Development APK)
```

どちらも `UNITY_WRAPPER` (エディタと同梱 JDK を起動する前置き)、`ADB`、`ANDROID_SERIAL` が使える。環境変数の一覧と終了コードは各スクリプトの冒頭に書いてある。`android-release.sh` は端末がなければ実機確認を飛ばす (`VERIFY_DEVICE=1` なら失敗にする)。

ビルドは `BuildPlayer.BuildAndroidRelease` (リリース) と `BuildPlayer.BuildAndroid` (検査用の Development APK)。版は `STATUTECITY_VERSION` / `STATUTECITY_VERSION_CODE`。

### 実機での起動確認 (`android-release.sh`)

1. AAB から、接続した端末向けの `.apks` を作って `install-apks` で入れる (ストアと同じ分割 APK の経路)。デバッグ可能なビルドでないこと (`DEBUGGABLE` がないこと) も確かめる。
2. 起動して 12 秒後にプロセスが生きていること、logcat にクラッシュ (`FATAL EXCEPTION` など) がないこと。
3. `-bridge` を付けて起動し直しても、ブリッジが開かない (`bridge.json` ができない) こと。
4. 画面を `screencap` で取り、空でないこと。

### リリース版でバッチ検査をしない理由

リリース版にはブリッジを入れていない (モバイルでは Development Build 以外でブリッジを起動しない)。そのため検査レポートは、同じコミットの Development APK で取る (`android-device-check.sh`)。コードは同じで、違うのはビルド設定 (Development フラグ) だけ。

## GitHub Actions

`.github/workflows/release.yml`。`v*` のタグの push、または手動実行 (版を入力) で動き、AAB 等を作って**下書き (draft) の Release** に添付する。公開は内容を見てから手で行う。ランナーは `[self-hosted, linux, unity, android]` (端末を USB で接続したマシンに `android` ラベルを付ける)。

リリース署名を使うには、リポジトリの Secrets に `ANDROID_KEYSTORE_BASE64` (keystore を base64 にしたもの)、`ANDROID_KEYSTORE_PASS`、`ANDROID_KEY_ALIAS`、`ANDROID_KEY_PASS` を入れる。入れなければ debug キーで署名される。

## 判断・注意

- **署名:** 今回の成果物は debug キーで署名している (テスター配布用)。Google Play に出すには、リリース用の keystore を作って上の Secrets に入れる必要がある (keystore の作成と保管はユーザーの判断)。debug キーで署名した AAB は Play にはアップロードできない。
- **アプリ ID:** `com.DefaultCompany.StatuteCity` のままにしてある (Unity の既定値)。公開前に変えるなら `BuildPlayer.AndroidApplicationId` と `scripts/ci/*.sh`、`scripts/android-bridge-launch.sh` の `pkg` を合わせて直す。
- **INTERNET 権限:** リリース版にも付く (ブリッジのコードがソケットを使うため Unity の「自動」判定で付く)。ブリッジはモバイルのリリースビルドでは起動しないので実害はないが、権限を外したければ Player Settings の Internet Access を見直す必要がある (ブリッジのコードを別アセンブリに分けて、リリースビルドから除く方法もある)。
- **ブリッジの起動条件の変更:** Android と iOS では、`-bridge` を渡しても Development Build 以外ではブリッジを起動しない (どのアプリでも追加の引数つきでアクティビティを起動できるため)。設計書 §6 の「`-bridge` 指定時に起動」はデスクトップだけの扱いにした。
