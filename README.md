# Statute City

English | [日本語](README.ja.md)

A turn-based city simulation where you write laws instead of placing buildings. Made with Unity.

Write a statute in plain Japanese, such as 「工場の排出規制を強化する。」 ("Tighten factory emission rules."), and the game interprets it and applies it to the city. As laws pile up, the city and its economy become distorted, and that bias decides your ending.

> **In development.** There is no finished release yet.

- Statutes must be written in Japanese. The interface supports Japanese and English.
- Effects on the city are calculated without AI, so the same laws under the same conditions give the same result.
- The Gemini API can optionally write the descriptions of the city. Without a key, built-in text is used and the game is fully playable.

## Running it from source

You need .NET SDK 8 and Unity 6000.3.28f1.

```sh
git clone https://github.com/sh-sunfaded/statute_city
cd statute_city
dotnet test
./scripts/sync-unity-plugins.sh   # copies the simulation code into the Unity project
```

Then open `unity/StatuteCity` in Unity Hub and press Play. Run `sync-unity-plugins.sh` again whenever you change `src/`.

## Project layout

| Path | Contents |
|---|---|
| `src/StatuteCity.Core/` | Statute interpretation and city simulation, independent of Unity |
| `src/StatuteCity.Slm/` | City descriptions (Gemini or built-in text) |
| `src/StatuteCity.Bridge/` | Local API that lets automated tests drive the game |
| `unity/StatuteCity/` | Unity project |
| `data/` | Balance values, keywords and endings |
| `spec/` | Design documents (Japanese) |

Assets used in the game are listed in [docs/assets.md](docs/assets.md).

## License

[MPL-2.0](LICENSE)
