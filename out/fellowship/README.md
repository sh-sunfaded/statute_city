# Statute City: Reviewer README

Thank you for reviewing Statute City for the Unity Fellowship.

## Package under review

- Linux x86_64 development build
- This README
- `LICENSE` (MPL-2.0)
- Asset list in `docs/assets.md`
- Third-party notices in `Licenses/`
- A separate 80-second video with six English subtitle cues

## What this is

Statute City is a turn-based city simulation where the player writes laws instead of placing buildings. Each statute is drafted in free text, parsed by a deterministic core and applied to the city. Players write ordinary-language statutes without meta-tags. In the default ruleset, 16 weighted axes shift every turn, distorting the map, rules and economy and leading toward 12 reference endings plus 4 hidden endings.

An optional medieval ruleset has been integrated separately. It is under active development and is not required for the review path below.

## How to run on Linux

1. Extract the submitted archive.
2. Open the extracted Linux build directory.
3. Run `./StatuteCity.x86_64 -slmMock -uiLocale en -uiDeveloperMode 0` in a Linux desktop session.

No API key is required. Without a key, narration falls back to built-in template text and the game remains fully playable.

## Language in this build

The interface and newspaper are in English when launched with `-uiLocale en`. Statute input and keyword matching use the built-in Japanese dictionary. Write statutes as ordinary Japanese sentences without meta-tags. Copy and paste the Japanese examples below. Entering an English statute returns `No matching field (no effect)`, so do not use English statute input in the demo. The recorded demo uses an English UI and newspaper, Japanese statute input, and English subtitles.

Each line is one article. Each line is limited to 50 Unicode code points, including the automatically inserted `・` prefix.

## Suggested 5-minute test path

1. Launch with `./StatuteCity.x86_64 -slmMock -uiLocale en -uiDeveloperMode 0` and open the desk UI with the papers, map and newspaper.
2. Copy and paste this ordinary-language statute: `工場の排出規制を強化する。`
3. Check the RIA preview, then press the seal button to enact it.
4. Try a second statute: `公営住宅を増やす。`
5. Advance several turns and watch the map and economy change.
6. Read the English newspaper and compare it with the enacted statutes and city record. The default run lasts 20 turns or ends when an axis reaches its limit. The review video does not need to reach an ending.

## Technical notes

- For a fixed seed and core version, the game state is a deterministic function of the statute sequence within the core.
- Earlier Linux development and release checks cover eight batch scenarios, screenshots and state-hash reproducibility. These records predate commit b970e2e and are not represented as hosted CI results or cross-platform verification.
- This is a development build, not a release candidate. Final release-player performance and broader cross-platform verification are not claimed as complete.
- AI-generated content is limited to runtime flavor text and interpretation hints. It is designed not to alter game state and is not shipped as an asset.
- The developer reports that the six v4 subtitle cues match the recorded video images.

## Known limitations at this stage

- Statute input and keyword matching use Japanese. English statute input is not supported in this demo.
- Content volume is still early in the default ruleset: 3 zones and 12+4 endings.
- The optional medieval ruleset is separate from the submitted test path.
- Visuals use a deliberate paper-and-desk style, and some layout polish is ongoing.

## Credits and licenses

Asset sources and licenses are listed in `docs/assets.md` and `Licenses/README.txt`. Fonts: Noto Serif JP and Noto Sans JP (SIL OFL 1.1), plus LiberationSans from TMP Essential Resources (SIL OFL 1.1). Texture: ambientCG Wood066 (CC0). Building glyphs and sound effects: self-made, CC0. TextMesh Pro and TMP Essential Resources are used with uGUI 2.0.0 under the Unity Companion License. The relevant notices are collected in `Licenses/`.

The project code is under MPL-2.0; see `LICENSE`. Source code for the submitted code baseline is available at https://github.com/sh-sunfaded/statute_city/tree/b970e2e725f8f5ca20cc1a9479e6df422bf42678 .
