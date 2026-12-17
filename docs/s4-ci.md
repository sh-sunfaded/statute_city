# S4 CI

設計書 v0.6 §8・§9 (S4)。GitHub Actions で、単体テスト → プレイヤーのビルド (Win / Linux) → バッチ検査 (スクショ付き) → アサート → レポートの添付までを自動化する。Android (AAB / APK) の配信は S5。

## 構成

| パス | 内容 |
|---|---|
| `.github/workflows/ci.yml` | ワークフロー。`main` への push、PR、手動実行で動く |
| `scripts/ci/run-checks.sh` | 1ターゲット分の手順 (プラグイン同期 → プレイヤービルド → バッチ検査 → レポート)。CI でも手元でも同じものを動かす |

ジョブ:

| ジョブ | 実行場所 | 内容 |
|---|---|---|
| `core` | セルフホスト `[self-hosted, linux]` | `dotnet test` (182 件) |
| `unity-linux` | セルフホスト `[self-hosted, linux, unity]` | `run-checks.sh linux` (Mono) |
| `unity-linux-il2cpp` | セルフホスト `[self-hosted, linux, unity]` | `run-checks.sh linux-il2cpp` (Android と同じバックエンド) |
| `unity-linux-release` | セルフホスト `[self-hosted, linux, unity]` | `run-checks.sh linux-release` (開発ビルドでないプレイヤー。stripEngineCode 0 のまま uGUI の机が描かれることをスクショで見る。UI設計書 §9) |
| `unity-windows` | セルフホスト `[self-hosted, windows, unity]` | `run-checks.sh windows` |

Unity の4ジョブは `core` が通ってから動く。成果物 (`batch-report-<target>`) にはバッチ検査のレポート (`batch-report.json`)、ログ、スクショ (取り出せたとき) が入り、失敗しても添付される。

## アサート

`run-checks.sh` の終了コードがそのままジョブの成否になる。

- 0: 全緑。バッチ検査6本 (⑥ は2プロセス) が期待ハッシュと一致し、SLM を有効にしても状態ハッシュが変わらず (`--with-slm`)、スクショが通った (`--require-screenshot`)。レポートが `"ok":true` であることも確かめる。
- 1: ビルドの失敗、検査の失敗、レポートが ok でない。
- 2: 使い方の誤り。

`-nographics` は付けない (スクショが 503 になる)。`-batchmode` のプレイヤーは窓を持たないので、机は仮想画面 1280x720 に描かれ、スクショもその大きさになる (`docs/ui-desk.md`)。

## ランナーの準備 (セルフホスト)

1. ランナーを登録する (Settings → Actions → Runners → New self-hosted runner)。ラベルは `unity` と OS (`linux` / `windows`) を付ける。
2. ランナーのマシンに次を入れる (`core` ジョブも同じランナーで動く): .NET SDK 8 (なければ `actions/setup-dotnet` が取得する)、Unity 6.3 LTS (Linux Build Support の IL2CPP と Windows Build Support (Mono) のモジュールを含める)、`git`、bash (Windows は Git Bash)。
3. Unity のライセンスを、ランナーを動かすユーザーで有効化しておく (Unity Hub でサインインするか、`unity license activate`)。
4. リポジトリの変数 (Settings → Secrets and variables → Actions → Variables) に Unity の実行ファイルのパスを入れる:
   - `UNITY_LINUX_PATH` 例 `/home/<user>/Unity/Hub/Editor/6000.3.28f1/Editor/Unity`
   - `UNITY_WINDOWS_PATH` 例 `C:/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Unity.exe`
5. Linux ランナーにディスプレイがなければ `xvfb-run` を入れる (スクリプトが `DISPLAY` なしのときに自動で使う)。
6. 公開リポジトリにするときは、fork からの PR を承認制にする。ワークフローには fork 由来の PR で Unity ジョブを動かさない条件を入れてある。

## 手元で同じものを動かす

```
UNITY=/path/to/Unity scripts/ci/run-checks.sh linux          # または linux-release / linux-il2cpp / windows
```

任意の環境変数: `UNITY_WRAPPER` (エディタを起動するコマンドの前置き)、`PLAYER_WRAPPER` (プレイヤーの前置き。Linux 上で Windows のプレイヤーを動かすなら `wine`)、`OUT_DIR`。

NixOS の例 (FHS 環境の下で動かす。IL2CPP は 64 ビット版の ncurses が必要):

```
FHS=<unityhub-fhs-env のパス>
UNITY=... UNITY_WRAPPER="$FHS" scripts/ci/run-checks.sh linux
UNITY=... UNITY_WRAPPER="$FHS env LD_LIBRARY_PATH=<64ビット版 ncurses の lib>" PLAYER_WRAPPER="$FHS" scripts/ci/run-checks.sh linux-il2cpp
UNITY=... UNITY_WRAPPER="$FHS" PLAYER_WRAPPER=wine scripts/ci/run-checks.sh windows
```

.NET 8 のランタイムがなく新しい方だけの環境では `DOTNET_ROLL_FORWARD=Major` を付ける。

## 確認したこと

- `run-checks.sh` を手元 (Unity 6000.3.28f1) で3ターゲットとも実行し、全緑 (Linux Mono、Linux IL2CPP、Windows は wine 上)。レポートとスクショ (Windows は wine のパスのため取り出せず) が `out/<target>/` に出る。
- 失敗側: 存在しない Unity を指すと終了コード 1、使い方の誤りは 2。
- GitHub ホストランナー (`ubuntu-latest`) は、2026-12-15 に「アカウントの支払い失敗または利用上限」でジョブが開始されなかった (ワークフローの不具合ではない)。このため `core` も含めてすべてセルフホストにした。

## 未確認のこと

- **Unity の4ジョブは GitHub Actions 上では未実行。** このリポジトリにはまだセルフホストランナーが登録されておらず、ジョブは待機のままになる。DoD の「main への push でパイプライン全緑」は、ランナーを登録して一度動かすまで満たしていない。
- Windows 実機のランナーでの動作 (Git Bash 上のスクリプト、`Unity.exe` のパス、スクショの取り出し)。
