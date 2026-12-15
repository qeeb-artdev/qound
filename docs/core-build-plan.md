# Qound core build plan: Step 3, pieces 3 to 11

Status: draft for review. Written 2026-12-15 against `main` at `e9bec89` (clip playback #7 and settings #8 merged).
Nothing in this plan is built yet. Sources: [CLAUDE.md](../CLAUDE.md), [brief](brief.md) (wins over every other doc),
[behaviour spec](behaviour-spec.md), [UI spec](../DESIGN.md), [app flow](app-flow.md), and the code in
`src/Qound.Core/Audio`, `src/Qound.Core/Settings` and `tests/Qound.Tests`.

---

## Summary (one page)

### Pieces and pull requests

Two additions to the given list: **3b** (small engine follow-ups the Library screen needs) and **native CI spikes**
started early, because native builds are the biggest unknown. Branch names follow `feature/<short-name>`.

| # | Piece | PRs (in order) | Can run in parallel with |
|---|---|---|---|
| 3 | Library logic | `feature/library-store`, `feature/library-import` | 6a, 8a, 9a |
| 3b | Engine follow-ups (proposed) | `feature/engine-followups` | 3 |
| 4 | Library screen | `feature/app-shell`, `feature/library-view`, `feature/library-actions` | 5a, 6a |
| 5 | Hotkeys | `feature/hotkeys-core`, `feature/hotkeys-app` | 5a with 4; 5b with 6b |
| 6 | Devices | `feature/devices-core`, `feature/devices-dialog` | 6a with 3 and 4 |
| 7 | Mixer and Mic Voice | `feature/mixer-page`, `feature/mic-voice`, `feature/latency-harness` | 10 |
| 8 | Noise cancellation Standard | `feature/native-rnnoise-ci` (8a, start now), `feature/nc-standard` | 8a with everything |
| 9 | Noise cancellation High quality | `feature/native-deepfilter-ci` (9a, start now), `feature/nc-high-quality`, `feature/noise-test` | 9a with everything |
| 10 | Tray and window | `feature/tray`, `feature/app-lifecycle` | 7, 8, 9 |
| 11 | Settings pages | `feature/settings-pages`, `feature/settings-mic-hotkeys` | 11a after 4 and 6 |

Total: 22 small PRs. Each one builds, passes `dotnet test` and keeps the app runnable.

### Biggest risks

1. **DeepFilterNet (piece 9)**: building the Rust library for free in CI, DLL size, CPU load and real delay. Handle
   it with a time-boxed spike now (9a). If it fails, v1 ships without it and High quality is greyed out (Q30, decided).
2. **Mic Voice clock drift and delay (piece 7)**: the mic and CABLE Input run on different clocks. Use an adaptive
   resampler with a small buffer, and a measurement harness with agreed delay targets.
3. **Hotkeys in games (piece 5)**: RegisterHotKey usually works in full-screen games, but anti-cheat (Valorant) and
   elevated games need checking by hand early. The low-level hook stays a planned fallback, not a default.
4. **Device changes (piece 6)**: unplugging, Bluetooth profile switches, sleep and format changes invalidate WASAPI
   streams. Handle this with one reopen path, tested with fakes and a hand checklist.
5. **Audio-thread glitches**: allocations, locks or logging on the audio thread cause clicks. Keep strict rules
   (see Threading) and do soak tests.
6. **Engine sample rate**: today clips are converted to each device's rate. Device switching and noise cancellation
   both need one fixed internal rate (48 kHz). This is a small refactor in 3b, before more code depends on it.

### Questions

All 40 questions were answered by the owner on 2026-12-15. See [Decisions](#decisions) for what changed from my
recommendations, and the Decision column in [Spec gaps and questions](#spec-gaps-and-questions) for each answer. A
few small open points that came out of the answers are listed at the end of [Decisions](#decisions); none of them
blocks piece 3.

---

## Decisions

Answered by the owner on 2026-12-15. Every question was accepted as recommended except the ones in the table below.
Q8 and Q26 changed after I checked the design canvas: frame 19 and frame 18 differ from the behaviour spec, and the
owner chose to follow the canvas.

| # | Decision |
|---|---|
| Q4 | Personal and Others scale clips only. Mic Voice has its own Volume. Each clip also has its own volume (0 to 150%). |
| Q8 | Follow canvas frame 19. Tray menu: Open Qound, Stop all sounds, Pause hotkeys, Noise cancellation: \<level>, Quit. Mic Voice is not in the tray. |
| Q9 | Canvas frame 15 has a Noise cancellation row, so the Mixer page has a noise cancellation choice, plus the note "Clip volume can be adjusted through right-click menu." |
| Q15 | A damaged `library.json` is kept as `library.bad.json` and the list is rebuilt from the files in `Sounds`, with "Your library was rebuilt because its file was damaged." |
| Q26 | Follow canvas frame 18: title "Qound is still running", a "Don't show this again" checkbox, Quit instead and Got it. The dialog shows on every close until the box is ticked. Ticked with Quit instead also turns Close to tray off, so later closes quit without asking. |
| Q28 | The dimmed tray icon is already in the Asset Pack. Use it while clip hotkeys are off, with the tooltip "Qound · Hotkeys off". |
| Q29 | A level whose library is missing or won't load is "down". Standard down uses High quality, High quality down uses Standard, both down use NC Off. Message: "\<level that failed> is down, changed to \<level now used>." If Standard is down and High quality is then too slow, the CPU fallback can't go to Standard, so it ends at NC Off. |
| Q30 | If DeepFilterNet can't be built, v1 ships without it and the High quality option is greyed out. |
| Q37 | "No speaker found. Plug one in or check Windows sound settings." |
| Q38 | "Mic cannot be accessed. Turn on microphone access in Windows settings." |
| Q39 | "Changes not saved. Check your storage remaining." |
| Q40 | The delay limits (Off 60, Standard 75, High quality 120 ms inside Qound) are fine for v1. Revisit them with tighter limits after the first release. |

**Docs updated** (the in-repo copies and their online originals, kept the same as CLAUDE.md asks):
- `docs/behaviour-spec.md`: Defaults table, Library, Playback and hotkeys, Mixer and noise cancellation, Window and
  tray, Data, and the Errors and edge cases table with every new message.
- `docs/brief.md`: Privacy (Q1), Virtual mic naming (Q2), Noise cancellation (Q29, Q30), Mixer (Q4, Q9), Closing the
  window (Q26), and new rows for Tray menu (Q8) and Start with Windows (Q34).
- `DESIGN.md`: static font cuts (Q36), Mic meter (Q10), and the dimmed tray icon (Q28).

**Open points from the answers** (small; my recommendation in brackets):
1. When Standard is down and High quality is too slow, the message uses the Q29 pattern: "High quality is down,
   changed to NC Off." (Keep it.)
2. Is a switch caused by a missing library saved to settings? (No. Keep the user's choice and check again at each
   start, so a repaired install goes back to it.)
3. The tray item "Pause hotkeys": does it read "Resume hotkeys" while hotkeys are off? (Yes, with no tick.)
4. The tray item "Noise cancellation: \<level>": does it open a submenu with Off, Standard and High quality? (Yes,
   greying out a level that is down.)
5. If v1 ships without High quality (Q30), Standard down goes straight to NC Off: "Standard is down, changed to NC
   Off." (Follows from Q29 and Q30.)

---

## Contents

1. [Decisions](#decisions) and [Baseline: what exists today](#baseline-what-exists-today)
2. Pieces: [3](#piece-3-library-logic), [3b](#piece-3b-engine-follow-ups-proposed), [4](#piece-4-library-screen),
   [5](#piece-5-hotkeys), [6](#piece-6-devices), [7](#piece-7-mixer-page-and-mic-voice),
   [8](#piece-8-noise-cancellation-standard-rnnoise), [9](#piece-9-noise-cancellation-high-quality-deepfilternet),
   [10](#piece-10-tray-and-window), [11](#piece-11-settings-pages)
3. Cross-cutting: [Threading](#threading), [Latency budget](#latency-budget-for-the-real-voice-path),
   [Clock drift](#mic-voice-clock-drift), [Native libraries](#native-libraries-rnnoise-and-deepfilternet),
   [Hotkeys in WPF](#hotkeys-in-wpf), [Tray](#tray), [Order](#dependency-and-order-check),
   [Spec gaps](#spec-gaps-and-questions), [Rules check](#rules-check)

Conventions used below:
- Test names follow the existing style (`Clip_plays_once_then_stays_silent_with_no_loop`).
- "By hand" means on a real Windows 10 22H2 or 11 PC with VB-CABLE installed.
- Every Core change keeps Core free of WPF and runnable by `dotnet test` without devices, windows or a keyboard.
- Time-based logic takes .NET's built-in `TimeProvider`. Tests use `FakeTimeProvider` from
  `Microsoft.Extensions.TimeProvider.Testing` (MIT, test-only, add to CREDITS "Test tools").

---

## Baseline: what exists today

| Area | What is built | What later pieces must change |
|---|---|---|
| `Audio/ClipPlayer` | Opens Speaker and CABLE Input once (`Start`), one `OutputBus` (mixer) each. `Play(ClipRequest)` returns `PlayOutcome` with a `ClipPlayback` handle (`Stop`, `Volume`, `Finished` raised on the audio thread). `StopAll`, `PersonalVolume`, `OthersVolume` (floats 0 to 1). Missing and damaged files return the spec messages. | No clip id, so no "press again" rule (3b). No position or duration for the progress bar (3b). The virtual mic is fixed at `Start`, and devices cannot be swapped (6). The Others volume scales the whole bus (7, Q4). |
| `Audio/OutputBus` | `MixingSampleProvider` (`ReadFully`) behind a `VolumeSampleProvider`. Ends clips through `MixerInputEnded`. | Gets a renderer swap (6), a peak meter tap (7), and a voice input that skips the Others volume (7). |
| `Audio/NAudioClipLoader` | WAV and MP3 via `AudioFileReader`, OGG via NAudio.Vorbis, FLAC via Media Foundation (Windows only). Converts to float stereo at the device rate. | Converts to a fixed 48 kHz instead (3b). Also used by the import probe (3). |
| `Audio/WasapiOutputFactory` | Default render device (`Role.Multimedia`). Virtual mic = first active render device whose name starts with "CABLE Input". | Replaced by the device catalog and exact matching (6). |
| `Audio/WasapiRenderer` | `WasapiPlayer`, shared mode, event sync, 50 ms latency. | Latency gets tuned and measured (7). Must reopen on invalidation (6). |
| `Settings/QoundSettings`, `SettingsStore` | Every default from the spec, plus `SetupCompleted` and `SetupStep`. Atomic save (`settings.json.tmp`, then `File.Replace`). Damaged file goes to `settings.bad.json` with the spec message. `Update` saves, then raises `Changed`. | The atomic write moves into a shared helper (3). Window bounds may be added (4, Q24). Slider saves get debounced (7, Q25). |
| Tests | 58 passing, 1 opt-in device test (`QOUND_AUDIO_TEST=1`). Fakes: `FakeRenderer`, `FakeOutputs`, `FakeClipStream`, `FakeLoader`. | Reused and extended. |
| `Qound.App` | Empty `MainWindow`, assets (icons, logos, colours, Plus Jakarta Sans static cuts). No MVVM package yet. | Everything UI. |

---

## Piece 3: Library logic

**Goal.** Qound.Core keeps the user's clips: it copies imported sound files into `%AppData%\Qound\Sounds` and records
them in `library.json`. It supports add, rename, clip volume, remove, reorder, search and missing-file checks, and
never touches the original files.

**Out of scope.** Any UI. Registering hotkeys: the clip's hotkey is stored as text only, and piece 5 checks
conflicts. Playing (uses `ClipPlayer`). Uninstall's "keep my sounds".

### Files and classes

New folder `src/Qound.Core/Library/` and a shared `src/Qound.Core/Storage/`.

| File | What it holds |
|---|---|
| `Storage/AppPaths.cs` | `DataFolder` (`%AppData%\Qound`), `SoundsFolder`, `SettingsFile`, `LibraryFile`, `LogsFolder`, `CacheFolder`. `SettingsStore.DefaultFolder` delegates to it. |
| `Storage/AtomicFile.cs` | `WriteAllText(path, text)`: write `<name>.tmp` in the same folder, flush to disk, then `File.Replace` or `File.Move`. On failure delete the temp file and rethrow. `SettingsStore.Write` moves onto this; its tests stay unchanged and must still pass. |
| `Library/Clip.cs` | `record Clip(Guid Id, string Name, string FileName, int VolumePercent = 100, string? Hotkey, TimeSpan Duration, byte[] Waveform, DateTimeOffset AddedAt)`. Plus in-memory flags that are not saved: `IsMissing`, `CannotPlay`. `IsLong => Duration > 10 min`. |
| `Library/LibraryFile.cs` | The JSON model: `{ "version": 1, "clips": [ ... ] }`. List order is tile order. Same System.Text.Json options as settings (camelCase, enums as text, relaxed escaping). |
| `Library/LibraryStore.cs` | `Load()` and `Save()` for `library.json`, using `AtomicFile`. A missing file gives an empty library. A missing field gets its default. A damaged file is kept as `library.bad.json` and the list is rebuilt from the files in `Sounds` (names from file names, no hotkeys, volume 100%), with "Your library was rebuilt because its file was damaged." (Q15). |
| `Library/ClipLibrary.cs` | The in-memory library and every operation, serialized by one lock. Methods: `Load()`, `ImportAsync(paths, IProgress<ImportProgress>, CancellationToken) -> ImportResult`, `Rename(id, name) -> bool`, `SetVolume(id, percent)`, `SetHotkey(id, text?)`, `Remove(id)`, `Move(id, newIndex)`, `Search(text) -> IReadOnlyList<Clip>`, `RefreshMissing()`, `MarkCannotPlay(id)`, `FullPathOf(id)`. Event `Changed` (what changed and which clip). Every change saves first; if the save fails, memory is not changed (same rule as `SettingsStore.Update`). |
| `Library/ImportResult.cs` | `Added` (clips), `Skipped` (path + reason: not supported, unreadable), `StoppedAt` (file that hit a full disk, or null), and the messages to show. |
| `Library/IClipProbe.cs` + `NAudioClipProbe.cs` | `Probe(path) -> ProbeResult(Duration, Waveform)`. Throws if the file can't be decoded. The real one opens the file with `NAudioClipLoader` readers and reads it once to build 48 peak values (the tile waveform, DESIGN "Clip tile"). |
| `Library/IClipFiles.cs` + `ClipFiles.cs` | `Copy(source, dest, ct)`, `Delete(path)`, `Exists(path)`. The real one copies to `<name>.part`, then renames, so a crash never leaves a half-copied clip. It turns "disk full" (HRESULT 0x80070070 and 0x80070027) into `DiskFullException`. Tests inject a fake that throws it. |
| `Library/SoundTypes.cs` | `.mp3 .wav .ogg .flac`, case-insensitive. |
| `Library/LibraryMessages.cs` | Exact wording (below). |

Interfaces that keep tests free of hardware: `IClipProbe` (no decoding) and `IClipFiles` (disk full on demand).
`TimeProvider` sets `AddedAt`. Everything else runs on real temp folders, like the settings tests.

### Packages and native files

None. System.Text.Json is built in; NAudio is already referenced. No network.

### Behaviour from the spec (frames 7 to 10, 14)

- **Add (frame 8).** Add sound, drag and drop, or drop a folder. MP3, WAV, OGG and FLAC are accepted. Each file is
  **copied** into `Sounds`. The original is never moved or changed (CLAUDE rule 6).
- **Clip name** is the file name without its extension.
- **Skipped files** are not added. After the import, one message lists them: "2 files skipped (not a supported
  sound)", with a Show list link (link handled in piece 4). Singular form: Q19.
- **Duplicates.** Same content is added again as "Name (2)". Rule for the same name with different content: Q16.
- **Long clips** are allowed. Over 10 minutes gives `IsLong` for a small note (wording Q20).
- **Search.** Case-insensitive, matches as the user types. No results gives "No clips match \<text>".
- **Rename** is inline. An empty name is refused and the old name stays (`Rename` returns false).
- **Clip volume** is 0 to 150%.
- **Remove.** Confirm text "Remove \<clip>? This deletes Qound's copy, not your original file." Removing deletes
  the copy and frees its hotkey.
- **Reorder** is saved at once.
- **Missing file.** The tile shows a badge. Playing gives "File missing. Remove it or add it again." (already
  `ClipMessages.FileMissing`).
- **Disk full on import.** Stop the import, keep what was copied, and show "Not enough space to copy \<file>."
- **Empty library (frame 7)**: `Clips.Count == 0` (the UI is piece 4).

`LibraryMessages`: `Skipped(int count)`, `NoMatches(string text)`, `ConfirmRemove(string clip)`,
`NotEnoughSpace(string file)`, `Added(int count)` ("6 sounds added", "1 sound added"; DESIGN "Status note"),
`Rebuilt` ("Your library was rebuilt because its file was damaged.", Q15). `Storage/StorageMessages.NotSaved` holds
"Changes not saved. Check your storage remaining." (Q39), shared by the settings and library stores.

### Edge cases

- **Names on disk.** The copy is named `<Name>.<ext>`, or `<Name> (2).<ext>` on a clash, with names cut at 100
  characters and invalid characters replaced. The id, not the file name, identifies a clip.
- **Repeats.** The same file dropped twice in one batch, or a file dropped from inside `Sounds` itself, follows the
  duplicate rule.
- **Source file locked** by another app: skipped as "unreadable" and counted in the skipped list.
- **Zero-byte or corrupt files**: the probe fails, so the file is skipped.
- **Upper-case extensions** (`.MP3`) are accepted.
- **Cloud placeholder files** (OneDrive Files On-Demand): copying makes Windows download them. That is Windows'
  network use, not Qound's. Imports may be slow.
- **Leftover `.part` files** from a crash are deleted at `Load`. No other cleanup: files in `Sounds` that aren't in
  the library are left alone, because the user can open that folder.
- **Removing a playing clip**: `ClipLibrary` raises `Removing` first, so the playback layer stops that clip's
  handles and releases the file lock before deletion. If the delete still fails, the entry is removed and the file
  is retried at the next start.
- **Imports during imports**: a second drop is queued behind the first.
- **library.json can't be written** (disk full, locked): the change is rolled back and the error surfaces as a
  message (piece 4).
- **Large libraries**: 1,000 clips at about 200 bytes each makes `library.json` about 200 KB. Fine to rewrite on
  each change.

### Tests (xUnit, temp folders, fakes)

`AtomicFileTests`
- `Write_replaces_the_file_and_leaves_no_temp_file`
- `Failed_write_keeps_the_old_file`
- `Settings_store_tests_still_pass` (existing suite, no changes)

`LibraryStoreTests`
- `Missing_file_gives_an_empty_library`
- `Round_trip_keeps_every_field_and_the_order`
- `Missing_fields_use_defaults`
- `Damaged_file_is_kept_as_bad_json_and_the_list_is_rebuilt_from_sounds_with_the_message` (Q15)

`ClipLibraryImportTests`
- `Copies_supported_files_and_never_touches_the_original`: the original's bytes and timestamp are unchanged.
- `Clip_name_is_the_file_name_without_extension`
- `Unsupported_files_are_skipped_with_the_spec_message`
- `Unreadable_files_are_skipped`: probe throws.
- `Duplicate_is_added_as_name_2_then_name_3`
- `Folder_import_finds_sound_files` (and subfolders, per Q18)
- `Disk_full_stops_the_import_keeps_earlier_copies_and_gives_the_spec_message`
- `Leftover_part_files_are_removed_on_load`
- `Upper_case_extensions_are_accepted`
- `Import_reports_progress`
- `Import_can_be_cancelled_and_keeps_what_was_copied`

`ClipLibraryEditTests`
- `Rename_changes_the_name_and_saves`
- `Rename_to_empty_or_spaces_is_refused_and_keeps_the_old_name`
- `Volume_is_kept_between_0_and_150`
- `Remove_deletes_qounds_copy_and_the_entry`
- `Remove_raises_removing_before_deleting`
- `Remove_frees_the_hotkey`
- `Move_reorders_and_saves`
- `A_failed_save_leaves_memory_unchanged`

`ClipLibrarySearchTests`
- `Search_is_case_insensitive_and_matches_parts_of_names`
- `Empty_search_returns_every_clip_in_order`
- `No_matches_gives_the_spec_message`

`ClipLibraryMissingTests`
- `Missing_copy_is_flagged_on_load`
- `RefreshMissing_picks_up_a_file_deleted_later`

`LibraryMessagesTests`: every message matches the spec text exactly.

`NAudioClipProbeTests`: real WAV written by the test (like `NAudioClipLoaderTests`).
- `Probe_returns_duration_and_48_waveform_values`
- `Probe_of_garbage_throws`

**By hand:** nothing in this piece alone. It is checked through piece 4 (drag real files, open `Sounds`).

**Size.** Two PRs:
1. `feature/library-store`: `AppPaths`, `AtomicFile` (with the settings refactor), `Clip`, `LibraryFile`,
   `LibraryStore`.
2. `feature/library-import`: `ClipLibrary`, import, probe, files, messages.

**Depends on.** `SettingsStore` (atomic pattern), `NAudioClipLoader` (probe), `ClipMessages`, `AppInfo`.

**Risks.**
- Probing whole files is slow for long clips. Do it on a background thread with progress, and only once at import
  (duration and waveform are saved).
- MP3 durations from VBR files can be estimates. That's fine for display.
- The settings refactor could break settings. Keep the existing settings tests unchanged as the guard.

---

## Piece 3b: Engine follow-ups (proposed)

**Goal.** Give `ClipPlayer` what the Library screen and later pieces need: clip identity with the "press a playing
clip again" rule, playback position for the progress bar, peak levels for meters, and one fixed 48 kHz internal
rate. Small, Core only, before piece 4.

**Out of scope.** Device switching (6), Mic Voice (7).

**Changes**
- `ClipRequest` gets `Guid ClipId`.
- `ClipPlayer.Play` applies `PlayingClipRule` (from settings): Restart stops that clip's handles and plays again;
  Stop stops them and starts nothing; Overlap plays another copy.
- `ClipPlayback` gets `ClipId`, `Duration` and `Position` (frames counted on the speaker source, read atomically by
  the UI timer).
- `OutputBus` gets `PeakLevel` (largest absolute sample since the last read, stored in an `int` with `Interlocked`,
  no locks).
- **Fixed rate.** The engine runs at 48 kHz, and `NAudioClipLoader` always converts to 48 kHz. `OutputBus` puts one
  resampler between its mixer and the device when the device rate isn't 48 kHz.
  - Why: device swaps (6) then never mix two rates, and RNNoise and DeepFilterNet both need 48 kHz (8, 9).
  - Cost: one extra resampler per bus on 44.1 kHz devices, which is small.

**Tests**
- `Pressing_a_playing_clip_restarts_it_by_default`
- `Stop_rule_stops_the_clip_and_starts_nothing`
- `Overlap_rule_plays_a_second_copy`
- `Different_clips_are_not_affected_by_the_rule`
- `Position_advances_with_reads_and_duration_is_known`
- `Peak_level_reports_and_resets`
- `Bus_resamples_to_a_44100_device`: `FakeRenderer` at 44.1 kHz gets the right number of samples.
- Update the existing `Each_output_gets_the_clip_at_its_own_sample_rate` to assert 48 kHz.

**Size.** One PR, `feature/engine-followups`. **Depends on.** Merged clip playback, settings.

**Risk.** Changing the loader's target rate breaks the existing rate test. That's intended: update it in the same PR.

---

## Piece 4: Library screen

**Goal.** Build the main window that users live in: custom title bar, sidebar with Library, Mixer and Settings, a
top message bar, and the Library page with the empty state, add and drag and drop, tiles, search, playing state,
right-click menu and the now playing bar. It matches frames 7 to 11 and 14, using the colour tokens and Plus
Jakarta Sans.

**Out of scope.**
- The Set hotkey dialog: the menu item opens it in piece 5. Until then the item is hidden.
- The Mixer and Settings pages (empty placeholders until 7 and 11).
- Tray (10), the setup wizard and the Set up and Fix buttons (Q35).

### Files and classes

`Qound.App` (thin, WPF):

| File | What it holds |
|---|---|
| `Qound.App.csproj` | Add CommunityToolkit.Mvvm. Embed the fonts and set the default `FontFamily` to Plus Jakarta Sans. |
| `App.xaml(.cs)` | Merges `Qound-Colors.xaml` and `Themes/Controls.xaml`. Composition root `AppHost`: creates `SettingsStore`, `ClipLibrary`, `ClipPlayer` and the UI dispatcher bridge; loads settings and library and starts audio. Plain manual wiring, no DI container. |
| `Themes/Controls.xaml` | Styles from DESIGN "Components and states": primary and secondary buttons, input, toggle, slider, context menu, key chip, scrollbar, focus ring (2 px Amber), 45% disabled, 150 ms motion (off when Windows animations are off). Tokens only, no raw hex. |
| `Shell/MainWindow.xaml` + `ShellViewModel` | `WindowChrome`, 1120 x 700, minimum 900 x 600. 40 px title bar with brandmark and wordmark. 200 px sidebar with nav and status card. Content host. Message bar at the top of the page. Size and position remembered (Q24). |
| `Shell/MessageBarViewModel` | Shows Core messages (exact strings) at the top of the page. Never a popup over other apps. Timing per Q22. |
| `Library/LibraryView.xaml` + `LibraryViewModel` | Header: title, count, search, Hotkeys toggle (wired in 5), Add sound. Grid of tiles (4 columns at default width, minimum 200 wide, 10 gap). Empty state (frame 7) with drop area. Status note "6 sounds added" with skipped count and a Show list link. |
| `Library/ClipTile.xaml` + `ClipTileViewModel` | Name, waveform (48 bars, `Waveform.Idle`), duration, key chip or "no key", badges for missing and can't-play. Playing state (frame 11): Amber border, `Surface.ActiveTile`, waveform fills Amber left to right, "0:01 / 0:02". Returns to normal at the end (frame 14). |
| `Library/ClipContextMenu.xaml` | Frame 10: clip name at the top. Play, Set hotkey, Rename, Clip volume (0 to 150% slider), Show in folder, Remove (in `State.Danger`). |
| `Library/NowPlayingBar.xaml` | 34 px Amber play circle, clip name, "to you + your mic" (Q23), progress up to 260 wide, time, Stop all with key chip. Hidden when nothing plays. |
| `Dialogs/ConfirmDialog.xaml` | Used for Remove. Centred over `Overlay.Dim`, 330 wide. |
| `Services/UiDispatcher.cs` | Posts Core events (raised on audio and background threads) onto the UI thread. |
| `Services/PlaybackTicker.cs` | One `DispatcherTimer` at about 30 per second that reads `Position` of the playing handles. No per-buffer events cross threads. |

`Qound.Core` (testable):

| File | What it holds |
|---|---|
| `Presentation/TimeText.cs` | `Clip(TimeSpan)` "0:02", "12:05", "1:02:03"; `Progress(pos, dur)` "0:01 / 0:02". |
| `Presentation/MessageQueue.cs` | Current message, kind (info or error), replace and dismiss rules (Q22), with `TimeProvider`. |
| `Presentation/LibraryPresenter.cs` | Plain C# state for the page: filtered list, empty and no-match states, which clips play (from `ClipPlayer`), the status note after an import. The WPF view model wraps it, so the logic is tested in Core without windows. |
| `Settings/QoundSettings.cs` | `WindowBounds` (left, top, width, height, maximized), decided in Q24. |

**Why presenters live in Core.** CLAUDE.md asks to keep logic in Core so `dotnet test` runs anywhere. A separate
`Qound.App.Tests` (net10.0-windows) is not needed if the WPF view models only forward to Core presenters.

### Packages and native files

| Package | Licence | Use | CREDITS |
|---|---|---|---|
| CommunityToolkit.Mvvm | MIT | View models | Already listed |
| Lucide icons (copied as WPF `Geometry`, no package) | ISC | UI icons (DESIGN "Icons") | **Add** "Lucide, ISC" |

Optional, only if the hand test with 500 clips is slow: `VirtualizingWrapPanel` (MIT), which adds a CREDITS row.
No network, nothing paid.

### Behaviour from the spec

- **Frame 7, empty library.** The drop area and Add sound button. The Add sound file picker filters to MP3, WAV,
  OGG and FLAC and allows several files.
- **Frame 8, sounds added.**
  - The status note shows "6 sounds added" and, on the right, "2 files skipped (not a supported sound)" with
    Show list (opens a small list in the page).
  - Drag and drop accepts files and folders (`DataFormats.FileDrop`). Any other dragged data is refused (no drop
    cursor).
- **Frame 9, search.** Filters as you type. Esc clears it. "No clips match \<text>" when empty.
- **Frame 10, right-click.** The items listed above. Rename is inline; an empty name brings the old one back.
  - Show in folder runs `explorer.exe /select,"<Qound's copy>"`. It never opens the original.
  - Remove asks "Remove \<clip>? This deletes Qound's copy, not your original file."
- **Frames 11 and 14, playing and ended.**
  - A click plays once to both outputs.
  - The tile shows the playing state until `Finished` (marshalled to the UI thread), then returns to normal.
  - A missing file shows "File missing. Remove it or add it again."
  - A damaged file shows "\<Clip> can't be played. The file may be damaged." and the tile gets a badge.
- **Reorder.** Drag a tile; the order is saved at once.
- **Sidebar status card.** "CABLE Output" with "Live · NC Standard". When there is no virtual mic: "No virtual mic"
  (Set up button per Q35). When CABLE Input disappears: "Virtual mic not found" (Fix button per Q35).
- **Messages** appear inside the Qound window as a small bar at the top of the page. They never steal focus or
  bring the window forward.

### Edge cases

- **Big drops**: 1,000 files show progress; the UI stays responsive (import on a background thread).
- **Drops from browsers** (images, links): no drop cursor.
- **During playback**: renaming a playing clip keeps it playing; removing it stops it first.
- **Resize**: columns are added and removed as the window resizes; tiles never go under 200 wide.
- **Custom chrome**: maximized windows overflow the screen unless `WM_GETMINMAXINFO` is handled. Snap layouts on
  Windows 11 need the maximize button hit test (`HTMAXBUTTON`).
- **DPI**: 100% to 200% scaling and moving between monitors with different DPI.
- **Accessibility**: `AutomationProperties.Name` on icon buttons and tiles, so screen readers say the clip name.
- **Font fallback**: fonts must load from resources. Check with a fresh Windows user that doesn't have them
  installed.

### Tests

Core:
- `TimeTextTests`: `Short_clip_shows_minutes_and_seconds`, `Long_clip_shows_hours`, `Progress_shows_both_times`.
- `MessageQueueTests`: `New_message_replaces_the_old_one`, `Info_message_hides_after_the_agreed_time`,
  `Error_stays_until_dismissed` (Q22, `FakeTimeProvider`).
- `LibraryPresenterTests`:
  - `Empty_library_shows_the_empty_state`
  - `Search_filters_and_shows_no_match_text`
  - `Esc_clears_search`
  - `Playing_clip_is_marked_until_finished`
  - `Import_result_gives_added_and_skipped_notes`
  - `Missing_clip_play_gives_the_file_missing_message`
  - `Damaged_clip_play_gives_the_cannot_play_message_and_badge`
- `QoundSettingsTests`: `Window_bounds_default_and_round_trip` (Q24).

By hand (`dotnet run --project src/Qound.App`):
1. Fresh start (rename `%AppData%\Qound` first): the empty state shows, as in frame 7.
2. Drag 3 MP3s, 1 WAV, 1 OGG, 1 FLAC and 2 `.txt` files from Explorer. Expect "6 sounds added" and "2 files skipped
   (not a supported sound)". Show list names the 2 `.txt` files. `%AppData%\Qound\Sounds` holds 6 copies, and the
   originals are unchanged (check their modified times).
3. Drop a folder that has subfolders. The result follows Q18.
4. Drop the same MP3 again. "Name (2)" appears.
5. Type part of a name in search, in a different case. The tiles filter. Type nonsense and "No clips match
   \<text>" appears. Esc clears it.
6. Click a tile. You hear it once, and CABLE Output's meter moves (Sound settings > Recording). The tile shows
   progress and goes back to normal at the end.
7. Right-click: rename, set the volume to 150% and play (louder), Show in folder (Explorer selects Qound's copy),
   Remove (confirm text exact; the copy is gone, the original is still there).
8. Delete a copy in Explorer, then press F5 or restart. The tile shows the badge. Playing it shows "File missing.
   Remove it or add it again."
9. Drag a tile to a new place and restart: the order is kept.
10. Resize from minimum to full screen, maximize and restore, snap to the left, and move to a 150% DPI monitor.
    Nothing overflows or blurs.

**Size.** Three PRs:
1. `feature/app-shell`: theme styles, window chrome, nav, message bar, composition root, window bounds.
2. `feature/library-view`: empty state, add and drop, tiles, search, status notes.
3. `feature/library-actions`: right-click menu, rename, volume, remove, reorder, playing state, now playing bar.

**Depends on.** 3, 3b, settings, `ClipPlayer`.

**Risks.**
- Custom chrome bugs: use `WindowChrome` with explicit min/max handling, and run the hand test on Windows 10 and 11.
- Grid performance: start simple, measure with 500 clips, and virtualize only if needed.
- Thread mistakes (touching UI from the audio thread): everything goes through `UiDispatcher`. Debug builds assert
  the UI thread in view model setters.

---

## Piece 5: Hotkeys

**Goal.** Clips and the three global actions (Stop all, turn hotkeys off and on, Open Qound) work from anywhere in
Windows, including while Qound is in the tray and while a game is full screen. The Set hotkey dialog catches
conflicts with the exact spec messages.

**Out of scope.** The Settings > Hotkeys page layout (11), tray menu items (10), the low-level hook (only if the
hand test fails, see [Hotkeys in WPF](#hotkeys-in-wpf)).

### Files and classes

`Qound.Core/Hotkeys/`:

| File | What it holds |
|---|---|
| `KeyChord.cs` | `record KeyChord(Modifiers Mods, HotkeyKey Key)`, where `Modifiers` is Ctrl, Alt, Shift and Win. `HotkeyKey` is Qound's own enum with the Windows virtual-key code value, so it doesn't depend on WPF. `Parse("Ctrl+Num1")`, `ToString()`, canonical display names matching the key chips ("Num1", "Scroll Lock", "Pause", "Ctrl+Alt+Q"). Refuses modifier-only chords, and Esc and Backspace (the dialog uses them). |
| `HotkeyOwner.cs` | A clip (id and name) or an action (`StopAll`, `ToggleHotkeys`, `OpenQound`). |
| `HotkeyRegistry.cs` | Who owns which chord. `Check(chord, forOwner)` returns `Free`, `UsedByClip(name)`, `UsedByAction(action)` or `UsedByOtherApp`. Built from the library (clip hotkeys) and settings (global keys). |
| `IHotkeyRegistrar.cs` | `RegisterResult TryRegister(int id, KeyChord)` (Ok or TakenByOtherApp), `Unregister(int id)`, event `Pressed(int id)`. |
| `HotkeyService.cs` | Registers everything at start and on changes. Applies `HotkeysOn`: clip keys are unregistered when off, global keys stay (Q12). Turns `Pressed` into actions: play a clip, `StopAll`, flip `HotkeysOn`, open the window (through an `IAppActions` callback that the App implements). |
| `HotkeyDialogModel.cs` | Pure state for frame 12: current chord, message, `CanSave`. Esc cancels, Backspace clears, a free chord shows no message, a taken chord shows the message and disables Save. Checks other apps through the registrar's probe. |
| `HotkeyMessages.cs` | `UsedByClip(key, clip)` gives "\<key> used by \<Clip>. Use another key."; `UsedByOtherApp(key)` gives "\<key> is used by another app. Use another key."; global-action wording per Q11. |

`Qound.App/Hotkeys/`:

| File | What it holds |
|---|---|
| `Win32HotkeyRegistrar.cs` | A message-only window (`HwndSource` with parent `HWND_MESSAGE`) created at start, independent of `MainWindow`, so hotkeys work while the window is hidden. `RegisterHotKey` and `UnregisterHotKey` via `LibraryImport`, with `MOD_NOREPEAT`. `WM_HOTKEY` raises `Pressed`. Error 1409 (`ERROR_HOTKEY_ALREADY_REGISTERED`) becomes `TakenByOtherApp`. |
| `HotkeyDialog.xaml` | Frame 12. Compact dialog with a key box. Catches keys with `PreviewKeyDown`, reading `e.SystemKey` when `e.Key == Key.System` so Alt and F10 work, and blocks the key from reaching other controls. Conflict: key box border `State.ErrorBorder`, one line in `State.Error` under it, Save disabled. |
| Library header and menu | The Hotkeys toggle (bound to `HotkeysOn`) and Set hotkey menu item become live. |

### Packages and native files

None (user32 P/Invoke). No network.

### Behaviour from the spec (frames 12, 13)

- **Setting a key (frame 12).**
  - The dialog waits for a key or combo. A free one shows no message, and Save keeps it.
  - Taken by another clip: "\<key> used by \<Clip>. Use another key.", Save disabled.
  - Taken by Windows or another app: "\<key> is used by another app. Use another key."
  - Esc cancels, and Backspace clears the hotkey.
- **Global keys.** Hotkeys work while Qound is hidden in the tray and while a game is full screen, with no overlay
  (frame 13). Defaults: Pause stops all, Scroll Lock turns clip hotkeys off and on, Ctrl+Alt+Q opens Qound.
- **Hotkeys off.** The sidebar shows "Hotkeys off". The tray part (dimmed icon and tooltip, Q28) is in piece 10.
- **Removing a clip** frees its key (piece 3 already clears it; the service unregisters it).

### Edge cases

- **Ctrl+Pause** sends `VK_CANCEL`, not `VK_PAUSE`. Store the virtual key that arrives, and show "Ctrl+Pause".
- **Num keys with Num Lock off** send `VK_END`, `VK_DOWN` and so on. "Num1" only fires with Num Lock on. The dialog
  shows what was pressed ("End"), and the hand test checks both states.
- **F12** is reserved for debuggers, and `RegisterHotKey` refuses it. That shows "is used by another app", which is
  acceptable.
- **Win+ combos** are mostly reserved by Windows: same message.
- **AltGr** arrives as Ctrl+Alt on some layouts.
- **Keyboard layout.** Letter virtual keys change with the layout (AZERTY). A hotkey is saved by virtual key, so
  "A" on QWERTY is "Q" on AZERTY. Accept this and note it for the user docs.
- **Key repeat** while held: `MOD_NOREPEAT` stops repeats. Holding a key plays once.
- **Startup conflict**: a saved key that another app has since taken (Q13).
- **Our own keys**: a clip can't take Pause while Stop all has it (Q11 wording).
- **Hotkeys off** must not unregister the toggle key itself, or there would be no way back on.
- **Elevated games**: `RegisterHotKey` is delivered by Windows and is not blocked by UIPI for elevated foreground
  windows. Check this by hand: if a game runs as admin and keys don't fire, that is the trigger for the hook
  fallback.

### Tests

`KeyChordTests`
- `Parse_and_format_round_trip_for_every_default_key`
- `Display_names_match_key_chips`
- `Modifier_only_chord_is_refused`
- `Esc_and_Backspace_cannot_be_hotkeys`

`HotkeyRegistryTests`
- `Free_chord_is_free`
- `Chord_used_by_a_clip_names_the_clip`
- `Chord_used_by_stop_all_names_the_action`
- `A_clip_can_keep_its_own_chord`

`HotkeyServiceTests` (fake registrar)
- `Registers_global_and_clip_keys_at_start`
- `Hotkeys_off_unregisters_clip_keys_only`
- `Toggle_key_always_stays_registered`
- `Pressed_clip_key_plays_the_clip`
- `Pressed_stop_all_stops_everything`
- `Pressed_toggle_flips_hotkeys_on_and_saves`
- `Removed_clip_key_is_unregistered`
- `Startup_conflict_is_reported` (Q13)

`HotkeyDialogModelTests`
- `Free_chord_shows_no_message_and_save_is_on`
- `Chord_used_by_a_clip_shows_the_spec_message_and_save_is_off`
- `Chord_taken_by_another_app_shows_the_spec_message`
- `Esc_cancels_and_keeps_the_old_key`
- `Backspace_clears_the_key`

`HotkeyMessagesTests`: exact strings.

`HoldHotkeyHelper` (opt-in, `QOUND_HOTKEY_HOLD=1`, Windows): registers Ctrl+Alt+F9 in the test process for 60
seconds, to fake "another app" during the hand test.

By hand:
1. Set Num1 on a clip. Focus Notepad and press Num1: it plays. Minimize Qound and close it to the tray (after 10):
   it still plays.
2. Set the same Num1 on a second clip: "Num1 used by \<first clip>. Use another key.", Save is off.
3. Run `$env:QOUND_HOTKEY_HOLD="1"; dotnet test --filter HoldHotkey`, then try Ctrl+Alt+F9 in Qound within 60 s:
   "Ctrl+Alt+F9 is used by another app. Use another key."
4. Press Pause during playback: everything stops. Press Scroll Lock: clip keys stop working, Pause and Ctrl+Alt+Q
   still work, and the sidebar shows "Hotkeys off". Press it again to turn them back on.
5. Press Ctrl+Alt+Q with Qound hidden: the window shows and takes focus.
6. A full-screen game (any free game in true full screen, then Valorant as the reference app): clip keys and Pause
   work, nothing is drawn on screen, and the game keeps focus.
7. Num Lock off: Num1 does not play (expected). Check that the dialog shows "End" if that key is pressed.

**Size.** Two PRs:
1. `feature/hotkeys-core`: `KeyChord`, registry, service, dialog model, messages. Can run in parallel with piece 4.
2. `feature/hotkeys-app`: Win32 registrar, dialog view, wiring.

**Depends on.** 3 (clips and their hotkey text), settings (global keys, `HotkeysOn`), 4 (menu and header), 3b
(`ClipId` in requests).

**Risks.**
- Anti-cheat or elevated games swallowing keys: hand-test Valorant early (after 5a, a tiny console registrar is
  enough), and keep the hook fallback ready behind `IHotkeyRegistrar`.
- Layout and Num Lock confusion: show what was pressed and document it.

---

## Piece 6: Devices

**Goal.** Qound lists the real Windows devices and lets the user pick the Speaker, the Mic and the Virtual Mic,
which it finds by its exact VB-CABLE name. Changing devices switches at once, and unplugging falls back to the
Windows default and comes back when the device returns.

**Out of scope.** Mic capture itself (7), the setup wizard step 2 (later step, Q35), downloading VB-CABLE.

### Files and classes

`Qound.Core/Devices/`:

| File | What it holds |
|---|---|
| `AudioDevice.cs` | `record AudioDevice(string Id, string Name, DeviceFlow Flow, string InterfaceName, string Description)`. `Name` is the Windows friendly name, shown as-is and never renamed (CLAUDE rule 3). |
| `IDeviceCatalog.cs` | `Outputs`, `Inputs`, `DefaultOutput`, `DefaultInput`, event `Changed(DeviceChange)` (added, removed, default changed, state changed). |
| `VirtualMicFinder.cs` | Pure. Given the outputs and inputs, returns the virtual cable found, in this order: VB-CABLE (exact "CABLE Input" match, Q3), then VoiceMeeter, then Virtual Audio Cable (Q2). Returns the playback device to send to and the recording device users pick in other apps ("CABLE Output" for VB-CABLE). Never matches "CABLE In 16ch" (present on the owner's PC) or "CABLE-A/B Input". |
| `DeviceSelection.cs` | Pure. Turns the saved ids (`SpeakerDeviceId`, `MicDeviceId`, `VirtualMicDeviceId`; empty means default) into the devices to use now, with any fallback message. |
| `DeviceWatcher.cs` | Reacts to catalog changes. If the chosen Speaker or Mic disappears, switch to the Windows default and say so; when it returns, switch back. If the Virtual Mic disappears, play to the Speaker only and set the status (Q5). |
| `DeviceMessages.cs` | `Disconnected(device, default)` gives "\<device> disconnected. Using \<default> for now."; `VirtualMicNotFound` gives "Virtual mic not found". |
| `Audio/IOutputFactory.cs` | Becomes `IRendererFactory.Open(AudioDevice)`. |
| `Audio/OutputBus.cs` | `SwapRenderer(IAudioRenderer)`: stops the old device, starts the new one on the same mixer, so a playing clip continues on the new device. |
| `Audio/ClipPlayer.cs` | `UseSpeaker(device)` and `UseVirtualMic(device?)`. The virtual mic can appear or disappear after `Start`. `VirtualMicAvailable` becomes live. |

`Qound.Core/Audio/Wasapi/` (Windows-only, `[SupportedOSPlatform("windows")]`):

| File | What it holds |
|---|---|
| `MMDeviceCatalog.cs` | `MMDeviceEnumerator` plus `IMMNotificationClient`. Callbacks arrive on a COM thread: they only queue a "refresh" onto a worker thread and never call the enumerator inside the callback (that can deadlock). Reads friendly name, description and interface name (`PKEY_DeviceInterface_FriendlyName`). |
| `WasapiRenderer.cs` | Reopens when the stream is invalidated (`AUDCLNT_E_DEVICE_INVALIDATED`: format change, sleep, Bluetooth profile switch). |

`Qound.App`:

| File | What it holds |
|---|---|
| `Dialogs/DevicesDialog.xaml` | Frame 16. Compact, with Speaker, Mic and Virtual Mic dropdowns showing real names and "Windows default" at the top. Save applies at once and closes. |
| Sidebar status card | Live states: device name, "No virtual mic", "Virtual mic not found". |

### Packages and native files

NAudio (existing). No network.

### Behaviour from the spec (frame 16, Mixer section)

- **Defaults.** Speaker and Mic are the Windows defaults; the Virtual Mic is CABLE Input when found.
- **Change devices (frame 16).** Save switches devices without restarting Qound. A clip that is playing continues on
  the new device.
- **Unplugged.** Switch that output to the Windows default and show "\<device> disconnected. Using \<default> for
  now." When the device returns, go back to it.
- **Virtual mic missing.** Clips keep playing to the Speaker only. The status card shows "Virtual mic not found"
  with a Fix button (Q35).
- **Names.** Show the real VB-CABLE names everywhere: "CABLE Output" is the mic users pick, "CABLE Input" is where
  Qound sends clips (CLAUDE rule 3).

### Edge cases

- **No output device at all** (Q37). Today `ClipPlayer.Start` throws. The app must still open.
- **Windows default changes** while the setting is "default" (Q6).
- **The same device for Speaker and Virtual Mic**, or the Speaker set to CABLE Input: clips would double into the
  cable (Q7).
- **Device held in exclusive mode** by another app: opening fails. Treat it like unplugged, with fallback.
- **Bluetooth headsets** switch to hands-free and drop to 16 kHz, so the endpoint changes. The renderer reopens and
  3b's resampler copes with the new rate.
- **Sleep and resume** invalidate every stream. Reopen everything on resume.
- **Notification storms** (a dock with 5 devices): debounce refreshes to one per 250 ms.
- **The user renamed the endpoint** in the Sound control panel: match by interface name as well (Q3).
- **Several VB-Audio products installed**: VB-CABLE wins, the others are ignored.

### Tests

`VirtualMicFinderTests`
- `Finds_vb_cable_input_by_exact_name`
- `Ignores_cable_in_16ch`
- `Ignores_cable_a_and_b`
- `Finds_vb_cable_after_the_user_renamed_it` (Q3)
- `Falls_back_to_voicemeeter_then_virtual_audio_cable` (Q2)
- `Returns_none_when_no_cable`
- `Pairs_cable_input_with_cable_output`

`DeviceSelectionTests`
- `Empty_id_means_windows_default`
- `Saved_id_present_is_used`
- `Saved_id_missing_falls_back_to_default_with_the_spec_message`
- `Virtual_mic_missing_gives_speaker_only`

`DeviceWatcherTests` (fake catalog)
- `Unplugged_speaker_switches_to_default_and_says_so`
- `Returning_speaker_is_used_again`
- `Unplugged_virtual_mic_plays_to_speaker_only`
- `Virtual_mic_arriving_later_is_picked_up`
- `Windows_default_change_is_followed` (Q6)
- `Many_notifications_cause_one_refresh`

`OutputBusSwapTests`
- `Playing_clip_continues_on_the_new_renderer`: `FakeRenderer` A gets the first half, B the rest, with no restart.
- `Old_renderer_is_disposed`

`ClipPlayerDeviceTests`
- `Virtual_mic_can_be_added_after_start`
- `Virtual_mic_can_be_removed_while_playing`

`DeviceMessagesTests`: exact strings.

Opt-in `DeviceCatalogTests` (`QOUND_AUDIO_TEST=1`): lists real devices and finds CABLE Input on a PC with VB-CABLE.

By hand:
1. Open Change devices: every Windows device appears with its real name, and CABLE Input is preselected as the
   Virtual Mic.
2. Start a long clip and switch the Speaker to another output: it keeps playing on the new device from the same
   point.
3. Unplug a USB headset that is the chosen Speaker during a clip: the clip continues on the Windows default, and
   the message shows. Plug it back: Qound goes back to it.
4. Sound control panel > Playback > CABLE Input > Disable: the status card shows "Virtual mic not found", and clips
   play to the Speaker only. Enable it again: Qound picks it up.
5. Change the Windows default playback device while Qound uses "Windows default": it follows (Q6).
6. Sleep the PC during a clip, then wake it: playback works without restarting Qound.
7. Change CABLE Input's format (Properties > Advanced, 44.1 kHz): Qound reopens it and keeps working.

**Size.** Two PRs:
1. `feature/devices-core`: catalog, finder, selection, watcher, bus swap, `ClipPlayer` changes. Can run in
   parallel with 3 and 4.
2. `feature/devices-dialog`: dialog, status card, wiring.

**Depends on.** 3b (fixed 48 kHz rate), existing `ClipPlayer`, `OutputBus`, settings device ids.

**Risks.**
- COM callback deadlocks: queue only, never re-enter.
- NAudio 3 API differences from older samples: check the package XML docs, as in #7.
- Endpoint invalidation not reported by events: also catch errors on the render thread and reopen.

---

## Piece 7: Mixer page and Mic Voice

**Goal.** The Mixer page (frame 15) controls Personal, Others, Mic Voice and its Volume, and noise cancellation
(Q9), with Change devices and Test (frame 17) with striped meters. The user's real mic is captured and mixed into the CABLE Input output under the
clips, with low delay and no drift.

**Out of scope.** Noise cancellation processing (8, 9). The mic is passed through untouched here (the "Off" path).
The Mixer's noise cancellation choice is built here, bound to the setting; it starts working when 8 and 9 land.

### Files and classes

`Qound.Core/Voice/`:

| File | What it holds |
|---|---|
| `IAudioCapture.cs` | `SampleRate`, `Channels`, `Start(Action<ReadOnlySpan<float>, long qpcTime>)`, `Stop()`. Data arrives on the capture thread. |
| `Wasapi/WasapiMicCapture.cs` | NAudio WASAPI capture, shared, event-driven, 10 ms period. Converts to float. |
| `VoicePipeline.cs` | On a dedicated voice thread: downmix to mono, resample to 48 kHz, re-chunk to 10 ms frames, then a noise-suppressor slot (pass-through until 8), then `DriftBuffer`. All buffers are allocated once. |
| `DriftBuffer.cs` | A ring buffer between the voice thread and the CABLE Input render thread, with an adaptive resampler that holds the fill near its target. See [Clock drift](#mic-voice-clock-drift). |
| `VoiceSource.cs` | An `ISampleProvider` (stereo, 48 kHz) the Others bus reads: Mic Voice on or off, Volume 0 to 100%. When off it outputs silence and keeps draining the buffer. |
| `Audio/OutputBus.cs` | Split into a clip mix (scaled by Personal or Others) plus extra inputs that skip that volume (the voice, per Q4). Only the CABLE Input bus gets the voice; the Speaker never does. |
| `Meters/PeakMeter.cs` | Lock-free peak (written by the audio thread, read and reset by the UI timer), for Personal, Others and Mic. |
| `Meters/MeterModel.cs` | Pure: 24 stripes, green 0 to 65%, yellow 65 to 85%, red 85 to 100%. Level-to-stripe mapping in dBFS (-60 to 0 dB, linear across stripes). Peak hold of one stripe for 1.5 s (`TimeProvider`). |
| `Audio/TestChime.cs` | A 2-second chime generated in code (two soft sine notes with fade), so no sound file ships (Q33). Played once through `ClipPlayer` to both outputs. |
| `Presentation/MixerPresenter.cs` | Binds settings to the engine. Slider moves apply at once; saving per Q25 (debounced with `TimeProvider`). Test state: running, meters visible, stops by itself. |
| `Settings/SettingsStore.cs` | Debounced saves (Q25): `UpdateDeferred(change)` applies in memory and raises `Changed` now, and saves after 300 ms of quiet or on `Flush()` (called on exit). |

`Qound.App/Mixer/`: `MixerView.xaml` + `MixerViewModel`, and a `LevelMeter` control (24 stripes, 2 px gaps, 10 px
high, `Meter.*` tokens).

### Packages and native files

None new. NAudio's `WdlResampler` handles both resampling and the drift ratio. No network.

### Behaviour from the spec (frames 15, 17)

- **Mixer page (frame 15).** Personal (what you hear) and Others (what listeners hear) scale clips only (Q4). Mic
  Voice on or off with its own Volume (voice level). Noise cancellation: Off, Standard or High quality, with a level
  that is down greyed out (Q9, Q29). The note "Clip volume can be adjusted through right-click menu." Changes apply
  at once, even mid-clip, and are saved 300 ms after the last change (Q25).
- **Mic Voice.** The real mic is mixed into the Virtual Mic under the clips when Mic Voice is on, at its own Volume;
  the Others slider doesn't change it. Off sends only clips.
- **Test (frame 17).** Plays the 2-second test chime once and shows striped horizontal meters, green to yellow to
  red with a peak mark, under Personal and Others, plus a Mic meter beside Mic Voice. All meters show only while
  Test runs (Q10). It stops by itself.
- **No mic or no access (Q38).** Mic Voice and Test's Mic meter are off, with "Mic cannot be accessed. Turn on
  microphone access in Windows settings."
- **Change devices** opens the piece 6 dialog.
- **Privacy (CLAUDE rule 8).** Mic samples live only in memory buffers that are overwritten as they go. They are
  never written to disk or logged; logs hold only numbers such as buffer fill and timing.

### Edge cases

- **Mic formats**: 44.1 kHz, 16 kHz (Bluetooth hands-free), mono or stereo, 24-bit. All are converted.
- **Mic in exclusive use** by another app, or microphone access turned off in Windows privacy settings: capture
  fails or delivers silence. Show the Q38 message; silence alone can't be told apart from a quiet room, so only a
  failed open or an access-denied error triggers it.
- **Mic unplugged**: falls back to the default mic (piece 6).
- **No virtual mic**: the voice pipeline doesn't run at all (nowhere to send it).
- **Echo**: on loudspeakers, the mic picks up clips from the Speaker, so listeners hear clips twice (direct, and
  late through the mic). Recommend headphones in user docs. Noise cancellation reduces it only partly.
- **Start-up**: the drift buffer prefills to its target before output, so the first 20 ms are silent and there is
  no crackle.
- **Garbage collection on the audio thread**: no allocations in any `Read` or capture callback. A test checks
  `GC.GetAllocatedBytesForCurrentThread` around 1,000 reads.
- **Slider drags** produce hundreds of changes a second; saves are debounced (Q25), the engine follows at once.

### Tests

`DriftBufferTests`
- `Holds_fill_near_target_when_mic_is_0_05_percent_fast` (10 simulated minutes)
- `Holds_fill_near_target_when_mic_is_0_05_percent_slow`
- `Never_underruns_after_prefill`
- `Recovers_after_a_gap_in_capture`
- `Output_count_matches_request`

`VoicePipelineTests` (fake capture)
- `Stereo_44100_mic_becomes_mono_48000_frames`
- `Voice_reaches_others_bus_only_not_personal`
- `Mic_voice_off_sends_silence`
- `Volume_scales_voice`
- `Others_volume_does_not_scale_voice` (Q4)
- `Personal_and_others_scale_clips_only`
- `No_allocations_while_running`
- `Capture_open_failure_gives_the_mic_access_message` (Q38)

`MeterModelTests`
- `Silence_lights_no_stripes`
- `Full_scale_lights_all_24`
- `Colour_thresholds_at_65_and_85_percent`
- `Peak_holds_for_one_and_a_half_seconds_then_falls`

`TestChimeTests`
- `Chime_is_two_seconds_and_ends`
- `Test_plays_once_to_both_outputs`

`MixerPresenterTests`
- `Slider_change_applies_to_engine_at_once`
- `Save_happens_after_quiet_period`
- `Flush_saves_pending_change`
- `Meters_show_only_while_test_runs`
- `Noise_cancellation_choice_updates_setting_and_greys_a_level_that_is_down`

`SettingsStoreTests` (debounce, Q25)
- `UpdateDeferred_raises_changed_now_and_saves_later`
- `Flush_writes_at_once`

`LatencyHarness` (opt-in, `QOUND_LATENCY_TEST=1`): see [Latency budget](#latency-budget-for-the-real-voice-path).

By hand:
1. Mixer page: move Personal while a clip plays, and the volume changes at once. Restart Qound: the value is kept.
2. Turn on Windows "Listen to this device" on CABLE Output (Sound settings > Recording > CABLE Output > Properties
   > Listen) with headphones. Speak: you hear yourself a short time later. Turn Mic Voice off: silence. Play a clip:
   you hear the clip only.
3. Test: the chime plays once, the meters light green to yellow to red with a peak mark, the peak holds about
   1.5 s, and everything stops by itself.
4. Soak: leave Mic Voice on for 60 minutes with a tone from a phone speaker into the mic, listening on CABLE Output.
   There must be no pitch wobble, clicks or growing delay. The log shows drift-buffer fill staying within limits.
5. Reference app call (Discord or a game's voice chat, picking CABLE Output as the mic, with its own noise
   suppression off): voice and clips both arrive, and clips are not cut.
6. Run the latency harness for Off and write the median and maximum into the PR.

**Size.** Three PRs:
1. `feature/mixer-page`: page, sliders, debounce, meters, Test.
2. `feature/mic-voice`: capture, pipeline, drift buffer, bus split.
3. `feature/latency-harness`: opt-in measurement test.

**Depends on.** 3b (48 kHz, peak taps), 6 (Mic device, Change devices, virtual mic presence), settings.

**Risks.**
- Drift and glitches: soak test, a buffer-fill log, and a resampler controller tested in simulation.
- Higher delay than hoped: measure, then lower the render latency from today's 50 ms.
- Echo complaints: document headphones.

---

## Piece 8: Noise cancellation Standard (RNNoise)

**Goal.** When noise cancellation is Standard (the default), the real mic voice is cleaned with RNNoise before it is
mixed into CABLE Input; clips are never processed. The strength slider mixes processed and original voice.

**Out of scope.** High quality (9), the 5-second test (9, it works for both levels).

### Files and classes

`Qound.Core/Voice/`:

| File | What it holds |
|---|---|
| `INoiseSuppressor.cs` | `int FrameSize` (480 at 48 kHz), `TimeSpan Latency`, `void Process(ReadOnlySpan<float> input, Span<float> output)`, `IDisposable`. |
| `RnnoiseSuppressor.cs` | `LibraryImport` of `rnnoise_create`, `rnnoise_process_frame`, `rnnoise_destroy`. Scales float input to RNNoise's 16-bit range (times 32768) and back. One state per stream. |
| `NativeLibraryLoader.cs` | `NativeLibrary.TryLoad` from the app folder's `runtimes/win-x64/native`. Returns `Available`, `Missing` or `Failed(reason)`. Logged once, never thrown at the user. |
| `StrengthMixer.cs` | Output = strength × processed + (1 − strength) × original. The original is delayed by the suppressor's latency first, or the two copies would be out of step and sound hollow (comb filtering). |
| `NoiseModeSwitcher.cs` | Changes Off, Standard or High quality on the voice thread between frames, with a 10 ms crossfade so there is no click. |
| `VoicePipeline.cs` | Fills the suppressor slot from settings. |
| `NoiseLevelResolver.cs` | Pure, decided in Q29. Given the chosen level and which levels are available, returns the level to use and the message. Standard down uses High quality, High quality down uses Standard, both down use NC Off. Message "\<level that failed> is down, changed to \<level now used>." The levels that are down are greyed out in the Mixer, Settings > Mic and the tray. Whether this switch is saved is open point 2 in [Decisions](#decisions). |
| `NoiseMessages.cs` | `LevelDown(failed, nowUsed)`, plus the High quality texts from piece 9. |

`native/rnnoise/`: `CMakeLists.txt` (our own, listing RNNoise's C sources), `VERSION` (pinned release and
SHA-256), and `build.ps1`. See [Native libraries](#native-libraries-rnnoise-and-deepfilternet).

`Qound.App`: status card shows "Live · NC Standard" or "NC Off". Mic settings come in piece 11.

### Packages and native files

| Item | Licence | Notes |
|---|---|---|
| RNNoise (release 0.2, pinned) built to `rnnoise.dll` (x64) | BSD 3-Clause | Already in CREDITS. BSD requires the copyright notice to ship with binaries: add `THIRD-PARTY-NOTICES.txt` to the app output (new file, generated from CREDITS plus licence texts). |
| RNNoise model weights | BSD 3-Clause (same project) | Inside the release tarball (to confirm in 8a). If the build script has to fetch them, that happens in CI at build time only, never in the app. |

Nothing paid. The app makes no network call.

### Behaviour from the spec

- **Levels.** Off, Standard (RNNoise, about 10 ms, the default) or High quality.
- **Voice only.** Applies only to the real mic voice, never to clips.
- **Strength.** 0 to 100% mixes processed and original voice; the default is 70%.
- **Status card** shows the level ("Live · NC Standard").
- **A level is down** (Q29): Standard down switches to High quality ("Standard is down, changed to High quality."),
  or to NC Off when High quality is also down or not shipped (Q30) ("Standard is down, changed to NC Off.").

### Edge cases

- **DLL missing or fails to load**: handled by `NoiseLevelResolver` (Q29). Never a crash.
- **Mic not at 48 kHz**: resampled before RNNoise (piece 7 does this).
- **Strength 0%**: original voice only, but still delayed by 10 ms to stay aligned. Strength 100%: processed only.
- **Switching levels while talking**: crossfade, no click.
- **Very quiet input** (denormal numbers) can slow some CPUs. RNNoise handles its own; the strength mixer adds a
  tiny constant offset.
- **Old CPUs without AVX2**: the build includes RNNoise's plain C path with runtime CPU detection
  (`RNN_ENABLE_X86_RTCD` if available in the pinned release), so it works everywhere.

### Tests

`StrengthMixerTests`
- `Strength_100_gives_processed_only`
- `Strength_0_gives_original_delayed_by_latency`
- `Strength_70_mixes_70_30`
- `Original_and_processed_stay_aligned`: an impulse comes out once, not twice.

`NoiseModeSwitcherTests` (fake suppressor)
- `Switch_happens_between_frames`
- `Crossfade_has_no_step`

`FrameAccumulatorTests`
- `Odd_capture_sizes_become_exact_480_frames`
- `No_samples_lost_or_repeated`

`NativeLibraryLoaderTests`
- `Missing_dll_reports_missing`

`NoiseLevelResolverTests` (Q29, Q30)
- `Standard_down_uses_high_quality_with_the_message`
- `High_quality_down_uses_standard_with_the_message`
- `Both_down_use_nc_off_with_the_message`
- `Standard_down_without_high_quality_shipped_uses_nc_off`
- `Available_level_is_used_with_no_message`
- `Levels_that_are_down_are_reported_for_greying_out`

`RnnoiseNativeTests` (trait `Native`, run in CI after the native build and locally with `QOUND_NATIVE_TEST=1`)
- `Loads_and_processes_a_frame`
- `White_noise_is_reduced_by_at_least_10_dB`
- `A_steady_tone_is_not_removed_entirely`

By hand:
1. Mixer or Settings with Standard on. Turn on a fan or type loudly near the mic while speaking, and listen on
   CABLE Output (Listen to this device). The background is mostly gone and speech stays clear.
2. Strength at 0%, 70% and 100%: noise comes back step by step, and there is no hollow or echo sound at 70%.
3. Switch Off, Standard, Off while speaking: no clicks.
4. Rename `rnnoise.dll` in the app folder and start Qound with Standard chosen: it starts, uses High quality and
   shows "Standard is down, changed to High quality." Standard is greyed out. Rename the DeepFilterNet DLL too:
   "Standard is down, changed to NC Off." Put both back and restart: Standard is used again.
5. Latency harness for Standard: median and maximum in the PR.

**Size.** Two PRs:
1. `feature/native-rnnoise-ci` (8a): CMake, CI job, DLL into the app output, notices file, native tests. **Start
   now**, in parallel with everything else.
2. `feature/nc-standard`: suppressor, strength, switcher, status card.

**Depends on.** 7 (voice pipeline), 8a.

**Risks.**
- MSVC can't compile RNNoise's C99 variable-length arrays: build with `clang-cl`, which comes free with the Visual
  Studio Build Tools on the GitHub `windows-latest` image.
- The model is downloaded at build time: pin by SHA-256, and cache it in CI.

---

## Piece 9: Noise cancellation High quality (DeepFilterNet)

**Goal.** Offer a stronger cleaner (DeepFilterNet, about 40 ms), switch to Standard on its own if the PC can't keep
up, with the exact spec message. Add the 5-second test, which records the mic into memory only and plays it back
with the chosen setting.

**Out of scope.** Training or changing the model. GPU use.

### Files and classes

`Qound.Core/Voice/`:

| File | What it holds |
|---|---|
| `DeepFilterSuppressor.cs` | `LibraryImport` of the libDF C API at the pinned tag: create from a model file, frame length, process frame, set attenuation limit, free. Exact signatures are confirmed in spike 9a. Frame 480 at 48 kHz. `Latency` comes from the model (about 40 ms; the measured value is used for the strength mixer's delay). |
| `CpuWatchdog.cs` | Pure, using `TimeProvider`. Inputs per frame: processing time and backlog (frames waiting). Overloaded when backlog is over 2 frames or processing is over 100% of the frame time. If overloaded continuously for 2 seconds, it triggers once. The first second after start is ignored (warm-up). |
| `HighQualityFallback.cs` | On trigger: switch the pipeline to Standard, save `NoiseCancellation = Standard` (Q31), and send the message "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard." If Standard is down (Q29), switch to NC Off instead, with "High quality is down, changed to NC Off." (open point 1 in [Decisions](#decisions)). |
| `NoiseTest.cs` | The 5-second test. Taps the mic stream already being captured (no second capture) into one preallocated `float[]` of 5 s × 48,000. Then runs it offline through the current level and strength, plays it once to the Speaker only (Q32) as an in-memory `IClipStream`, and clears the array when done or cancelled. Never touches the file system. |
| `NoiseMessages.cs` | Extends the piece 8 file: the fallback text, and "Adds about 40 ms of delay to your voice." |

`native/deepfilternet/`: `VERSION` (pinned DeepFilterNet tag and commit), `build.ps1` (cargo), the model file
(`DeepFilterNet3_onnx.tar.gz` from the same tag) with its SHA-256.

`Qound.App`: High quality option card with the delay note, the "Record 5 s and listen" button and its states (in
the Mic settings, piece 11, and later setup step 3).

### Packages and native files

| Item | Licence | Notes |
|---|---|---|
| DeepFilterNet libDF built with the C API feature to a DLL (x64) | MIT or Apache 2.0 | In CREDITS already. |
| DeepFilterNet3 model | MIT or Apache 2.0 (same repo) | Shipped next to the DLL, or embedded if the crate's default-model feature works on Windows (decided in 9a). |
| Rust crates it pulls in (tract ONNX runtime and others) | Mostly MIT or Apache 2.0 | Generate the list with `cargo about` (free, MIT or Apache) into `THIRD-PARTY-NOTICES.txt`. Fail CI if a crate has a copyleft licence (GPL). |
| Rust toolchain, `Swatinem/rust-cache` action | MIT or Apache 2.0 | Build-time only, free on GitHub Actions. |

Nothing paid, no app network call. Expect the DLL plus model to add several MB to the installer; measure in 9a.

### Behaviour from the spec

- **High quality** is DeepFilterNet at about 40 ms. Choosing it shows "Adds about 40 ms of delay to your voice."
- **CPU fallback.** If High quality can't keep up (the audio buffer runs late for 2 seconds), Qound switches to
  Standard, saves it, and shows "High quality noise cancellation was too heavy for this PC, so Qound switched to
  Standard." If Standard is down, the fallback ends at NC Off (Q29).
- **Not shipped** (Q30): if 9a fails, v1 has no DeepFilterNet files and High quality is greyed out everywhere.
- **Test.** Records 5 seconds and plays it back once, on the Speaker only, with the current setting. Mic audio is never recorded to disk
  except this test, which is kept in memory (CLAUDE rule 8).
- **Brief.** "a fallback to Standard on slow CPUs."

### Edge cases

- **DLL or model missing or corrupt**: High quality is down, so `NoiseLevelResolver` uses Standard with "High
  quality is down, changed to Standard." (Q29).
- **Standard down and High quality too slow**: the fallback can't go to Standard, so it ends at NC Off (Q29).
- **Laptops on battery** throttle the CPU, which may trigger the fallback during a call. It doesn't switch back by
  itself; the user picks High quality again (Q31).
- **Tract allocations on first frames**: watchdog warm-up of 1 s.
- **Test while Mic Voice is live**: the tap copies the stream and doesn't interrupt the live voice.
- **Test with no mic**: the button is disabled (Q38).
- **Test cancelled** (closing the page): the array is cleared at once.
- **Delay higher than 40 ms in practice** (lookahead plus buffering): measure and update the note text only with
  the owner's OK.

### Tests

`CpuWatchdogTests` (`FakeTimeProvider`)
- `Triggers_after_two_seconds_of_overload`
- `Does_not_trigger_at_one_point_nine_seconds`
- `Short_spikes_reset_the_timer`
- `Ignores_the_first_second`
- `Triggers_only_once`

`HighQualityFallbackTests`
- `Fallback_switches_to_standard_saves_and_gives_the_exact_message`
- `Fallback_with_standard_down_ends_at_nc_off`

`NoiseTestTests` (fake capture, fake player)
- `Records_exactly_five_seconds`
- `Plays_back_once_to_speaker_only`
- `Uses_current_level_and_strength`
- `Clears_the_buffer_after_playback_and_on_cancel`
- `Writes_no_files`: runs with a temp `%AppData%` and checks no file appears anywhere under it.

`DeepFilterNativeTests` (trait `Native`)
- `Loads_model_and_processes_a_frame`
- `White_noise_is_reduced_by_at_least_15_dB`
- `Reports_frame_length_480`

By hand:
1. Pick High quality: the note shows. Talk with a fan on and listen on CABLE Output: cleaner than Standard.
2. Force a slow PC: set the "Power saver" plan and, in Task Manager > Details, set Qound's affinity to CPU 0 only.
   Within a few seconds the exact message shows and the level is Standard. Restart Qound: Standard is still chosen.
3. Record 5 s and listen with Off, Standard and High quality: each plays once on the Speaker. CABLE Output hears
   nothing from the test (Q32). Check `%AppData%\Qound` for new files: there are none.
4. Latency harness for High quality: median and maximum in the PR.
5. Check the installer size change.

**Size.** Three PRs:
1. `feature/native-deepfilter-ci` (9a): the spike, then CI. **Start now**, time-boxed to 2 days. Exit criteria: DLL
   builds in Actions, loads in a console test, processes 10 s of audio, CPU time per 10 ms frame under 3 ms on the
   owner's PC.
2. `feature/nc-high-quality`: suppressor, watchdog, fallback.
3. `feature/noise-test`: the 5-second test (also used by Standard and Off).

**Depends on.** 7, 8 (suppressor slot, strength mixer, switcher), 9a, settings.

**Risks.**
- The highest risk in Step 3: the build fails, or it is too slow or too big. Do the spike first; if it fails the
  exit criteria, v1 ships without DeepFilterNet and High quality is greyed out (Q30, decided). Pieces 9b and the
  5-second test still go ahead: the test works with Off and Standard.
- C API changes between DeepFilterNet tags: pin a tag and wrap it in `DeepFilterSuppressor` only.

---

## Piece 10: Tray and window

**Goal.** Qound runs in the background from the tray so hotkeys keep working, explains this on close until the user
ticks "Don't show this again", starts with Windows (hidden), runs as a single instance, and never draws over a
full-screen app.

**Out of scope.** The update dot on the tray icon (update step), the uninstaller.

### Files and classes

`Qound.Core/Lifecycle/`:

| File | What it holds |
|---|---|
| `CloseDecision.cs` | Pure (Q26, canvas frame 18): `OnCloseRequested(settings)` returns `HideToTray`, `ShowCloseDialog` or `Exit`. `OnCloseDialogChoice(GotIt or QuitInstead, dontShowAgain)` returns what to do and the setting changes: ticked sets `FirstCloseDialogShown` (meaning "don't show again"); ticked with Quit instead also sets `CloseToTray = false`. Unticked changes nothing, so the dialog shows on the next close too. |
| `StartupArgs.cs` | Parses `--background` (start hidden, used by start with Windows). |
| `IAutoStart.cs` | `IsEnabled`, `Enable(exePath)`, `Disable()`. |
| `AutoStartSync.cs` | Keeps the Run entry in step with `StartWithWindows`, and rewrites the path at each start if the exe moved. |
| `IFullScreenProbe.cs` | `bool IsSomethingFullScreen()`. |
| `TrayMenuModel.cs` | Pure: the frame 19 items in order, their labels and enabled state, the current noise cancellation level and the levels that are down, and which icon and tooltip to show. `TrayIconHost` only draws it. |

`Qound.App/Shell/`:

| File | What it holds |
|---|---|
| `TrayIconHost.cs` | H.NotifyIcon.Wpf `TaskbarIcon` with `Qound-tray.ico`, swapped for the dimmed tray icon from the Asset Pack while clip hotkeys are off (Q28). Left-click opens the window. Right-click menu as canvas frame 19 (Q8), styled like the context menu: Open Qound, Stop all sounds, Pause hotkeys, Noise cancellation: \<level> (submenu, open point 4), Quit. Tooltip "Qound", or "Qound · Hotkeys off". Never calls balloon or notification methods. |
| `CloseToTrayDialog.xaml` | Frame 18: title "Qound is still running", text "Qound is in the tray icon on the taskbar, running in the background.", a "Don't show this again" checkbox, and the buttons Quit instead and Got it. |
| `SingleInstance.cs` | Named `Mutex` `Local\Qound-<user SID hash>` plus a named `EventWaitHandle` to ask the running copy to show itself. The second copy calls `AllowSetForegroundWindow(ASFW_ANY)` before signalling, so Windows lets the first copy come to the front. Handles `AbandonedMutexException` (after a crash). |
| `RegistryAutoStart.cs` | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `Qound` = `"<exe>" --background`. No admin. Velopack's install path (`%LocalAppData%\Qound\current\Qound.exe`) stays the same across updates. |
| `FullScreenProbe.cs` | `SHQueryUserNotificationState`: `QUNS_BUSY`, `QUNS_RUNNING_D3D_FULL_SCREEN` and `QUNS_PRESENTATION_MODE` count as full screen. Used to make sure no background event ever shows or activates a window. |
| `QuitCommand.cs` | Stops all audio and capture, unregisters hotkeys, flushes pending settings, removes the tray icon, then exits. |

### Packages and native files

| Package | Licence | Why |
|---|---|---|
| H.NotifyIcon.Wpf | MIT (confirm on NuGet when adding) | See [Tray](#tray). Add to CREDITS. |

No network.

### Behaviour from the spec (frames 18, 19)

- **Close.** With close to tray on, X hides the window and Qound keeps running.
  - Closing shows the frame 18 dialog until "Don't show this again" is ticked. Got it keeps Qound in the tray.
  - Quit instead exits fully, stopping all audio and hotkeys.
  - Ticked with Got it: later closes hide to the tray without asking. Ticked with Quit instead: Close to tray turns
    off, so later closes quit without asking (Q26).
  - With close to tray off, X exits fully.
- **Tray (Q8).** Left-click opens the window. Right-click menu: Open Qound, Stop all sounds, Pause hotkeys,
  Noise cancellation: \<level>, Quit. While clip hotkeys are off: the dimmed icon and "Qound · Hotkeys off" (Q28).
- **Single instance.** Starting Qound while it runs brings the existing window to the front, even during full screen
  (Q27).
- **Start with Windows.** Starts hidden in the tray. On by default, set at first run; the installer has no options
  (Q34).
- **Full screen.** No overlay or toast appears at all when any app is full screen. Hotkeys still work (CLAUDE rule
  5). Messages only ever appear inside the Qound window.

### Edge cases

- **Explorer restarts** (`TaskbarCreated` message): the icon must come back (check that H.NotifyIcon handles it;
  otherwise re-add it).
- **Windows shutdown or log off** while Qound is hidden: the close handler must not show the dialog
  (`SessionEnding`), and must flush settings.
- **Windows 11** hides new tray icons in the overflow. Nothing to fix; mention it in the first-close text (already
  says "tray icon on the taskbar").
- **Two users on one PC**: `Local\` is per session, so each user gets their own instance.
- **Start with Windows before audio services are ready**: device open retries for up to 30 s (uses piece 6's reopen
  path).
- **Open Qound hotkey or second launch while a game is full screen**: the window shows, because the user asked
  (Q27).
- **First run**: the Run entry is created once when `SetupCompleted` is still false and `StartWithWindows` is on
  (Q34). After that only the setting drives it.
- **High DPI tray icon**: the `.ico` needs 16, 20, 24 and 32 px frames. Check the Asset Pack file.

### Tests

`CloseDecisionTests`
- `Close_to_tray_off_exits`
- `Close_shows_the_dialog_until_dont_show_again_is_ticked`
- `Got_it_unticked_hides_and_asks_again_next_time`
- `Got_it_ticked_hides_and_never_asks_again`
- `Quit_instead_unticked_exits_and_asks_again_next_time`
- `Quit_instead_ticked_exits_and_turns_close_to_tray_off`

`TrayMenuModelTests` (Core, pure)
- `Menu_has_the_five_frame_19_items_in_order`
- `Pause_hotkeys_flips_hotkeys_on`
- `Noise_cancellation_item_shows_the_current_level_and_greys_levels_that_are_down`
- `Hotkeys_off_uses_the_dimmed_icon_and_tooltip`

`StartupArgsTests`: `Background_flag_starts_hidden`, `No_flag_shows_window`.

`AutoStartSyncTests` (fake `IAutoStart`)
- `Setting_on_adds_entry`
- `Setting_off_removes_entry`
- `Moved_exe_path_is_rewritten`

By hand:
1. X: the dialog matches frame 18 (title, text, checkbox, two buttons). Got it without ticking: the window hides,
   the tray icon stays, and hotkeys work. Open and X again: the dialog shows again. Tick the box and Got it: X
   never asks again.
2. Reset settings, X, tick the box, Quit instead: Qound exits, the tray icon goes, and hotkeys stop. Start Qound and
   press X: it quits without asking, and Settings > General shows Close to tray off.
3. Tray: left-click opens. Right-click shows the 5 frame 19 items. Stop all sounds stops a playing clip. Pause
   hotkeys turns clip hotkeys off: the icon dims, the tooltip says "Qound · Hotkeys off", and the sidebar agrees.
   Noise cancellation changes the level, and the Mixer agrees. Quit exits.
4. Start Qound twice: one instance, and the window comes to the front.
5. Turn on Start with Windows and sign out and in: Qound is in the tray with no window, and hotkeys work. Check
   `HKCU\...\Run\Qound` in regedit.
6. Full-screen game for 10 minutes: unplug a device, let High quality fall back, finish an import in the
   background. Nothing appears over the game. The messages are waiting in the window afterwards.
7. Restart Explorer (Task Manager > Windows Explorer > Restart): the tray icon comes back.

**Size.** Two PRs:
1. `feature/tray`: tray icon, menu, close to tray, first-close dialog, quit.
2. `feature/app-lifecycle`: single instance, start with Windows, start hidden, full-screen guard.

**Depends on.** 4 (window), 5 (toggle and Stop all), settings (`CloseToTray`, `FirstCloseDialogShown`,
`StartWithWindows`).

**Risks.**
- Tray library maintenance: H.NotifyIcon is active. If it breaks, fall back to WinForms `NotifyIcon` behind the
  same `TrayIconHost`.
- Focus-steal rules: `AllowSetForegroundWindow`, hand-tested.

---

## Piece 11: Settings pages

**Goal.** Build the six Settings sections (frames 20 to 25), each bound to `SettingsStore`, so every choice in the
Defaults table can be changed and is saved at once. The pages reuse the dialogs and controls from earlier pieces.

**Out of scope.**
- The update check and its banner (update step).
- The uninstall flow.
- Running setup again: the button shows only once the wizard exists (Q35).

### Files and classes

`Qound.App/Settings/`: `SettingsView.xaml` (110 wide section list beside the content) and one section view and view
model each.
- **GeneralSection (frame 20).** Start with Windows, Close to tray, and Check for updates toggles. Run setup again
  and Uninstall Qound (Q35).
- **AudioSection (frame 21).** The devices in use with a Change devices button. "When a playing clip is pressed
  again": Restart it, Stop it, Play another copy on top.
- **MicSection (frame 22).** Option cards Off, Standard and High quality (with the delay note), the Strength slider,
  and Record 5 s and listen. A level that is down, or High quality when v1 ships without it, is greyed out (Q29,
  Q30). With no mic access, the test button is off (Q38).
- **HotkeysSection (frame 23).** A master toggle, and key boxes for Stop all sounds, Turn hotkeys off and on, and
  Open Qound, each opening the piece 5 dialog.
- **LibrarySection (frame 24).** "Sounds are always copied into Qound's own folder" with the path and Open folder.
- **AboutSection (frame 25).** Version (from the assembly), licence MIT, and credits (CREDITS.md embedded as a
  resource). The Check for updates button arrives in the update step.

`Qound.Core/Presentation/SettingsPresenter.cs`: maps settings to labels (for example `PlayingClipRule.Overlap` to
"Play another copy on top") and applies changes through `SettingsStore.Update` (or `UpdateDeferred` for sliders). It
listens to `Changed` so the pages update when the tray or a hotkey changes something.

### Packages and native files

None. No network.

### Behaviour from the spec

- Every value is saved to `settings.json` the moment it changes (Q25 for sliders).
- The labels come from the spec: "Pressing a clip that is playing" choices, "Turn hotkeys off and on", "Open
  Qound", "Stop all sounds".
- High quality shows "Adds about 40 ms of delay to your voice."

### Edge cases

- **Changed elsewhere** (tray, hotkey, CPU fallback): the page reflects it within one UI tick.
- **A save fails** (disk full, folder locked): the change is rolled back and the page shows the old value, with
  "Changes not saved. Check your storage remaining." (Q39).
- **Open folder when `Sounds` doesn't exist yet**: create it first.
- **Hotkeys off** while editing keys: the dialog still checks conflicts against every key.

### Tests

`SettingsPresenterTests`
- `Every_choice_has_its_spec_label`
- `Toggle_change_saves_at_once`
- `Slider_change_saves_after_quiet_period`
- `External_change_updates_the_page`
- `High_quality_shows_the_delay_note`

By hand: open each section and change every control. Restart Qound: everything is kept. Toggle hotkeys from the tray
while Settings > Hotkeys is open: the toggle follows. Open folder opens `%AppData%\Qound\Sounds`.

**Size.** Two PRs:
1. `feature/settings-pages`: General, Audio, Library, About (after 4 and 6).
2. `feature/settings-mic-hotkeys`: Mic and Hotkeys (after 5, 8 and 9).

**Depends on.** 4, 5, 6, 8, 9, 10 (Start with Windows sync), `SettingsStore`.

**Risk.** Two-way binding loops (page changes the setting, `Changed` updates the page, which changes it again).
Guard by comparing values before applying, and by the store's own "no change, no event" rule.

---

## Threading

| Thread | Who runs there | Rules |
|---|---|---|
| **Render threads** (one per output, made by `WasapiPlayer`, MMCSS "Pro Audio" priority) | `OutputBus` mixer, `ClipSource.Read`, `VoiceSource.Read`, the resampler to the device, peak taps. `ClipPlayback.Finished` is raised here today. | No allocations, no locks held for more than a few instructions (the NAudio mixer's own short lock is accepted), no logging, no file or UI access. Events raised here must be tiny and only post work elsewhere. |
| **Capture thread** (mic, made by NAudio WASAPI capture) | Copies each mic packet into a ring buffer, with its timestamp. | Same rules. Never runs noise cancellation (too heavy for High quality). |
| **Voice thread** (ours, above-normal priority, joined to MMCSS "Pro Audio") | Downmix, resample, 10 ms framing, RNNoise or DeepFilterNet, strength mix, CPU watchdog, writing into `DriftBuffer`. | Preallocated buffers only. Mode switches arrive through a single-writer field it reads between frames. |
| **UI thread** (WPF dispatcher) | Views and view models, `DispatcherTimer` at about 30 per second for progress and meters, `WM_HOTKEY` (the message-only window lives here), tray events. | Never waits on audio threads. Reads audio state through atomic fields (`Position`, peaks). |
| **Background tasks** (`Task.Run`) | Imports (copy, probe, waveform), debounced settings and library saves, device catalog refreshes, the noise test's offline processing. | Results come back through `UiDispatcher`. Library and settings mutations are serialized by their own locks. |
| **COM notification thread** (from Windows) | `IMMNotificationClient` callbacks. | Only queues a refresh. Never calls device APIs from inside the callback. |

**How events cross.** Core never references WPF or the dispatcher. Each Core event documents its thread (as
`ClipPlayback.Finished` already does). The App subscribes and calls `UiDispatcher.Post`. Frequent values (position,
levels, drift fill) are not events at all: the UI polls them on its timer. Commands from the UI into the audio engine
(play, stop, volume, mode) are thread-safe calls that set fields or add mixer inputs, and they never block on the
render thread.

---

## Latency budget for the real voice path

"Voice delay" means from sound hitting the mic to the same sound arriving in CABLE Input inside Qound. After that,
VB-CABLE's own buffer and the receiving app's capture buffer add more, which Qound doesn't control but the harness
measures.

| Stage | Off | Standard | High quality |
|---|---|---|---|
| Mic capture buffer (WASAPI shared, event, 10 ms period) | 10 | 10 | 10 |
| Re-chunking to 10 ms frames (average) | 5 | 5 | 5 |
| Noise cancellation, algorithm delay | 0 | about 10 | about 40 |
| Noise cancellation, compute per frame | 0 | under 1 | 2 to 8 |
| Drift buffer target fill | 10 | 10 | 15 (more jitter) |
| Render buffer to CABLE Input (shared, event; today 50 ms, target 20 ms) | 20 | 20 | 20 |
| **Qound target (ms)** | **about 45** | **about 55** | **about 95** |
| Agreed limit for v1 (Q40) | 60 | 75 | 120 |

**Revisit after the first release (Q40).** The owner accepted these limits for v1 only and wants tighter ones later.
After v1 ships, use the harness numbers from real PCs to set lower limits, starting with the render buffer (20 ms)
and the drift buffer target (10 to 15 ms), which are the parts Qound controls.

**How we measure** (`feature/latency-harness`, opt-in with `QOUND_LATENCY_TEST=1`, Windows with VB-CABLE):
1. **End to end, acoustic.** The harness starts Qound's engine with Mic Voice on and plays a short click to the
   Speaker 20 times, 1 s apart. The physical mic picks it up. The harness records the physical mic and CABLE Output
   at the same time, in memory only, and finds each click's onset in both. The time difference is Qound's voice
   delay plus VB-CABLE's. It reports median and maximum for Off, Standard and High quality. This audio is test-only,
   kept in memory and discarded, so CLAUDE rule 8 holds.
2. **Inside Qound.** Debug builds log, once a second, the time from a capture packet's device timestamp (WASAPI's
   QPC position) to the moment its samples are handed to the CABLE Input render buffer, plus the render stream
   latency reported by WASAPI. Numbers only, never audio.
3. Each noise cancellation PR posts its harness numbers. A result over the agreed limit blocks the merge.

---

## Mic Voice clock drift

The mic and CABLE Input are driven by different clocks: the mic's hardware, and VB-CABLE's own timer. Even 0.01%
difference is about 0.3 s of drift per hour. Left alone, the buffer between them either empties (clicks and gaps) or
grows (delay creeps up).

**Plan.** Use `DriftBuffer`, a ring buffer between the voice thread and the CABLE Input render thread, with an
adaptive resampler on the read side:
- **Target fill** is 10 ms (15 ms for High quality). The buffer is prefilled before output starts.
- **Controller.** On every render read, measure the fill, smooth it (moving average over about 1 s), and set the
  resampler ratio to `1 + k × (fill − target)`, limited to ±0.5%. The change is too small to hear as pitch.
  `WdlResampler` takes a new ratio per call.
- **Large errors.** If the fill is still beyond ±30 ms (a hiccup, sleep, or device switch), drop or insert whole
  10 ms frames once, with a short crossfade, then go back to smooth control.
- **Logging.** Fill and ratio are logged as numbers once a second in debug builds.
- **Tests.** A simulation with a producer 0.05% fast or slow for 10 simulated minutes checks the fill stays within
  ±5 ms of target and never underruns (piece 7 tests).
- **By hand.** The 60-minute soak in piece 7.

Clips don't need this: they are read on demand by each output from files, so each output's clock pulls exactly what
it needs.

---

## Native libraries (RNNoise and DeepFilterNet)

| | RNNoise | DeepFilterNet |
|---|---|---|
| Source | xiph RNNoise, pinned release tarball and SHA-256 in `native/rnnoise/VERSION` | Rikorose/DeepFilterNet, pinned tag and commit in `native/deepfilternet/VERSION` |
| Build tool (free) | CMake plus `clang-cl` from Visual Studio Build Tools on `windows-latest` | Rust stable (on `windows-latest`) with `cargo build --release` on the libDF crate with its C API feature |
| Output | `rnnoise.dll` (x64) | libDF DLL (x64) plus the DeepFilterNet3 model file |
| Licence handling | BSD notice in `THIRD-PARTY-NOTICES.txt` | MIT or Apache; `cargo about` lists every crate; CI fails on copyleft |

**CI changes** (`.github/workflows/build.yml`):
1. **New `native` job** (windows-latest).
   - Restores a cache keyed on the hash of `native/**`.
   - On a miss: downloads the pinned sources (build-time network is fine; the app never does this), checks SHA-256,
     and builds both. DeepFilterNet uses `Swatinem/rust-cache`.
   - Uploads the artifact `qound-native` (DLLs, model, notices).
   - A cache hit takes seconds; a cold DeepFilterNet build may take 10 to 20 minutes, which is free on public repos.
2. **The `build` job** gets `needs: native`. It downloads the artifact into `artifacts/native/`. `Qound.App.csproj`
   includes those files as content under `runtimes/win-x64/native/` when present.
3. **Tests.** Normal `dotnet test` stays native-free. A new step runs
   `dotnet test --filter Category=Native` with `QOUND_NATIVE_TEST=1`.
4. **Local development.** `build/get-native.ps1` fetches the latest `qound-native` artifact with `gh run download`
   (free), or builds locally if Rust and Build Tools are installed. The app runs without the DLLs too (see below).

**How the DLLs reach the app.**
- They are copied into the publish folder.
- Velopack packs the whole folder, so updates replace them atomically with the app.
- No DLL is ever downloaded at run time (CLAUDE rule 7).

**How they load.**
- `NativeLibraryLoader` calls `NativeLibrary.TryLoad` with the full path in the app folder, never a search of
  `PATH`, so no DLL planting.
- P/Invoke goes through `LibraryImport` with a resolver.
- The model file path is passed explicitly.

**When something is missing or too slow.**
- **DLL or model missing, or it fails to load** (Q29): never crash. Log once. That level is "down":
  Standard down uses High quality, High quality down uses Standard, both down use NC Off, with "\<level that
  failed> is down, changed to \<level now used>." The down level is greyed out in the Mixer, Settings > Mic and the
  tray.
- **Not shipped** (Q30): if the DeepFilterNet spike fails, the installer has no DeepFilterNet files, High quality is
  greyed out, and Standard down goes straight to NC Off.
- **CPU too slow for High quality**: the watchdog fallback with the spec message (piece 9). If Standard is down at
  that moment, the fallback ends at NC Off.
- **CPU too slow for Standard**: very unlikely (RNNoise is about 1% of one core). Q29 only covers a missing library,
  so in v1 the watchdog only logs this case and doesn't switch.
- **Old CPUs** (no AVX2): RNNoise has a generic path. Tract picks SIMD at run time. Both are hand-tested on the
  oldest available PC.

---

## Hotkeys in WPF

- **RegisterHotKey on a hidden window.**
  - The App creates a message-only window (`HwndSource` with `HWND_MESSAGE`) at start-up, separate from
    `MainWindow`. Hotkeys keep working while the main window is hidden, closed to the tray, or not yet created
    (start with Windows).
  - Each chord gets an id. `RegisterHotKey(hwnd, id, mods | MOD_NOREPEAT, vk)`. `WM_HOTKEY` arrives on the UI thread
    and is handed to `HotkeyService`.
  - The id-to-owner table lives in Core.
- **"Taken by another app".**
  - `RegisterHotKey` returns false, and `Marshal.GetLastPInvokeError()` is 1409 (`ERROR_HOTKEY_ALREADY_REGISTERED`).
    Other errors (reserved keys such as F12, some Win combos) give the same user message.
  - The dialog probes a chord by registering it with a spare id and unregistering it at once. Qound's own keys are
    checked first in Core, so the user sees "used by \<Clip>" rather than "another app".
- **When a low-level keyboard hook (`WH_KEYBOARD_LL`) is needed.** Only as a fallback, behind the same
  `IHotkeyRegistrar`, if hand tests show either of these:
  - a reference game (Valorant) doesn't deliver `WM_HOTKEY` while focused, or
  - a key the owner wants can't be registered at all.

  Costs to keep in mind before switching it on:
  - The hook procedure must return within Windows' timeout (about 1 s at most, often 300 ms), or Windows silently
    removes it. So it runs on its own thread with a message loop, and only posts.
  - A non-elevated Qound gets no keys while an elevated window is focused (UIPI).
  - It sees every keystroke. It must look only at the registered chords, and never log or store keys (privacy).
  - Some anti-cheat tools flag global hooks. RegisterHotKey stays the default for that reason.

---

## Tray

**Choice: H.NotifyIcon.Wpf** (MIT, free, maintained, built for WPF and .NET 8+).

**Why.**
- It lets the tray menu be a real WPF `ContextMenu`, so frame 19 can use Qound's own menu style and colour tokens.
- It supports dark menus on Windows 11 and per-monitor DPI icons.
- It needs no WinForms dependency.

**Alternatives considered.**
- WinForms `NotifyIcon` (built into .NET, MIT). It needs `UseWindowsForms` and gives a native menu that can't match
  the design well. This is the fallback if H.NotifyIcon ever breaks, behind `TrayIconHost`.
- Hardcodet.NotifyIcon.Wpf, its older parent: its licence history (CPOL) is less clear. Avoid.

**Rule.** Qound never calls tray balloon or notification APIs, so the tray can't show anything over a full-screen
game (CLAUDE rule 5).

---

## Dependency and order check

The given order 3 → 11 is mostly right. Three changes are recommended:

1. **Add 3b before 4.** The Library screen needs clip ids, the press-again rule and playback position. Devices and
   noise cancellation need the fixed 48 kHz rate. Doing it once, early, avoids reworking `ClipPlayer` three times.
2. **Start the native spikes (8a, 9a) now.** They don't depend on any UI, and they are the biggest unknowns.
   DeepFilterNet in particular decides whether v1 has High quality (Q30: if it fails, v1 ships without it).
3. **Split piece 11.** General, Audio, Library and About can follow 4 and 6. Mic and Hotkeys must wait for 5, 8
   and 9.

**What can run in parallel** (separate branches, no shared files):
- **From now:** 3 (library), 6a `devices-core`, 8a and 9a (native CI).
- **After 3:** 3b, and 5a `hotkeys-core`.
- **After 4:** 5b `hotkeys-app`, 6b `devices-dialog`, 10 (tray and lifecycle), 11a.
- **After 6:** 7. Then 8b, then 9b and the noise test. Then 11b.

**Critical path:** 3 → 3b → 4 → 6b → 7 → 8b → 9b → 11b.

**Not in pieces 3 to 11, but needed for v1** (Q35):
- The setup wizard (frames 2 to 6) and the VB-CABLE download.
- The update check and banner.
- Logs (`logs\`, rolling 7 days) and the crash message "Qound closed unexpectedly. Open logs".
- The uninstaller (frames 26 to 28).

Logging is needed earlier than the rest: piece 4 should add a minimal file logger, because native, hotkey and device
failures must be written somewhere.

---

## Spec gaps and questions

Each question has my recommended answer. **All 40 were answered by the owner on 2026-12-15**: the last column holds
each decision, and [Decisions](#decisions) lists the ones that differ from my recommendation. The in-repo docs are
updated, and so are their online originals. "Blocks" names the
first piece that needed the answer.

| #   | Question                                                                                                                                                                                                          | Recommended answer                                                                                                                                                                                                                                                  | Blocks    | Decision (2026-12-15) |
| --- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------- | --- |
| Q1  | The brief's Privacy row says "the only network call is the update check", but the brief's Virtual mic row, CLAUDE rule 7 and the behaviour spec also allow the VB-CABLE download. Which is right?                 | Both calls are allowed (the specific Virtual mic decision is the newer one). Fix the brief's Privacy row and its in-repo copy.                                                                                                                                      | Docs only | Accepted. Brief Privacy row fixed. |
| Q2  | The brief says "detect VoiceMeeter or Virtual Audio Cable if present", but CLAUDE rule 3 and the Done screen only name CABLE Output. What does Qound show when the user picks VoiceMeeter or Virtual Audio Cable? | Show that device's real Windows names (for example "VoiceMeeter Output"). VB-CABLE stays the default and the only one setup downloads.                                                                                                                              | 6         | Accepted as recommended. |
| Q3  | Exact match for CABLE Input: only the friendly name "CABLE Input (VB-Audio Virtual Cable)", or also the interface name "VB-Audio Virtual Cable" when the user renamed the endpoint?                               | Match both, never "CABLE In 16ch" or "CABLE-A/B Input".                                                                                                                                                                                                             | 6         | Accepted as recommended. |
| Q4  | Does the Others slider scale only clips, or clips plus Mic Voice?                                                                                                                                                 | Clips only. Mic Voice has its own Volume. Otherwise lowering clips also makes the user quiet.                                                                                                                                                                       | 7         | Personal and Others scale clips only. Mic Voice has its own Volume. Each clip also has its own volume. |
| Q5  | "Device unplugged" says fall back to the Windows default, but "Virtual mic missing" says play to the Speaker only. Which applies to the Virtual Mic?                                                              | Fallback applies to Speaker and Mic. The Virtual Mic never falls back to the Windows default (that would be the speakers); it goes to Speaker only plus "Virtual mic not found".                                                                                    | 6         | Accepted as recommended. |
| Q6  | When the Speaker is "Windows default" and the user changes the Windows default, does Qound follow?                                                                                                                | Yes.                                                                                                                                                                                                                                                                | 6         | Accepted as recommended. |
| Q7  | Can the user pick CABLE Input as the Speaker, or the same device for both?                                                                                                                                        | Hide the chosen Virtual Mic from the Speaker list.                                                                                                                                                                                                                  | 6         | Accepted as recommended. |
| Q8  | The Defaults table says Mic Voice and Noise cancellation change "from the tray", but the tray section lists only Open Qound, Stop all, Hotkeys on/off and Quit.                                                   | Follow the tray section (4 items) for v1 and fix the Defaults table. Or name the extra items if you want them.                                                                                                                                                      | 10        | Changed after checking the canvas: follow frame 19, 5 items (Open Qound, Stop all sounds, Pause hotkeys, Noise cancellation, Quit). Spec, brief and Defaults table fixed. |
| Q9  | The Defaults table says noise cancellation changes on the Mixer, but the Mixer section only lists the sliders. Does frame 15 show a noise cancellation control?                                                   | Build what frame 15 shows. If nothing, fix the Defaults table.                                                                                                                                                                                                      | 7         | Accepted. Frame 15 has a Noise cancellation row, so it is on the Mixer. Spec and brief fixed. |
| Q10 | The spec's Test mentions "plus the live Mic meter", but DESIGN says meters show only while Test runs, under Personal and Others. Is the Mic meter always live, or only during Test?                               | Only during Test, beside Mic Voice.                                                                                                                                                                                                                                 | 7         | Accepted as recommended. |
| Q11 | Wording when a chosen key is already one of the global keys. The spec only covers "\<key> used by \<Clip>."                                                                                                       | "\<key> used by Stop all sounds. Use another key." (and "Turn hotkeys off and on", "Open Qound") using the spec's own action names.                                                                                                                                 | 5         | Accepted as recommended. |
| Q12 | When hotkeys are turned off, do Stop all and Open Qound still work?                                                                                                                                               | Yes. Only clip hotkeys turn off; the toggle key always works.                                                                                                                                                                                                       | 5         | Accepted as recommended. |
| Q13 | A saved clip key is taken by another app when Qound starts. What happens?                                                                                                                                         | Keep it saved, show the key chip in the error colour, and show "\<key> is used by another app. Use another key." once in the message bar.                                                                                                                           | 5         | Accepted as recommended. |
| Q14 | Clip hotkeys are saved in `library.json`, in the key-chip format ("Ctrl+Num1", "Scroll Lock", "Pause"). OK?                                                                                                       | Yes.                                                                                                                                                                                                                                                                | 3         | Accepted as recommended. |
| Q15 | What if `library.json` is damaged? The spec only covers settings.                                                                                                                                                 | Same as settings: rename to `library.bad.json` and rebuild the list from the files in `Sounds` (names from file names, no hotkeys), with the new message "Your library was rebuilt because its file was damaged." The wording needs your OK.                        | 3         | Accepted, wording approved: "Your library was rebuilt because its file was damaged." |
| Q16 | Duplicates: the spec says the same content is added as "Name (2)". What about the same name with different content?                                                                                               | Any name clash gets "(2)", "(3)". No content comparison needed.                                                                                                                                                                                                     | 3         | Accepted as recommended. |
| Q17 | Rename: can two clips share a name? Does renaming also rename Qound's copy on disk?                                                                                                                               | Names may repeat (ids tell clips apart). The file on disk keeps its name.                                                                                                                                                                                           | 3         | Accepted as recommended. |
| Q18 | Dropping a folder: are subfolders included?                                                                                                                                                                       | Yes, recursively, in path order.                                                                                                                                                                                                                                    | 3         | Accepted as recommended. |
| Q19 | Singular forms for "2 files skipped (not a supported sound)" and "6 sounds added".                                                                                                                                | "1 file skipped (not a supported sound)", "1 sound added".                                                                                                                                                                                                          | 3         | Accepted as recommended. |
| Q20 | The wording of the "over 10 minutes" note on a tile.                                                                                                                                                              | "Over 10 minutes".                                                                                                                                                                                                                                                  | 4         | Accepted as recommended. |
| Q21 | Is the "can't be played" badge saved, or only in memory?                                                                                                                                                          | Memory only. It is checked again at the next play.                                                                                                                                                                                                                  | 3         | Accepted as recommended. |
| Q22 | Message bar: how long do messages stay, and can there be several?                                                                                                                                                 | One at a time, the newest replaces the old. Info hides after 6 s. Errors stay until closed.                                                                                                                                                                         | 4         | Accepted as recommended. |
| Q23 | Now playing bar says "to you + your mic". What when there is no virtual mic?                                                                                                                                      | "to you".                                                                                                                                                                                                                                                           | 4         | Accepted as recommended. |
| Q24 | DESIGN says window size and position are remembered, but this isn't in the Defaults table or settings. Add it to `settings.json`?                                                                                 | Yes, as `windowBounds`.                                                                                                                                                                                                                                             | 4         | Accepted as recommended. |
| Q25 | "Saved the moment the user changes it" while dragging a slider means hundreds of writes.                                                                                                                          | Apply at once, save 300 ms after the last change and on exit.                                                                                                                                                                                                       | 7         | Accepted as recommended. |
| Q26 | First-close "Quit instead": does it mark the dialog as shown, and turn Close to tray off?                                                                                                                         | Yes to both, so the next X quits without asking.                                                                                                                                                                                                                    | 10        | Changed after checking the canvas: frame 18 has a "Don't show this again" checkbox, and the dialog shows on every close until it is ticked. Ticked with Quit instead also turns Close to tray off. |
| Q27 | Open Qound hotkey or a second launch while a game is full screen: show the window?                                                                                                                                | Yes. It's an explicit user action. Nothing triggered by the background ever shows a window.                                                                                                                                                                         | 10        | Accepted as recommended. |
| Q28 | "The tray icon shows Hotkeys off" needs a second tray icon that isn't in the Asset Pack.                                                                                                                          | Add a dimmed tray icon to the Asset Pack, plus the tooltip "Qound · Hotkeys off". Until then, tooltip only.                                                                                                                                                         | 10        | The dimmed tray icon is already in the Asset Pack. Use it plus the tooltip. |
| Q29 | `rnnoise.dll` or the DeepFilterNet files are missing or fail to load. What happens?                                                                                                                               | Standard missing: run as Off, show "NC Off" in the status card, mark Standard unavailable. High quality missing: switch to Standard with a new message "High quality noise cancellation isn't available, so Qound switched to Standard." The wording needs your OK. | 8         | Changed: Standard down uses High quality, High quality down uses Standard, both down use NC Off. Message "<level that failed> is down, changed to <level now used>." If Standard is down and High quality is too slow, the CPU fallback ends at NC Off. |
| Q30 | If the DeepFilterNet spike fails (can't build for free, too slow or too big), may v1 ship with Standard only?                                                                                                     | Yes. Hide High quality until it works, and note it in the brief.                                                                                                                                                                                                    | 9         | Accepted: if DeepFilterNet can't be built, v1 ships without it and the High quality option is greyed out (not hidden). |
| Q31 | After the CPU fallback, is Standard saved, or only used until restart?                                                                                                                                            | Saved. The user can pick High quality again.                                                                                                                                                                                                                        | 9         | Accepted as recommended. |
| Q32 | The 5-second test plays back where? Speaker only, or also CABLE Input?                                                                                                                                            | Speaker only. It's for the user to judge.                                                                                                                                                                                                                           | 9         | Accepted as recommended. |
| Q33 | The test chime (Mixer Test, setup step 2): a shipped sound file, or generated?                                                                                                                                    | Generated in code, 2 seconds. No file and no licence.                                                                                                                                                                                                               | 7         | Accepted as recommended. |
| Q34 | The spec says Start with Windows defaults on "(installer checkbox)", but frame 1 is a one-click Velopack installer with no options.                                                                               | On by default, set at first run, changed in Settings > General. Fix the spec.                                                                                                                                                                                       | 10        | Accepted. Spec and brief fixed. |
| Q35 | Setup wizard, VB-CABLE download, update check, logs, crash message and uninstall aren't in pieces 3 to 11. Are they Step 4? Until then, what do the "Set up", "Fix" and "Run setup again" buttons do?             | Step 4. Hide those buttons until the wizard exists. Add a minimal file logger in piece 4.                                                                                                                                                                           | 4         | Accepted as recommended. |
| Q36 | DESIGN.md names the variable font `PlusJakartaSans[wght].ttf`, but the app ships static cuts because WPF can't use variable weights.                                                                              | Update DESIGN.md (both copies).                                                                                                                                                                                                                                     | Docs only | Accepted. DESIGN.md fixed. |
| Q37 | No output device at all (or none can be opened). The spec has no message.                                                                                                                                         | The app opens, clips don't play, and the new message "No speaker found. Plug one in or check Windows sound settings." shows. The wording needs your OK.                                                                                                             | 6         | Accepted, wording approved: "No speaker found. Plug one in or check Windows sound settings." |
| Q38 | Windows microphone access is off, or no mic exists. The spec has no message.                                                                                                                                      | Mic Voice and Test are disabled, with the new message "Qound can't use your mic. Turn on microphone access in Windows settings." The wording needs your OK.                                                                                                         | 7         | Changed wording: "Mic cannot be accessed. Turn on microphone access in Windows settings." |
| Q39 | A settings or library save fails (disk full, folder locked). The spec has no message.                                                                                                                             | The new message "Couldn't save your changes. Check that the disk isn't full." The wording needs your OK.                                                                                                                                                            | 4         | Changed wording: "Changes not saved. Check your storage remaining." |
| Q40 | Delay limits for the voice path (Off 60, Standard 75, High quality 120 ms within Qound). Are these acceptable?                                                                                                    | Yes, as merge gates for 7, 8 and 9.                                                                                                                                                                                                                                 | 7         | Accepted for v1. Revisit with tighter limits after the first release. |

---

## Rules check

| Rule (CLAUDE.md) | How this plan keeps it |
|---|---|
| 1. Zero cost | Every package is MIT, BSD, ISC or Apache: CommunityToolkit.Mvvm, H.NotifyIcon.Wpf, Lucide icons, RNNoise, DeepFilterNet and its crates, and `FakeTimeProvider` (tests). Builds use free GitHub Actions minutes and caches, `clang-cl` and Rust. No paid SDK, service, certificate or crash reporting. |
| 2. No own audio driver | Only VB-CABLE (or another installed cable, Q2). Nothing bundled or downloaded in pieces 3 to 11. |
| 3. Device names | Devices are shown with their real Windows names. Exact "CABLE Input" lookup, "CABLE Output" named for other apps. Nothing is renamed. |
| 4. App-agnostic | No code path, name check or setup step for Discord, Valorant or any app. Reference apps are used only in hand tests. |
| 5. No overlay | No toasts, balloons or topmost windows anywhere. Messages only inside the Qound window. Background events never show or activate a window. Hotkeys work while hidden and in full screen. |
| 6. Clips play once; sounds copied | `ClipPlayer` keeps "play once" (the press-again rule restarts, stops or overlaps, and never loops). Imports always copy into `Sounds` and never open the original for writing. |
| 7. Network only for updates and VB-CABLE | No network code in pieces 3 to 11. Native sources and models are fetched only by CI at build time, and DLLs ship inside the installer. |
| 8. Mic privacy | Mic audio exists only in in-memory buffers that are overwritten as they go. The 5-second test uses one in-memory array, cleared after playback, and a test asserts no files are written. Logs hold numbers, never audio or keystrokes. The latency harness is test-only and memory-only. |
