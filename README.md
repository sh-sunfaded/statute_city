# Statute City

English | [日本語](README.ja.md)

The repository for "Statute City", a Unity game built in two-week sprints (2026-12-14 to 12-29).
A city-building simulation × bureaucratic management (turn-based) where the player freely writes laws as bullet points, and the game interprets them and applies them to the city simulation.

## Documents
- `HANDOVER.md` — handover notes (current state, next local work, undecided judgments)
- `spec/statute-city-design-v0.6.md` — design document v0.6 (mirror of the canonical canvas "Statute City 設計書". Stage structure S1–S5 clarified)
- `spec/statute-city-s1-core-spec.md` — S1 strict specification (deterministic core v1.0. Mirror of the canonical canvas "Statute City S1 厳密仕様書")
- `duet/duet-brief.md` — duet brief
- `duet/statute-city-v0.4-duet-result.md` — duet stress test results (for design doc v0.4, reflected in v0.5)

## S1 deterministic core

- `src/StatuteCity.Core/` — pure C# deterministic core (netstandard2.1 + C# 9, no UnityEngine dependency, asmdef included)
- `data/` — `balance.json` (tuning values) / `keywords.json` (keyword dictionary) / `endings.json` (12 reference points + 4 hidden, provisional coordinates)
- `tests/StatuteCity.Core.Tests/` — unit and property tests; `tests/batch/` — inputs and expected values for 6 batch inspections
- `tools/StatuteCity.Runner/` — CLI that runs batch scenarios and outputs state hashes
- `docs/s1-implementation-notes.md` — records of specification interpretation and additions

```sh
dotnet test
```

## S2 inspection bridge

- `src/StatuteCity.Bridge/` — local HTTP server built into the game (127.0.0.1 only, Bearer authentication, bridge.json). No UnityEngine dependency
- `tools/StatuteCity.BridgeHost/` — headless host that starts the bridge without Unity
- `tools/StatuteCity.BatchCheck/` — CLI that runs the 6 batch inspections via the bridge
- `unity/StatuteCity/` — Unity-side connection layer (startup, main thread, screenshots, simple view, build scripts)
- `docs/s2-bridge.md` — API, status codes, how to run

## License

MPL-2.0 (see LICENSE)
