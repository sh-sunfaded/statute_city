# 動画確認・字幕当てガイド v4 (2026-12-19)

動画は既に `out/fellowship/statute-city-fellowship-trailer.mp4` (16,745,808 bytes) にある。新規撮影を前提にしない。プロデューサーさんは2026-12-19に、映像とv4字幕6件が合っていると報告した。第三者による独立検査ではない。

字幕正本は `out/fellowship/statute-city-fellowship-trailer.srt`。`docs/fellowship-subtitles-en.srt` も同じ698 bytesのv4へ揃える。SHA-256は `fee350dd0f77af744de41372b128fcc5a86127900d91ecd586b210702b056859`。

## 1. 現在の6 cues

| # | 時刻 | 期待する画面 | 英語字幕の要点 |
|---|---|---|---|
| 1 | 0:00–0:10 | 題字と机UIの全体 | 法律を書いて都市を作るゲーム |
| 2 | 0:10–0:25 | タグなしの日本語条文入力とキーワード照合 | 日本語自然文を内蔵辞書で照合 |
| 3 | 0:25–0:40 | RIAプレビューと押印 | 影響を確認してから制定 |
| 4 | 0:40–0:55 | 同じ条文列と都市の再現 | fixed seedとcore versionでの決定論 |
| 5 | 0:55–1:10 | 英語新聞と内蔵テンプレート | 市の記録に従う新聞、APIキー不要 |
| 6 | 1:10–1:20 | 発売目標の表示 | PCとAndroid、March 2028 |

## 2. 再撮影が必要になった場合だけ使う起動条件

```bash
./scripts/sync-unity-plugins.sh
Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildLinux
unity/StatuteCity/Build/Linux/StatuteCity.x86_64 -slmMock -uiLocale en -uiDeveloperMode 0
```

審査導線は既定3ゾーン版。英語UIと英語新聞を使い、条文はタグなしの日本語自然文とする。次の2文は内蔵キーワード辞書に存在することを確認済み。

```text
工場の排出規制を強化する。
公営住宅を増やす。
```

英語で条文を入力しない。`No matching field (no effect)` や効果なし入力を審査用の見せ場にしない。タグ構文も使わない。

## 3. 最終再生チェック

- 最初から最後まで再生し、6 cuesの時刻と語句が実際の操作と合っているか見る
- UIと新聞が英語、条文がタグなしの日本語自然文になっているか見る
- 新聞の内容が市の記録と矛盾しないか見る
- 設定画面、APIキー、個人情報、ログ、通知が映っていないか見る
- エンディング画面が出ていないのにエンディング到達を主張しない
- 提出画面が`SRT`を別ファイルで受け付けるか、mp4への焼き込みが必要か確認する
- 字幕を直した場合は、`out/fellowship/` と `docs/` の2ファイルを同時に更新し、バイト数とSHA-256を照合する

## 4. ビルド`zip`への同梱物

Linuxビルドフォルダの直下に次を置き、フォルダごと圧縮する。

- ビルド一式
- `out/fellowship/README.md` を `README.md` としてコピー
- `out/fellowship/LICENSE`
- `out/fellowship/docs/assets.md`
- `out/fellowship/Licenses/` 一式

別の場所で展開し、`./StatuteCity.x86_64 -slmMock -uiLocale en -uiDeveloperMode 0` が起動することを確認してから提出する。
