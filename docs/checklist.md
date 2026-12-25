# Qound V1 release checklist

Last updated 25 Dec 2026, 8:42 PM (Malaysia time). Repo checked: PRs 1 to 30 merged.

**70%**: 28 of 40 steps done, 2 in progress

Legend: `[x]` done, `[ ]` not started, `[ ]` with *(in progress)* = in progress

## 1. Plan and design (9 of 9)

- [x] Product idea, zero-cost rule and stack decisions
- [x] [Brief](https://claude.ai/artifact/6BEaw36FN4sRWcDaKRM5wN) (source of truth, not the PRD)
- [x] [App flow canvas](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) with logo A
- [x] [UI spec](https://claude.ai/artifact/2mZDkp1ZJWXmpquwcqaXmC)
- [x] Asset Pack (`Q-Ject\Qound\Asset Pack`)
- [x] [Behaviour spec](https://claude.ai/artifact/G1Tca4EKVGqmDdvKcTW1WD)
- [x] CLAUDE.md merged ([PR 1](https://github.com/qeeb-artdev/qound/pull/1))
- [x] Small fix: brief now says Plus Jakarta Sans, not Manrope
- [x] Small fix: empty library is frame 7 in the spec and repo ([PR 6](https://github.com/qeeb-artdev/qound/pull/6))

## 2. Repo setup (8 of 8)

- [x] Repo created, renamed to [qound](https://github.com/qeeb-artdev/qound) and cloned locally
- [x] README rewritten for Qound ([PR 2](https://github.com/qeeb-artdev/qound/pull/2)), description and topics set
- [x] .NET 10 skeleton: Qound.App (WPF), Qound.Core, Qound.Tests ([PR 3](https://github.com/qeeb-artdev/qound/pull/3))
- [x] GitHub Actions “Build and test” on Windows, green on main
- [x] Design docs in the repo: brief, behaviour spec, DESIGN.md, app flow ([PR 5](https://github.com/qeeb-artdev/qound/pull/5))
- [x] Core build plan and owner decisions in the docs ([PR 9](https://github.com/qeeb-artdev/qound/pull/9))
- [x] Main protected: pull request and passing “Build and test” required
- [x] Credits: CREDITS.md merged and embedded in Settings > About ([PR 30](https://github.com/qeeb-artdev/qound/pull/30))

## 3. Build the core (11 of 12)

- [x] 1\. Play a clip once to speakers and CABLE Input ([PR 7](https://github.com/qeeb-artdev/qound/pull/7), tone heard on your PC)
- [x] 2\. Settings file ([PR 8](https://github.com/qeeb-artdev/qound/pull/8))
- [x] 3\. Library logic: storage and import ([PR 10](https://github.com/qeeb-artdev/qound/pull/10), [PR 12](https://github.com/qeeb-artdev/qound/pull/12))
- [x] 3b. Engine follow-ups ([PR 13](https://github.com/qeeb-artdev/qound/pull/13))
- [x] 4\. Library screen: shell, Library page, right-click menu, rename, volume, remove, reorder, playing state, now-playing bar ([PR 11](https://github.com/qeeb-artdev/qound/pull/11), [PR 14](https://github.com/qeeb-artdev/qound/pull/14), [PR 16](https://github.com/qeeb-artdev/qound/pull/16))
- [x] 5\. Global hotkeys with the “key already used” error ([PR 17](https://github.com/qeeb-artdev/qound/pull/17), [PR 19](https://github.com/qeeb-artdev/qound/pull/19))
- [x] 6\. Devices: Change devices dialog ([PR 20](https://github.com/qeeb-artdev/qound/pull/20), [PR 21](https://github.com/qeeb-artdev/qound/pull/21))
- [x] 7\. Mixer: Personal, Others, Mic Voice, Volume, striped meters, Test ([PR 22](https://github.com/qeeb-artdev/qound/pull/22), [PR 23](https://github.com/qeeb-artdev/qound/pull/23), [PR 24](https://github.com/qeeb-artdev/qound/pull/24))
- [x] 8\. Noise cancellation Standard (RNNoise) ([PR 25](https://github.com/qeeb-artdev/qound/pull/25))
- [x] 9\. Noise cancellation High quality (DeepFilterNet) with CPU fallback ([PR 26](https://github.com/qeeb-artdev/qound/pull/26), [PR 27](https://github.com/qeeb-artdev/qound/pull/27))
- [x] 10\. Tray, close-to-tray dialog, no overlay in full screen ([PR 28](https://github.com/qeeb-artdev/qound/pull/28), [PR 29](https://github.com/qeeb-artdev/qound/pull/29))
- [ ] 11\. Settings pages and start with Windows: General, Audio, Library, About done ([PR 30](https://github.com/qeeb-artdev/qound/pull/30)); next Mic and Hotkeys sections *(in progress)*

## 4. Setup and install (0 of 3)

- [ ] First-run wizard with consented VB-CABLE download
- [ ] Velopack installer and auto-update from GitHub Releases
- [ ] Uninstaller removes app data, with keep-my-sounds and VB-CABLE removal option

## 5. Test (0 of 4)

- [ ] Unit tests pass in CI (running and green now; final check at release) *(in progress)*
- [ ] Clip latency under 50 ms
- [ ] Manual tests: Valorant, Discord, OBS, USB and Bluetooth headsets, unplugging devices
- [ ] Clean install, upgrade and uninstall on a fresh Windows PC

## 6. Release (0 of 4)

- [ ] 1.0 tag and GitHub Release with installer
- [ ] SHA-256 checksum in release notes
- [ ] Apply for free SignPath signing
- [ ] Submit to winget after first signed release
