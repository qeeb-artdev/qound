# CLAUDE.md

Guidance for Claude (and other contributors) working in this repository.

## What this is

**Qound** (wordmark "QounD") is a free, open-source soundboard for Windows. It plays sound clips into a virtual
microphone so they can be heard in any app that has a mic picker, while the user hears them on their own speakers.
It is an original app: do not copy the name, art, layout or wording of any existing soundboard product.

Use the name **Qound** everywhere: the repository (`qound`), the solution (`Qound.sln`), project names, namespaces
and all UI text. Do not use the old names "Q-sound" or "QSound".

## Sources of truth (read before building a feature)

Read the in-repo copies first. The online docs are the originals and the place to see the visual design.

| In-repo file | Online original | Use it for |
|---|---|---|
| [docs/brief.md](docs/brief.md) | [Brief](https://claude.ai/artifact/6BEaw36FN4sRWcDaKRM5wN) | Product decisions and scope. **The brief wins** over every other doc. |
| [docs/app-flow.md](docs/app-flow.md) | [Design canvas](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) | THE app flow: 28 numbered frames (setup, library, mixer, settings, uninstall) plus the chosen logo (A). The file lists the screens; open the canvas to see them and build screens to match it. |
| [DESIGN.md](DESIGN.md) | [UI spec](https://claude.ai/artifact/2mZDkp1ZJWXmpquwcqaXmC) | Type, colour tokens, spacing, layout, component states, and the frame to view map. |
| [docs/behaviour-spec.md](docs/behaviour-spec.md) | [Behaviour spec](https://claude.ai/artifact/G1Tca4EKVGqmDdvKcTW1WD) | Defaults, what every action does, edge cases and exact error messages. |
| `src/Qound.App/Assets/` | Asset Pack | Logos, `Qound.ico`, tray icon, `Qound-Colors.xaml`, fonts. The full pack is kept by the owner outside the repo; copy any other needed files into `src/Qound.App/Assets/`. |

Do not use the older PRD or the older storyboard; both are superseded by the docs above. If the docs disagree, follow
the brief and ask the owner rather than guessing. When a decision changes, update the online doc and its in-repo copy
together.

## Stack

- C# on the current .NET LTS (.NET 10, pinned in `global.json`), **WPF** (final decision, do not propose WinUI or other UI frameworks).
- MVVM with CommunityToolkit.Mvvm.
- Audio: NAudio over WASAPI (shared mode).
- Noise cancellation: RNNoise (Standard) and DeepFilterNet (High quality), applied to the real mic voice only.
- Installer and updates: Velopack, published to GitHub Releases.
- Tests: xUnit.
- Licence: MIT.

## Repository layout

```
Qound.sln
src/Qound.App/        WPF app: views, view models, tray, hotkeys, Windows glue
src/Qound.Core/       class library: audio engine, library, settings, hotkey registry (no WPF references)
tests/Qound.Tests/    xUnit tests for Qound.Core
```

Keep logic in `Qound.Core` so it can be unit tested; `Qound.App` should stay thin.

## Commands

```
dotnet restore
dotnet build -c Release
dotnet test
dotnet run --project src/Qound.App
```

The app only runs on Windows. Core tests should run anywhere `dotnet test` runs.

## Rules that must not be broken

1. **Zero cost.** Only free tools and services: GitHub repo, Actions and Releases, SignPath Foundation for signing.
   No paid services, SDKs, crash reporting or certificates.
2. **No own audio driver.** Qound uses VB-CABLE. It is **not bundled**: setup downloads it from VB-Audio only after
   the user clicks "Get VB-CABLE (free)".
3. **Device names.** Show the real VB-CABLE names everywhere: "CABLE Output" is the mic users pick in other apps,
   "CABLE Input" is where Qound sends clips. Never rename Windows devices.
4. **App-agnostic.** No app-specific setup steps or code paths for Discord, games or any other app.
5. **No overlay** of any kind while a game or app is full screen. Hotkeys still work.
6. **Clips play once**, no loop. Sounds are **copied** into `%AppData%\Qound\Sounds`; originals are never touched.
7. **Network** is used only for the update check and the VB-CABLE download. No telemetry, no accounts.
8. **Privacy of the mic.** Mic audio is never recorded to disk except the 5-second noise test, which is kept in memory.

## Design

- Palette (Night Amber): Night Black `#14100D`, Amber Orange `#FF7A2F`, Caramel `#C9894B`, Warm Off-White `#F3E9DD`.
  Use the tokens from `Qound-Colors.xaml`, never hard-coded colours.
- Font: **Plus Jakarta Sans** for all app text. Sora is only inside the wordmark artwork.
- Navigation: Library, Mixer, Settings. There is no Routing page; Change devices and Test live on the Mixer page.
- Mixer labels: Personal, Others, Mic Voice, Volume.

## Working conventions

- UI text: short, plain, sentence case. Copy error messages exactly from the behaviour spec.
- Write settings and library files atomically (temp file, then replace).
- Add or update xUnit tests for every change in `Qound.Core`.
- Keep commits small and describe the user-visible change.
