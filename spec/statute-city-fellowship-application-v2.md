# Statute City Fellowship申請 深掘り資料 v2.0

2026-12-18 作成。spec/statute-city-fellowship-plan-v1.0.md を前提に、審査観点への証拠対応・競合ポジショニング・リスク登録・英語申請文の改訂版をまとめる。コード変更は含まない。

## 1. 審査観点 × 証拠 対応表 (規約§3の評価軸)

| 審査観点 | 主張 | リポジトリ内の証拠 |
|---|---|---|
| ゲームの創造性 | 法律を箇条書きで自由記述し都市を歪ませる独自メカニクス | spec/statute-city-design-v0.6.md §2〜§5 (16軸・歪み4種・メタ属性5種・脱法ペナルティ)、学術根拠は §11 の調査ループ記録 |
| 商業的可能性 | Papers Please系の書類UI×Civ系のシムという既存2ジャンルの融合。機UI詳細設計書 v1.2 §1 に先行研究と差別化の根拠 | spec/statute-city-ui-spec-v1.0.md §1 (机の上の書類と広げた地図)、§2の競合分析 |
| チームが完成まで持っていける力 | 決定論コア完成・バッチ検査8本・PC試運転F1〜F10修正・Android実機確認済み | docs/w2-core.md (実装記録)、docs/s2-bridge.md、docs/s5-android.md、コミット履歴 (2026-12-15〜12-18) |
| 助成金の使い道と必要性 | アセット30,000/API 8,000/クラウドML 7,000/テスト・マーケ5,000 の内訳確定 | spec/statute-city-fellowship-plan-v1.0.md §2 |
| プログラム目的への適合 | 個人・パブリッシャーなし・日本・Unity製・playable buildあり | 本資料 §4 の申請文、規約§2の資格リストとの突合 |
| 1年後発売の説得力 | 2027年の月次拡充計画 (四半期ごとの数量目標つき) | spec/statute-city-fellowship-plan-v1.0.md §1 |

## 2. 競合ポジショニング分析

| タイトル | ジャンル | Statute City との違い |
|---|---|---|
| Cities: Skylines II | 都市建設シム | 建物・道路を配置する。Statute City は配置ではなく法制度の記述が入力で、都市は法律の帰結として歪む |
| Papers, Please | 書類手続きゲーム | 与えられた規則を適用する側。Statute City はプレイヤーが規則そのものを作る側で、作った規則が都市を変える |
| Democracy系 | 政策シム | 政策カードを選ぶ。Statute City は自由記述の条文がキーワード辞書と決定論コアで解釈され、予期しない歪み (脱法・キャプチャ・オムニバス) が発生する |
| Against the Storm系 | 街づくりローグライト | 街の成長が主軸。Statute City はrun単位 (20ターン) で法制度の帰結 (16+4エンディング) を問う構造 |

差別化の核心: **入力が自由記述の法律であり、出力が決定論的に検証可能な都市の歪みである** こと。同じ条文列は必ず同じ都市になる (状態ハッシュで機械検証) ため、プレイヤー間で「この法律ならこの都市」を再現・共有できる。

## 3. リスク登録 (開発・申請)

| # | リスク | 影響 | 対策 |
|---|---|---|---|
| R1 | 申請締切 (12/19 07:00 JST) に素材が間に合わない | 不戦敗 | アカウント作成→動画撮影→ドラフト流し込み→提出の順で今日中に完了。動画は既存ビルドの画面キャプチャで可 |
| R2 | 自由記述の解釈がプレイヤーに伝わらない | 評価低下 | タグ記法 ([曖昧:0.3] 等) とRIAプレビューで事前に影響を表示。辞書外の条文は効果なしとして決定論的に扱う既定あり |
| R3 | Gemini APIのコストがプレイヤー負担で敬遠される | 商用面 | キー未設定時は自作テンプレートで完全に遊べるフォールバックを維持 (W2仕様書 §2.5) |
| R4 | AI生成コンテンツの権利を審査で問題視される | 資格疑義 | 申請書に「実行時描写のみで資産に含めない、資産は自作/CC0/OFL」と明記 (plan v1.0 §3) |
| R5 | 1年計画が過大に見える | 評価低下 | 月次数量目標を plan v1.0 §1 に明記済み。決定論コアへの追加はデータ (JSON) が中心で工数が読みやすい |
| R6 | SLM自前モデルの学習が遅れる | スコープ | Gemini API代替が常に動くため、ゲームは自前モデルなしでも完成する (W2仕様書 §2) |
| R7 | android/iOSの実機差で決定論が崩れる | 品質 | 状態ハッシュをWin/Linux/Android実機で一致検査済み (docs/s2-bridge.md)。新規コンテンツ追加時もハッシュ再登録を必須化 |
| R8 | 源泉徴収 (最大30%) で実受取額が減る | 資金計画 | plan v1.0 §2 に別途考慮と明記。税理士相談を規約が推奨 |
| R9 | 発注アセットの権利トラブル | 資産 | 発注契約に著作権帰属・商用利用許諾・ライセンス同梱を必須化 (plan v1.0 §2) |
| R10 | 単独開発者の体調・スケジュール | 全体 | マイルストーンゲートなしの制度を利用し、四半期単位でスコープを調整可能にする |

## 4. 英語申請文 v2 (plan v1.0 の数字を反映した改訂版)

### Your vision
Statute City is a city-builder where you don't place buildings — you write laws. Every article you draft in free text is parsed by a deterministic core and applied to a city simulation: 16 weighted axes (finance, land use, infrastructure, public safety, welfare, environment and more) shift turn by turn, distorting the map, rules and economy through four distortion templates, and steering the city toward one of 12 reference endings plus 4 hidden ones. Meta-attributes of each statute (ambiguity, sunset, hierarchy, nudge, compliance cost, omnibus, regulatory capture) are grounded in published legal and economic research. It is bureaucracy management meets emergent urban simulation, built on a hash-verifiable deterministic core: the same sequence of statutes always produces the same city.

### Your game in action
A short video plus a playable build (Windows / Linux / Android) is submitted. The build embeds a local inspection bridge; eight batch scenarios pass with identical state hashes across Mono, IL2CPP and a real Android device, and the desk UI (papers, map, newspaper) has been play-tested on PC with all ten findings fixed. Rough edges are expected at this stage — the systems are what matter.

### Your path to launch
Current state (December 2026): deterministic core complete, inspection bridge and CI pipeline green, Android tester build ready. 2027 plan with quarterly targets: Q1 expand the statute keyword dictionary from 500 to 1,500 entries, add 20 events and 2 distortion templates; Q2 grow from 3 to 6 zones and from 12+4 to 20+6 endings; Q3 first commissioned asset delivery and cloud training of our own 0.5B quantized language model; Q4 closed beta with 50 testers, key art and trailer. Commercial release on PC (Windows/Linux) and Android by March 1, 2028. Monthly cadence: about 20 statute templates and 5 events per month, all as data additions to the deterministic core.

### Your goals with the Fellowship
The $50,000 grant would be spent as: $30,000 commissioned assets (maps and zone graphics $12,000, character portraits $10,000, key art and store materials $5,000, music and sound $3,000), $8,000 API costs for beta operation, $7,000 cloud GPU for training our own small language model, and $5,000 testing and marketing. All commissioned work will be contracted with copyright assigned to the developer and licenses documented in-repo. AI-generated content is limited to runtime flavor text and never shipped as game assets; everything bundled is self-made or CC0/OFL with documented licenses. Beyond money, the most valuable support would be PR and marketing at announcement and launch, plus publisher introductions and pitch preparation.

## 5. 変更履歴

- 2026-12-18: v2.0 作成。審査観点対応表・競合分析・リスク登録10件・英語申請文v2を追加
