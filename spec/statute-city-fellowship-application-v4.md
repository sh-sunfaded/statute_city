# Statute City Fellowship申請文 v4

2026-12-19作成。コード基準は `b970e2e725f8f5ca20cc1a9479e6df422bf42678`。動画は `7d785559bec5e5d90a80c036dfffbe22b98cb6a2`、英語字幕v4は `bc0540a1c30e9d218289a72964709bc62951cffe` でmainに入っている。

使用条件: Linux x86_64開発版と80秒の動画を実際に提出する場合だけ、下の英語本文を使う。ビルドフォルダを圧縮し、別の場所で展開・起動し、zipの中身とライセンスを確認するまで送信しない。プロデューサーさんは動画とv4字幕6件の対応を確認したと報告しているが、第三者による独立検査ではない。

旧 `spec/statute-city-fellowship-application-v2.md` と `spec/statute-city-fellowship-plan-v1.0.md` は歴史資料。タグ構文、Windows/Linux/Androidの併記、未検証のCI・クロスプラットフォーム検査の主張が残るため、提出文面には使わない。

---

# Statute City Fellowship Application v4

## Your vision

Statute City is a turn-based city-builder where you write laws instead of placing buildings. Each free-text statute is parsed by a deterministic core and applied to a city simulation. Players write ordinary-language statutes without meta-tags. Sixteen weighted axes, covering finance, land use, infrastructure, public safety, welfare, the environment and more, shift turn by turn. Four distortion templates warp the map, rules and economy, leading toward 12 reference endings plus 4 hidden endings in the default ruleset. For a fixed seed and core version, the same statute sequence produces the same city within the deterministic core, and state hashes make that reproducibility inspectable.

## Your game in action

The review package contains an 80-second gameplay video with English subtitles and a Linux x86_64 development build. The recorded route uses the default three-zone ruleset. Its interface and newspaper are in English, while the player enters ordinary Japanese statutes matched by the built-in keyword dictionary. No meta-tag syntax is required. The video introduces statute drafting, keyword matching, impact preview, enactment, deterministic reproduction, the English newspaper, and built-in narration without an API key. The developer has checked the six subtitle cues against the recorded images. Earlier Linux records cover eight batch scenarios, screenshots, and state-hash reproducibility in development and release builds. Those records predate the latest presentation changes. Rough edges are expected at this stage; the core loop is to draft a statute, preview its impact, enact it, and watch the city change.

## Your path to launch

Current state (December 2026): the deterministic core and inspection bridge are implemented. Earlier Linux checks are recorded as passing. The review route is a Linux x86_64 development build, not a release candidate. Hosted CI, final release-player performance and broader cross-platform verification are not claimed as complete. An optional medieval ruleset has been integrated separately and is not part of the submitted test path. The 2027 plan has quarterly targets: Q1 expand the statute keyword dictionary from 500 to 1,500 entries, add 20 events and 2 distortion templates; Q2 grow from 3 to 6 zones and from 12+4 to 20+6 endings; Q3 deliver the first commissioned assets and begin cloud training of our own 0.5B quantized language model; Q4 run a closed beta with 50 testers and prepare key art and a trailer. Commercial release is planned for PC (Windows/Linux) and Android by March 1, 2028. Monthly cadence is about 20 statute templates and 5 events, primarily as data additions to the deterministic core.

## Your goals with the Fellowship

The $50,000 grant would be spent as follows: $30,000 for commissioned assets, including maps and zone graphics ($12,000), character portraits ($10,000), key art and store materials ($5,000), and music and sound ($3,000); $8,000 for API costs during beta operation; $7,000 for cloud GPU training of our own small language model; and $5,000 for testing and marketing. Commissioned work will be contracted with copyright assigned to the developer and with licenses documented in the repository. AI-generated content is limited to runtime flavor text and interpretation hints. It is designed not to alter game state and is not shipped as game assets. Bundled assets are self-made or use CC0, SIL OFL 1.1, or the Unity Companion License. Asset sources and licenses are documented in `docs/assets.md`, and the relevant notices are collected in the review package's `Licenses/` directory. Beyond funding, the most valuable support would be PR and marketing at announcement and launch, publisher introductions, and pitch preparation.
