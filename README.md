# Statute City

English | [日本語](README.ja.md)

Statute City is a Unity game in development. The player writes laws as bullet points, and the game interprets them in a turn-based city-building and bureaucratic management simulation.

## What is implemented

- A deterministic C# core with no UnityEngine dependency
- A loopback-only inspection bridge with Bearer authentication, a headless host, and batch scenario tests
- A Unity project with Linux, Windows, and Android build scripts
- An advisory SLM layer with template fallbacks; it does not directly change the deterministic game state

This is a development snapshot, not a finished release. See [HANDOVER.md](HANDOVER.md) for the verification scope and remaining work.

## Documents

- [Design v0.10](spec/statute-city-design-v0.10.md)
- [W2 specification v2.1](spec/statute-city-w2-spec-v2.1.md)
- [Inspection bridge](docs/s2-bridge.md)
- [SLM layer](docs/s3-slm.md)
- [CI](docs/s4-ci.md) and [Android builds](docs/s5-android.md)

## Run the core tests

```sh
dotnet test
```

## License

[MPL-2.0](LICENSE)
