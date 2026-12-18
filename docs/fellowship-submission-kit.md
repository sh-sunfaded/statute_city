# Fellowship提出キット (2026-12-18)

締切: 2026-12-18 17:00 ET = 2026-12-19 (土) 07:00 JST。申請先: Unity Grant Platform (https://unity.grantplatform.com/)。申請文の本文は spec/statute-city-fellowship-application-v2.md §4 (英語申請文 v2) を使う。

## 1. 提出手順

1. Grant Platform でアカウント作成 (メール認証があるので早めに)
2. 申請フォームに英語申請文 v2 の4セクションを貼り付け
3. 氏名・所在地・連絡先・発売販売計画・他資金の有無を入力 (個人名義、他資金なし、パブリッシャーなし)
4. 動画をアップロード (下記§2の構成、英語字幕つき)
5. プレイアブルビルドをアップロード (Windows ビルドを推奨。Linux/Androidは補足)
6. 提出前に規約 (https://unity.com/legal/unity-fellowship-terms-and-conditions) を確認し、提出 (提出＝規約同意)
7. 提出完了メールを確認。結果は2027年2月末までにメール

## 2. 動画撮影リスト (目標60〜90秒、英語字幕つき)

| # | 時間 | 画面 | 英語字幕 (そのまま使える) |
|---|---|---|---|
| 1 | 0–10秒 | 題字と机UIの全体 (紙・地図・新聞) | Statute City — a city-builder where you write laws, not buildings. |
| 2 | 10–25秒 | 条文の自由記述入力 (タグ記法 [曖昧:0.3] などを見せる) | Draft statutes in free text. Each article shifts 16 weighted axes of the city. |
| 3 | 25–40秒 | RIAプレビュー表示→判子ボタンで押印 | Preview the impact before you sign. Ambiguous laws are less predictable. |
| 4 | 40–55秒 | 数ターン進めて地図・経済の歪みを見せる | Your laws deterministically distort the map, rules and economy. |
| 5 | 55–70秒 | 新聞の描写 (SLM/Gemini層) とエンディング画面 | Runtime narration, and 12+4 endings. The same laws always produce the same city. |
| 6 | 70–80秒 | プラットフォームと発売目標の表示 | Coming to PC and Android by March 2028. |

撮影のコツ:

- ウィンドウは全画面か大きめに。文字が読める解像度で (1080p推奨)
- 字幕は動画編集ソフトか YouTube の字幕機能で付ける (アップロード先が字幕を要求するため)
- 操作はゆっくり。1カット5秒以上同じ画面を見せると審査員が追いやすい

## 3. 提出チェックリスト

- [ ] Grant Platformのアカウント作成・メール認証済み
- [ ] 英語申請文 v2 の4セクションを貼り付け済み
- [ ] 個人情報 (氏名・所在地・連絡先) 入力済み
- [ ] 発売販売計画: 2028-03-01までの商用発売 (PC+Android) と記載
- [ ] 他資金・パブリッシャー: なし と記載
- [ ] 動画 (英語字幕つき) アップロード済み
- [ ] プレイアブルビルド アップロード済み
- [ ] AI生成コンテンツについて「実行時描写のみ、資産には含めない」と記載済み (申請文v2に含有)
- [ ] 12/19 07:00 JST までに提出

## 4. 注意

- 1プロジェクト1申請。Statute City一本で出す (2026-12-17採決)
- 機密情報 (APIキー等) を申請書・動画・ビルドに入れない。テスター配布ビルドに開発者キーを埋め込む場合はログ・スクショにキーが出ないことを確認 (W2仕様書 §2.6)
- 提出後の個別フィードバックはなし。結果は2027年2月末まで
