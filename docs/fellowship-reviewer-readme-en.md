# Statute City — Reviewer README

Thank you for reviewing Statute City for the Unity Fellowship.

## What this is

Statute City is a turn-based city simulation where the player does not place buildings — the player writes laws. Each statute is drafted in free text, parsed by a deterministic core, and applied to the city. 16 weighted axes (finance, land use, infrastructure, public safety, welfare, environment and more) shift every turn, distorting the map, rules and economy, and leading to one of 12 reference endings plus 4 hidden endings.

## How to run

- Windows: unzip the archive and run StatuteCity.exe
- Linux: run the Linux build (Mono or IL2CPP)
- Android: install the APK (developer build)
- No API key is required. Without a key, narration falls back to built-in template text and the game is fully playable.

## Suggested 5-minute test path

1. Open the desk UI (papers / map / newspaper).
2. Draft a statute in free text, for example: 工業ゾーンの工場に排水基準を義務づける。[階層:2][曖昧:0.2] (require drainage standards for factories in the industrial zone).
3. Check the RIA preview, then press the seal button to enact it.
4. Try a nudge-type statute: 住宅ゾーンの固定資産税を軽減する。[ナッジ+説明]
5. Advance several turns and watch the map and economy distort.
6. Read the newspaper narration and continue to an ending (20 turns or when any axis reaches its limit).

Optional tags: [階層:1-3] hierarchy, [期限:N] sunset turns, [曖昧:0.0-1.0] ambiguity, [ナッジ] / [ナッジ+説明] nudge type.

## Technical notes

- The game state is a deterministic function of (seed, statute sequence). The same statutes always produce the same city, verified by state hashes.
- Eight batch inspection scenarios pass with identical hashes on Windows, Linux (Mono/IL2CPP) and a real Android device.
- AI-generated content is limited to runtime flavor text and interpretation hints. It never alters game state and is never shipped as an asset.

## Known limitations at this stage

- UI text is primarily Japanese; the submitted video includes English subtitles.
- Content volume is still early (3 zones, 12+4 endings). The 2027 expansion plan is described in the application.
- Visuals are a deliberate paper-and-desk style; some layout polish is ongoing.

## Credits and licenses

All bundled assets are self-made or CC0/OFL. License texts are included in the build under Resources/Licenses. Fonts: Noto Serif JP / Noto Sans JP (SIL OFL 1.1). Texture: ambientCG Wood066 (CC0). Sound effects: self-made, CC0.
