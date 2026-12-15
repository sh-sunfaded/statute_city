# S2 検査ブリッジ

設計書 v0.6 §6・§9 (S2) の検査ブリッジ。ゲームに内蔵するローカルHTTPサーバーで、外部からコアを叩き、バッチ検査6本を流す。

## 構成

| パス | 内容 |
|---|---|
| `src/StatuteCity.Bridge/` | ブリッジ本体。netstandard2.1 + C# 9、UnityEngine非依存 (asmdef同梱)。HTTPサーバー、ルーティング、認証、bridge.json、ログ |
| `tools/StatuteCity.BridgeHost/` | ヘッドレスの.NETホスト。Unityなしでブリッジを起動する (グラフィックスなし、/screenshot は 503) |
| `tools/StatuteCity.BatchCheck/` | バッチ検査CLI。ホストを起動し、6本を流して判定し、レポートを出す |
| `tools/StatuteCity.Testing/` | シナリオ読み込み、期待値の判定、ブリッジクライアント、子プロセス起動 (テストとCLIで共用) |
| `unity/StatuteCity/` | Unityプロジェクトの最小構成。ブリッジの起動、メインスレッドへの受け渡し、スクショ、簡易ビュー、ビルドスクリプト |

## 契約

- 待ち受けは `127.0.0.1` のみ。接続元がループバック以外なら 403。
- すべてのエンドポイントで `Authorization: Bearer <token>` が必要。トークンは起動ごとに256ビットの乱数 (OSの暗号論的乱数。ゲームのPRNGとは無関係) で、`-bridgeToken`/`--token` で固定もできる。
- 起動時に `bridge.json` を書き出し、停止時に削除する。書き込みは一時ファイルからの置き換えで行うので、ポーリング側が書きかけを読むことはない。

```json
{"host":"127.0.0.1","pid":12345,"port":41791,"protocolVersion":"1","token":"<64桁の16進>"}
```

- 応答はすべて canonical JSON (キーはOrdinal順)。成功は `"ok":true`、失敗は `{"ok":false,"error":{"code":"...","message":"..."}}`。
- HTTP/1.1、1接続1リクエスト (`Connection: close`)、本文は `Content-Length` のみ (chunked は 400)。`Expect: 100-continue` に対応する。

### エンドポイント

| メソッド・パス | 内容 | 成功時の本文 |
|---|---|---|
| `GET /health` | 生存確認。ゲームスレッドで実行するので、メインループが止まっていれば 503 になる | `status`, `protocolVersion`, `seed`, `turn`, `runEnded`, `screenshot` (撮影手段の有無) |
| `GET /state` | 盤面 + 重み + 解釈結果 | `state` (canonical な GameState)、`stateHash`、`validCount`、`lastReport` (直前の /law の解釈結果。/reset 後は null) |
| `POST /law` | 本文 `{"statutes":["条文1","条文2"]}` を1ターンとして投入する | `report` (ターン番号、各条文のルール、軸ごとのΔ、脱法の発火、終了とエンディング)、`stateHash` |
| `POST /reset?seed=N` | シードを指定して初期化する (N は32ビット整数) | `state`, `stateHash`, `validCount` |
| `POST /screenshot` | 画面をPNGに保存する | `path`, `width`, `height`, `bytes` |
| `GET /log?tail=N` | ログの末尾N行 (既定100、上限1000)。トークンは記録しない | `lines` |

`state` を canonical JSON に戻して SHA-256 を取ると `stateHash` と一致する。バッチ検査はこれも毎回確かめる。

S3 で `POST /narrate`、`POST /interpret`、`GET /slmlog` を追加した (SLM 層。状態は変えない)。仕様は `docs/s3-slm.md`。

### ステータスコード

| コード | 場面 | error.code の例 |
|---|---|---|
| 200 | 成功 | |
| 400 | 入力の誤り: 本文がJSONでない、statutes が空、空白だけの条文、seed がない・不正、tail が不正、終了済みのrunへの /law、壊れたHTTP | `invalid_input`, `run_ended`, `bad_request` |
| 401 | トークンがない・違う (未知のパスでも先に 401 を返す)。`WWW-Authenticate: Bearer` を付ける | `unauthorized` |
| 404 / 405 | 未知のパス / メソッド違い (`Allow` を付ける) | `not_found`, `method_not_allowed` |
| 413 | 本文が上限 (既定256KiB) を超える | `payload_too_large` |
| 500 | コアやブリッジの不具合、スクショの失敗 | `internal`, `capture_failed` |
| 503 | ゲームスレッドが10秒以内に応答しない、グラフィックスデバイスがない、スクショが15秒以内に終わらない | `game_thread_timeout`, `screenshot_unavailable`, `screenshot_timeout` |

設計書の「401/400/500/503 (mcvs準拠)」を基本にし、HTTPとして必要な 403/404/405/413 を加えた。mcvs (minecraft-vibe-support) 本体はこのセッションからは参照できないので、エラー本文の形とコード名はこのリポジトリで定めたものである。

### スレッド

接続の受け付けは専用スレッド1本で行い、各接続の読み書きは非同期I/Oで処理する (スレッドプールのスレッドを待ちで塞がない)。何も送らない接続はタイムアウト (既定5秒) で閉じる。タイムアウトは CancellationToken ではなくソケットを閉じることで実現しており、Unity の Mono/IL2CPP でも同じように効く。ゲーム状態に触る処理はすべて `IBridgeDispatcher` を通す。Unityではメインスレッドの Update でキューを処理し、ヘッドレスホストでは1本のロックの下で実行する。同時に来た /law は直列に処理される。

開発中、接続ごとに同期読み取りでスレッドを塞ぐ実装では、同時リクエストが多いとスレッドプールが枯渇し、読み取りタイムアウトまで詰まる現象が出た。非同期I/Oに改めて解消し、`IdleConnectionsDoNotBlockOtherRequests` と `ConcurrentLawsAreSerialized` で回帰を検査している。

## バッチ検査の実行

```
dotnet build
dotnet tools/StatuteCity.BatchCheck/bin/Debug/net8.0/StatuteCity.BatchCheck.dll --report out/batch-report.json \
  -- dotnet tools/StatuteCity.BridgeHost/bin/Debug/net8.0/StatuteCity.BridgeHost.dll --bridge-json {bridgeJson}
```

- `--` 以降がホストの起動コマンドで、`{bridgeJson}` は bridge.json の書き出し先に置き換わる。
- 6本をプロセスAで順に流す。`separateProcess: true` のシナリオ (⑥) は、新しく起動したプロセスBでもう一度流し、両プロセスのハッシュと期待値を比べる。
- 最後に /screenshot を1回呼ぶ。503 は「unavailable」として記録し、`--require-screenshot` を付けたときだけ失敗にする。
- 終了コード: 0 = 全緑、1 = 失敗あり、2 = 使い方の誤り。

Unityのプレイヤーで流す場合 (グラフィックスが必要なので `-nographics` は付けない。Linuxでディスプレイがなければ xvfb-run を使う):

```
./scripts/sync-unity-plugins.sh
Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildLinux
dotnet tools/StatuteCity.BatchCheck/bin/Debug/net8.0/StatuteCity.BatchCheck.dll --require-screenshot --startup-timeout 180 \
  -- xvfb-run -a unity/StatuteCity/Build/Linux/StatuteCity.x86_64 -batchmode -logFile - -bridgeJson {bridgeJson}
```

## Unity側

- `scripts/sync-unity-plugins.sh` が Core と Bridge を Release でビルドし、`Assets/Plugins/StatuteCity/` にDLLとしてコピーする。ソースではなくDLLを使うのは、dotnet test で検査したものと同じコードを動かすためと、`data/*.json` をDLLへの埋め込みのまま使うため。
- `BridgeBootstrap` は `RuntimeInitializeOnLoadMethod` で自動生成されるので、シーンの準備は要らない (ビルドスクリプトが空のブートストラップシーンを作る)。
- ブリッジが起動するのは、エディタ、Development Build、`-batchmode`、または `-bridge` を付けたとき。`-noBridge` で止められる。リリースビルドでは既定で起動しない。
- スクショは `Camera.Render` を RenderTexture に描いて `ReadPixels` で読む。`-batchmode` で不安定な `WaitForEndOfFrame` に頼らないため。画面は OnGUI ではなくメッシュと TextMesh で描く (Camera.Render に写るように)。

## Unityでの確認結果 (2026-12-15, Unity 6000.3.28f1, Linux)

- Unity側スクリプトは Unity 6.3 でそのままコンパイルが通った (CSエラー・警告なし)。`FindAnyObjectByType`、`Shader.Find("Sprites/Default")`、`Resources.GetBuiltinResource<Font>` も問題なし。
- エディタ再生中のブリッジ、`BuildLinux` のプレイヤー (`-batchmode`、`-nographics` なし) のどちらでも、バッチ6本が全緑。stateHash は `HANDOVER.md` §1 の表と一致し、⑥ はプロセスA/Bで一致した。
- スクショは3ゾーン・16本の重みバー・状態表示 (seed、turn、statutes、loopholes) が描かれていることを目視で確認した。
- IL2CPP でも同じ結果になった。`BuildPlayer.BuildLinuxIl2cpp` (出力は `Build/LinuxIl2cpp/`、`GameAssembly.so` ができる) でビルドしたプレイヤーで、バッチ6本が全緑、stateHash は Mono と同一、⑥ は2プロセスで一致、スクショも通った。IL2CPP での埋め込みリソース (`data/*.json`) の読み込みと NFKC 正規化は .NET と一致している。
  - `BuildLinux` は Mono、`BuildLinuxIl2cpp` は IL2CPP に、ビルドごとにバックエンドを固定する (プロジェクト設定の値に依存しない)。
- Windows (`BuildPlayer.BuildWindows`、Mono のみ。Unity に Windows 用の IL2CPP のバリエーションは入っていない) のプレイヤーも、Linux 上の wine 11 (`wine StatuteCity.exe -batchmode -logFile - -bridgeJson {bridgeJson}`) でバッチ6本が全緑、stateHash は Linux と同一、⑥ は2プロセスで一致、スクショも通った。実機の Windows ではなく wine 上での確認であり、スクショの保存先は wine のプレフィックス内 (`C:\users\<user>\AppData\LocalLow\DefaultCompany\StatuteCity\screenshots\`) になる。
- Android 実機 (motorola edge 40 neo、Android 15、arm64-v8a) でも、IL2CPP / ARM64 の Development APK でバッチ6本が全緑、stateHash は Linux・Windows と同一、⑥ は2プロセス (アプリの再起動) で一致、スクショも通った。ブリッジは端末のループバックで待ち受け、`adb forward` でホストに繋ぐ。INTERNET 権限は `BuildAndroid` が強制的に付ける。
  - ビルド: `Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildAndroid` (出力 `Build/Android/StatuteCity.apk`)
  - インストール: `adb install -r -t unity/StatuteCity/Build/Android/StatuteCity.apk`
  - 検査: `StatuteCity.BatchCheck --require-screenshot --report out/batch-report.json -- scripts/android-bridge-launch.sh {bridgeJson}`。ラッパーはアプリを再起動し、端末の `bridge.json` (`/sdcard/Android/data/<pkg>/files/`) を待って、ポートを `adb forward` し、ホスト側の `bridge.json` を書く。環境変数 `ADB` (adb のパス) と `ANDROID_SERIAL` (端末) を使える。
  - 端末ではアプリを同時に2つ動かせないので、BatchCheck はスクショをプロセス B (⑥ の再実行) の起動より前に撮るようにした。結果の内容は変わらない。
  - スクショは端末内 (`.../files/screenshots/`) に保存されるので、見るときは `adb pull` で取り出す。

### 確認できたコマンド列 (CIで使う形。S4 でこの手順を `scripts/ci/run-checks.sh` にまとめた。`docs/s4-ci.md`)

```
dotnet test
./scripts/sync-unity-plugins.sh
Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildLinux
dotnet build tools/StatuteCity.BatchCheck
dotnet tools/StatuteCity.BatchCheck/bin/Debug/net8.0/StatuteCity.BatchCheck.dll --require-screenshot --startup-timeout 180 --report out/batch-report.json \
  -- unity/StatuteCity/Build/Linux/StatuteCity.x86_64 -batchmode -logFile - -bridgeJson {bridgeJson}
```

- `dotnet test` だけではBatchCheckがビルドされない。上のように `dotnet build` を別に走らせる (または `dotnet build` をソリューション全体で先に実行する)。
- ディスプレイがない環境では起動コマンドの先頭に `xvfb-run -a` を付ける。
- エディタ再生中のブリッジに流す場合は `--attach <persistentDataPath>/bridge.json` を付け、`--` 以降はプロセスB用の起動コマンドだけにする。
- スクショの保存先は `Application.persistentDataPath/screenshots/` (Linuxでは `~/.config/unity3d/<会社名>/<製品名>/screenshots/`)。

### 環境ごとの注意

- .NET 8 のランタイムがなく .NET 10 だけがある環境では、`DOTNET_ROLL_FORWARD=Major` を付ければ net8.0 のテストとツールがそのまま動く。
- NixOS ではUnity本体が共有ライブラリを見つけられない。`unityhub` の FHS 環境 (`unityhub-fhs-env`) の下で Unity とプレイヤーを起動する。`steam-run` ではGTK3が足りず起動しなかった。
- NixOS で IL2CPP をビルドすると、Unity 同梱の clang が `libncurses.so.6` を見つけられず失敗する。FHS 環境の中で `env LD_LIBRARY_PATH=<64ビット版 ncurses の lib> Unity ...` のように渡すと通る (nix ストアの `*-ncurses-6.6/lib` のうち ELF クラスが 64 ビットのもの)。
- エディタをバックグラウンドで起動する場合は、起動したシェルが終わるとプロセスも止められることがある。呼び出し元が生きている間だけ動かすこと。

## 未確認の点

- Android の AAB (リリース用) と Development Build でないビルドでのブリッジ停止は未確認。実機の確認は Development APK のみ。
- 実機の Windows での確認 (wine 上のみ)。
