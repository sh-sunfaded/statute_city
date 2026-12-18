# 申請文の短縮版 v4 (文字数制限対策)

`spec/statute-city-fellowship-application-v4.md` の凝縮版。Linux x86_64開発版と80秒の動画を実際に提出する場合だけ使う。旧v2のmeta-attributes、CI全緑、Android検査済みという主張は使わない。

## Your vision (short)

Statute City is a city-builder where you write laws instead of placing buildings. Free-text statutes are parsed by a deterministic core and shift 16 weighted axes, distorting the map, rules and economy toward 12+4 endings in the default ruleset. Players use ordinary-language statutes without meta-tags. For a fixed seed and core version, the same statute sequence produces the same city within the core, with state hashes for reproducibility checks.

## Your game in action (short)

The review route uses a Linux x86_64 development build and an 80-second video with six English subtitle cues. The interface and newspaper are in English. The player enters ordinary Japanese statutes matched by the built-in keyword dictionary, without meta-tags. The developer has checked the subtitle cues against the recorded images. Earlier Linux batch and state-hash records predate the latest presentation changes.

## Your path to launch (short)

The deterministic core and inspection bridge are implemented (December 2026). Earlier Linux checks are recorded as passing. The review route is a development build, not a release candidate. Hosted CI, final release-player performance and broader cross-platform verification are not claimed as complete. In 2027: Q1 grow the statute dictionary from 500 to 1,500 entries and add 20 events; Q2 expand from 3 to 6 zones and from 12+4 to 20+6 endings; Q3 deliver commissioned assets and begin cloud training of our own small language model; Q4 run a closed beta with 50 testers. Commercial release is planned for PC and Android by March 1, 2028.

## Your goals (short)

The $50,000 grant would fund commissioned assets ($30,000), beta API costs ($8,000), cloud GPU training of our own small language model ($7,000), and testing and marketing ($5,000). Commissioned work assigns copyright to the developer with documented licenses. AI-generated content is limited to runtime flavor text and interpretation hints, is designed not to alter game state, and is not shipped as assets. Asset sources and licenses are documented in `docs/assets.md`, with relevant notices collected in the review package's `Licenses/` directory. Most valuable additional support: PR and marketing at launch, publisher introductions and pitch preparation.
