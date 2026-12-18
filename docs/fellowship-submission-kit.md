# Fellowship提出キット v4 (2026-12-19)

締切: 2026-12-18 17:00 ET = 2026-12-19 07:00 JST。申請先: Unity Grant Platform (https://unity.grantplatform.com/)。公式要件: https://unity.com/ja/unity-fellowship と https://unity.com/legal/unity-fellowship-terms-and-conditions。

コード基準は `b970e2e725f8f5ca20cc1a9479e6df422bf42678`。審査導線は既定3ゾーン版の Linux x86_64 開発版、英語UI、英語新聞、タグなし日本語条文、英語字幕。中世版は別ルールセットとして説明するだけで、審査導線には使わない。

## 1. 今回使う資料

| 用途 | 正本 |
|---|---|
| 英語申請文 | `spec/statute-city-fellowship-application-v4.md` |
| フォーム用英語本文 | `out/fellowship/APPLICATION.md` |
| 審査員向けREADME | `docs/fellowship-reviewer-readme-en.md` と `out/fellowship/README.md` |
| 短縮版 | `docs/fellowship-application-short-versions.md` |
| フォーム見本 | `docs/fellowship-form-worksheet.md` |
| 動画 | `out/fellowship/statute-city-fellowship-trailer.mp4` (16,745,808 bytes) |
| 英語字幕v4 | `out/fellowship/statute-city-fellowship-trailer.srt` と `docs/fellowship-subtitles-en.srt` (どちらも698 bytes) |
| 素材一覧 | `out/fellowship/docs/assets.md` |
| ライセンス | `out/fellowship/LICENSE` と `out/fellowship/Licenses/` |
| 動画確認手順 | `docs/fellowship-recording-guide.md` |

`spec/statute-city-fellowship-application-v2.md` と `spec/statute-city-fellowship-plan-v1.0.md` は歴史資料で、提出には使わない。旧版にはタグ例、Windows推奨、旧言語説明、未検証の検査主張が残る。

## 2. Linuxビルドの封入

1. 手元の `unity/StatuteCity/Build/Linux/` を開く。このフォルダは `.gitignore` 対象なので、main上にビルド本体があるとは限らない。
2. ビルドフォルダの直下に `out/fellowship/README.md` を `README.md` としてコピーする。
3. 同じ直下に `out/fellowship/LICENSE`、`out/fellowship/docs/`、`out/fellowship/Licenses/` をコピーする。
4. `StatuteCity.x86_64`、`StatuteCity_Data`、UnityPlayer.soなど、ビルドに必要なファイルを抜かさず、フォルダごと`zip`にする。実行ファイルだけを単独で圧縮しない。
5. 別の場所へ展開し、`./StatuteCity.x86_64 -slmMock -uiLocale en -uiDeveloperMode 0` をLinuxデスクトップセッションで起動する。
6. READMEの日本語例文2本、RIAプレビュー、押印、数ターン進行、英語新聞を確認する。APIキー、個人情報、ログ、通知が含まれないことも確認する。

## 3. 申請フォーム

1. Grant Platformでアカウントを作成し、メール認証を済ませる。
2. `out/fellowship/APPLICATION.md` の4セクションを貼る。文字数制限がある場合は `docs/fellowship-application-short-versions.md` を使う。
3. 氏名、所在地、連絡先、発売販売計画、他資金、パブリッシャーの有無を本人情報で入力する。
4. 動画をアップロードする。字幕ファイルを別途受け付けるか、mp4へ焼き込む必要があるかは提出画面で確認する。
5. 作成したLinux zipをアップロードする。実際の入力欄、対応形式、容量制限は提出画面で確認する。
6. 規約を確認して提出する。提出には規約への同意が伴う。

## 4. 最終チェック

- [x] 動画本体とv4 SRTが `out/fellowship/` にある
- [x] `docs/fellowship-subtitles-en.srt` も同じv4へ更新する
- [x] プロデューサーさんが動画とv4字幕6件の対応を確認したと報告した
- [ ] Linuxビルドフォルダを`zip`にし、別場所で展開・起動した
- [ ] README、LICENSE、`docs/assets.md`、`Licenses/` を`zip`へ入れた
- [ ] APIキー、個人情報、ログ、通知を除外した
- [ ] 英語申請文v4と短縮版のどちらを使うか決めた
- [ ] 提出画面の形式と容量制限を確認した
- [ ] 2026-12-19 07:00 JSTまでに提出し、完了メールを確認した

注意: 1プロジェクト1申請。Statute City一本で出す。提出後の個別フィードバックはなく、結果は2027年2月末までのメール案内。
