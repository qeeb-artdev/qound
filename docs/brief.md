# Qound brief

> In-repo copy of the [Qound brief](https://claude.ai/artifact/6BEaw36FN4sRWcDaKRM5wN) (Claude Doc), taken on 2026-12-15. If this file and the online doc ever differ, ask the owner which one is current.
>
> Updated 2026-12-15 with the owner's answers to Q1 to Q40 in [core-build-plan.md](core-build-plan.md#decisions). The online doc has the same changes.

## Product

Qound is a free, open-source Windows soundboard that plays clips on a hotkey to your speakers and into a virtual mic, so Discord and games hear them. It installs with a normal installer, runs locally with no account, cloud or analytics, and must cost nothing to build.

The uninstaller removes app data and every app-only file, with a "keep my sounds" option.

## Decisions

| Area | Decision |
| --- | --- |
| Cost | Zero cost to build: free tools, free hosting, free signing, no paid services |
| Platform | Windows 10 22H2 and 11, x64, local only |
| UI framework | WPF on .NET LTS, C#. Confirmed 2026-12-15 after comparing it with WinUI 3 |
| License | MIT. Decided 2026-12-15 |
| Imported sounds | Copied into a managed folder under %AppData%. Decided 2026-12-15 |
| Uninstall | Removes app data and app-only files, with a "keep my sounds" option, and offers to remove VB-CABLE. Decided 2026-12-15 |
| Virtual mic | VB-CABLE, downloaded from VB-Audio by the setup wizard with the user's consent, never bundled. Keep the cable swappable (detect VoiceMeeter or Virtual Audio Cable if present) |
| Own driver | No. Driver signing needs a paid EV certificate |
| Target apps | Global: works in any app that can pick a microphone, not tied to one app. Discord and Valorant are the reference test apps |
| Noise cancellation | Qound cleans the real mic before mixing in clips, so users can turn Discord's Krisp off and clips are not cut. Settings choice: Off, Standard (RNNoise, default, \~10 ms) or High quality (DeepFilterNet, \~40 ms, more CPU). Includes a strength slider, a 5-second test, a fallback to Standard on slow CPUs, and a wizard step. Both are free (BSD, MIT/Apache). Decided 2026-12-15. If one level's library is missing, Qound switches to the other (or to Off if both are missing) and says so. If DeepFilterNet can't be built for v1, v1 ships without it and High quality is greyed out. Decided 2026-12-15 |
| Storage | Settings JSON, library JSON, managed sounds folder, rotating logs, cache, all under %AppData% |
| Privacy | No account, cloud sync or analytics. The only network calls are the update check and the VB-CABLE download, which happens only after the user clicks "Get VB-CABLE (free)". Decided 2026-12-15 |
| Hosting and release | Public GitHub repo, GitHub Actions CI, GitHub Releases for downloads and updates. winget listing after the first stable, signed release. Installer only in v1; a portable ZIP may come in a later version (needs VB-CABLE already installed) |
| Signing | SignPath Foundation (free), applied for after the first public release; SHA-256 hashes until then |
| App flow | Settled in the [Qound logo and app look](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) canvas (screen list: [app-flow.md](app-flow.md)), which replaces the older storyboard. 28 screens: installer and 3-step setup, library with search, playing and hotkeys, mixer with Change devices and Test, tray, six settings sections, uninstall. Navigation is Library, Mixer, Settings; there is no Routing page. Decided 2026-12-15 |
| Clip playback | A click or hotkey plays the clip once; it stops by itself when it ends. No loop. Clips don't stack: pressing another clip stops the one playing. Decided 2026-12-15 |
| Brand | QeeB Night Amber palette (Night Black #14100D, Amber Orange #FF7A2F, Caramel #C9894B, Warm Off-White #F3E9DD), Sora Bold wordmark "QounD", Plus Jakarta Sans for all app text (picked on the canvas's Font options page, replacing Manrope). Brandmark option A: the QeeB b/q glyph with three short waveform bars in place of the tail dot. Decided 2026-12-15 |
| Virtual mic naming | Qound shows VB-CABLE's real names everywhere: CABLE Output is the mic people pick in other apps, CABLE Input is where Qound sends clips. No renaming, because VB-CABLE's names are fixed in its driver. If the user has VoiceMeeter or Virtual Audio Cable instead, Qound shows that device's real names. Decided 2026-12-15 |
| Full screen | No overlay or toast while a game or app is full screen. Hotkeys keep working. Decided 2026-12-15 |
| Mixer | Labels: Personal (what you hear), Others (what listeners hear), Mic Voice (real voice on or off) and its Volume, and Noise cancellation (as in canvas frame 15). Personal and Others scale clips only; Mic Voice has its own Volume and each clip has its own volume. Change devices opens a compact dialog with Speaker, Mic and Virtual Mic. Test plays a sound once, with striped green-to-red meters and a peak mark under Personal and Others. Decided 2026-12-15 |
| Hotkeys | A free key shows no message. A taken key shows one small line under the key box, "\<key> used by \<clip>. Use another key.", and Save stays off. Decided 2026-12-15 |
| Closing the window | Closing asks with the dialog in canvas frame 18 until "Don't show this again" is ticked. Got it keeps Qound running in the tray with hotkeys on; Quit instead stops Qound completely. Decided 2026-12-15 |
| Tray menu | As in canvas frame 19: Open Qound, Stop all sounds, Pause hotkeys, Noise cancellation, Quit. No tray balloons or notifications. Decided 2026-12-15 |
| Start with Windows | On by default, set when Qound first runs; the one-click installer has no options. Changed in Settings > General. Decided 2026-12-15 |

## Stack

The stack is C# on .NET LTS with WPF, confirmed 2026-12-15. App logic lives in a separate class library so xUnit can test it without the UI.

| Layer | Current pick | Alternatives discussed |
| --- | --- | --- |
| Language and UI | C#, .NET LTS, WPF (MVVM, CommunityToolkit.Mvvm); a free theme library such as WPF-UI for a modern look is optional | WinUI 3 (briefly chosen, then dropped), Avalonia, Tauri, Electron, Qt, PySide |
| Audio | NAudio over WASAPI, two mix buses (monitor and mic) | None |
| Hotkeys and tray | RegisterHotKey, low-level keyboard hook as fallback; tray icon | None |
| Installer and updates | Velopack, served from GitHub Releases | None |
| Tests | xUnit | None |

## Links and repo layout

- Repo: [qeeb-artdev/qound](https://github.com/qeeb-artdev/qound), created and set up by QeeB.
- Solution `Qound.sln`: WPF app in `src/Qound.App`, core logic in `src/Qound.Core`, xUnit tests in `tests/Qound.Tests`. GitHub Actions runs "Build and test" on every pull request.
- In-repo docs: [behaviour spec](behaviour-spec.md), [UI spec](../DESIGN.md), [app flow](app-flow.md).
- [Qound logo and app look](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ): the app flow and design, 28 screens plus the logo options. The older [storyboard](https://claude.ai/artifact/F2UaLRqsZ93myUfWkVaTi1) is superseded.

## Open questions

None right now. All brainstorm questions were answered on 2026-12-15.
