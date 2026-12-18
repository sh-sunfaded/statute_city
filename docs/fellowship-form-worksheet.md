# Fellowshipフォーム記入見本 v4 (2026-12-19)

長文4セクションは `spec/statute-city-fellowship-application-v4.md` か `out/fellowship/APPLICATION.md` を使う。文字数制限がある場合だけ `docs/fellowship-application-short-versions.md` に切り替える。旧v2は使わない。

## 基本情報

| 項目 | 記入内容 |
|---|---|
| Applicant name | [プロデューサーさんの氏名をローマ字で] |
| Country / Region | Japan |
| Contact email | [登録したメールアドレス] |
| Team | Individual developer (solo), based in Japan |
| Project title | Statute City |
| Engine | Unity 6000.3.28f1 (Unity 6.3 LTS) |
| Build under review | Linux x86_64 development build |
| Language | The review route uses an English UI and English newspaper. Statute input and keyword matching use ordinary Japanese sentences without meta-tags. The video includes English subtitles. |

Engineの版は `unity/StatuteCity/ProjectSettings/ProjectVersion.txt` の `6000.3.28f1` と一致することを確認済み。

## 発売・販売計画 (英語で記入)

Commercial release is planned for PC (Windows/Linux) and Android by March 1, 2028. The project is approximately one year from launch when the Fellowship begins in March 2027.

## 他資金・パブリッシャー (英語で記入)

No other funding and no publisher. We have not received any grant or funding from Unity or its affiliates for this project in the last 12 months.

注意: 上記は旧見本からの継続文。提出前にプロデューサーさん本人が事実と一致するか確認する。

## AI生成コンテンツ (英語で記入)

AI-generated content is limited to runtime flavor text and interpretation hints. It is designed not to alter game state and is not shipped as game assets. Bundled assets are self-made or use CC0, SIL OFL 1.1, or the Unity Companion License. Asset sources and licenses are documented in `docs/assets.md`, and the relevant notices are collected in the review package's `Licenses/` directory.

## 長文4セクションの貼り付け先

| フォームの項目 (意味) | 貼る内容 |
|---|---|
| ゲームのビジョン | 申請文v4 「Your vision」 |
| ゲームの実際の様子 | 申請文v4 「Your game in action」+ 動画とLinuxビルド |
| 発売までの道のり | 申請文v4 「Your path to launch」 |
| Fellowshipでの目標 | 申請文v4 「Your goals with the Fellowship」 |

## 動画字幕

`out/fellowship/statute-city-fellowship-trailer.srt` と `docs/fellowship-subtitles-en.srt` を同じv4へ揃える。6 cues、0:00〜1:20、698 bytes、SHA-256 `fee350dd0f77af744de41372b128fcc5a86127900d91ecd586b210702b056859`。プロデューサーさんは映像との対応を確認したと報告している。提出画面が`SRT`を受け付けない場合は、時刻を変えずにmp4へ字幕を焼き込む。

## 残りは本人のみができる作業

- [ ] 手元のLinuxビルドフォルダを見つけ、READMEとライセンスを加えてフォルダごと`zip`にする
- [ ] 別の場所で展開し、Linuxデスクトップセッションで起動と日本語例文2本を確認する
- [ ] 動画とLinux zipをアップロードする
- [ ] 氏名、連絡先、他資金、パブリッシャーの欄を本人情報で埋める
- [ ] 提出画面の入力欄、対応形式、容量制限を確認する
- [ ] 2026-12-19 07:00 JSTまでに提出し、完了メールを確認する
