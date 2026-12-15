# Qound behaviour spec

> In-repo copy of the [Qound behaviour spec](https://claude.ai/artifact/G1Tca4EKVGqmDdvKcTW1WD) (Claude Doc), taken on 2026-12-15. If this file and the online doc ever differ, ask the owner which one is current.
>
> Updated 2026-12-15 with the owner's answers to Q1 to Q40 in [core-build-plan.md](core-build-plan.md#decisions). The online doc has the same changes.

What Qound does on every screen and in every edge case, with the exact wording users see. Read it with the [brief](brief.md) (decisions), the [app flow](app-flow.md) and [design canvas](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) (screens) and the [UI spec](../DESIGN.md) (visuals). Frame numbers refer to the canvas.

## Defaults

Values on a fresh install. Every one is saved to settings.json as soon as the user changes it. A slider is saved 300 ms after it stops moving, and anything not yet saved is saved when Qound quits.

| Setting | Default | Where it changes |
| --- | --- | --- |
| Personal (what you hear) | 100% | Mixer |
| Others (what listeners hear) | 100% | Mixer |
| Mic Voice | On | Mixer |
| Mic Voice volume | 100% | Mixer |
| Clip volume | 100% each | Clip right-click menu |
| Noise cancellation | Standard | Setup step 3, Mixer, Settings > Mic, tray menu |
| Noise strength | 70% | Setup step 3, Settings > Mic |
| Pressing a clip that is playing | Restart it | Settings > Audio |
| Hotkeys | On | Library header, Settings > Hotkeys, tray menu (Pause hotkeys) |
| Stop all sounds | Pause | Settings > Hotkeys |
| Turn hotkeys off and on | Scroll Lock | Settings > Hotkeys |
| Open Qound | Ctrl + Alt + Q | Settings > Hotkeys |
| Clip hotkeys | None | Clip right-click menu |
| Start with Windows | On (set when Qound first runs; the installer has no options) | Settings > General |
| Close to tray | On | Settings > General, first-close dialog |
| First-close dialog | Shown on close until "Don't show this again" is ticked | First-close dialog |
| Window size and position | 1120 x 700, centred | Remembered when the window is moved or resized |
| Check for updates | On | Settings > General |
| Speaker | Windows default playback device | Setup step 2, Change devices |
| Mic | Windows default recording device | Setup step 2, Change devices |
| Virtual Mic | CABLE Input when found | Setup step 2, Change devices |

## First run and setup

Setup opens on the first launch and from Settings > General > Run setup again. Skip for now closes it and opens the Library; until a virtual mic is set, the sidebar status card reads "No virtual mic" with a Set up button.

1. **Welcome (frame 2).** Start setup or Skip for now.
2. **Virtual mic (frame 3).** Qound looks for VB-CABLE ("CABLE Input" and "CABLE Output"), then VoiceMeeter and Virtual Audio Cable.
   - **Found:** the step shows a check and the device name, and Next is enabled.
   - **Not found:** "Get VB-CABLE (free)" downloads the official installer from vb-audio.com, shows progress, then runs it. Windows asks for admin permission. Nothing downloads without this click.
   - **I already have one:** lists every virtual device found so the user picks one.
   - **Restart needed:** if the driver asks for a restart, Qound shows "Restart Windows to finish setting up the virtual mic" with Restart now and Later. After the restart, Qound reopens setup at this step.
3. **Devices (frame 4).** Speaker, Mic and Virtual Mic dropdowns, filled with Windows defaults. Play test sound plays a 2-second chime to the speaker and into the virtual mic; level meters confirm both. "Heard on both" appears when both meters moved.
4. **Noise (frame 5).** Off, Standard (selected) or High quality, the strength slider, and "Record 5 s and listen", which records the real mic and plays it back with the chosen setting.
5. **Ready (frame 6).** Names the mic to pick in other apps: CABLE Output (VB-Audio Virtual Cable). Open my library ends setup.

The wizard remembers the step it was on if closed midway. No step is app-specific.

## Library

- **Adding clips.** Add sounds, drag and drop onto the window, or drop a folder; a dropped folder includes its subfolders, taken in path order. Accepted: MP3, WAV, OGG and FLAC. Each file is **copied** into `%AppData%\Qound\Sounds`; the original is never moved or changed. Clip name = file name without extension.
- **Added and skipped files.** After the import, a status note says "6 sounds added" ("1 sound added" for one). Unsupported or unreadable files are not added; the same note lists them: "2 files skipped (not a supported sound)" ("1 file skipped (not a supported sound)" for one) with a Show list link.
- **Duplicates.** Any clip whose name is already taken, whatever its content, is added again as "Name (2)", then "Name (3)"; Qound does not block it and does not compare file contents.
- **Long clips.** Anything is allowed. Clips over 10 minutes show the note "Over 10 minutes" in the tile's details, nothing more.
- **Search.** Filters tiles by name as the user types, case-insensitive; Esc clears it. No results shows "No clips match \<text>".
- **Tile actions (right-click menu).** Play, Set hotkey, Rename, Clip volume (0 to 150%), Show in folder, Remove.
- **Rename.** Inline; empty names are refused and the old name comes back. Two clips may share a name. Renaming changes only the name shown; Qound's copy in `Sounds` keeps its file name.
- **Clip volume.** Each clip has its own volume, 0 to 150%, applied on top of Personal and Others.
- **Remove.** Asks once: "Remove \<clip>? This deletes Qound's copy, not your original file." Removing also frees its hotkey.
- **Reorder.** Drag a tile; the order is saved at once.
- **Missing file.** If a copied file was deleted outside Qound, the tile shows a warning badge and playing it shows "File missing. Remove it or add it again."
- **Damaged file.** A clip that can't be decoded gets a warning badge. The badge is not saved: Qound checks the file again the next time it is played.
- **Empty library (frame 7).** Shows the drop area and Add sounds button.
- **Library file.** `library.json` keeps the clips in tile order, each with its name, its copy's file name, its volume and its hotkey (written as on the key chip, for example "Ctrl+Num1"). If the file is damaged, Qound keeps it as `library.bad.json`, rebuilds the list from the files in `Sounds` (names from the file names, no hotkeys, volume 100%) and shows "Your library was rebuilt because its file was damaged."

## Playback and hotkeys

- **Play once.** A click on a tile or its hotkey plays the clip once to both outputs: Speaker at Personal volume and Virtual Mic at Others volume, each times the clip volume. It stops when it ends. There is no loop. Personal and Others scale clips only; they never change the Mic Voice.
- **Playing state.** The tile shows a progress bar and the amber outline while it plays. The now playing bar says "to you + your mic", or "to you" when there is no virtual mic.
- **Pressing a clip that is playing.** Follows the setting "When a playing clip is pressed again": Restart it (default), Stop it, or Play another copy on top.
- **Several clips.** Clips don't stack: pressing another clip stops the one that is playing, then plays the new one. A missing or damaged file stops nothing. Stop all still stops everything. Decided 2026-12-15 after the owner's hand test.
- **Stop all.** The Stop all button or its hotkey (default Pause) stops every clip at once.
- **Mic Voice.** The user's real mic is mixed into the Virtual Mic under the clips when Mic Voice is on, at its own Volume slider level; the Others slider does not change it. Off sends only clips. The user does not hear their own voice on the Speaker.
- **Setting a hotkey (frame 12).** The dialog waits for a key or a combo. A free combo shows no message; Save keeps it.
  - Taken by another clip: small inline error under the field, "\<key> used by \<Clip>. Use another key." Save stays disabled.
  - Taken by one of Qound's global keys: "\<key> used by Stop all sounds. Use another key." (or "Turn hotkeys off and on", "Open Qound"). Save stays disabled.
  - Taken by Windows or another app (registration fails): "\<key> is used by another app. Use another key."
  - Esc cancels; Backspace clears the hotkey.
- **Saved key taken at start.** If another app has taken a saved clip hotkey when Qound starts, Qound keeps the key saved, shows its key chip in the error colour and shows "\<key> is used by another app. Use another key." once.
- **Global hotkeys.** Hotkeys work while Qound is hidden in the tray and while a game or app is full screen.
- **Toggle hotkeys.** Scroll Lock (default) turns all clip hotkeys off or on. Stop all, Open Qound and the toggle key itself keep working. While clip hotkeys are off, the sidebar shows "Hotkeys off" and the tray shows the dimmed tray icon with the tooltip "Qound · Hotkeys off".
- **Full screen.** No overlay or toast appears at all when any app is full screen. Hotkeys still work. Only a direct user action brings the window up (the Open Qound hotkey, the tray, or starting Qound again); nothing that happens in the background does.

## Mixer, devices and noise cancellation

- **Mixer page (frame 15).** Personal (what you hear) and Others (what listeners hear) scale clips only. Mic Voice on or off, with its own Volume (voice level). Noise cancellation (Off, Standard or High quality). The note "Clip volume can be adjusted through right-click menu." Then Change devices and Test. Changes apply at once, even mid-clip, and are saved.
- **Change devices (frame 16).** Compact dialog with Speaker, Mic and Virtual Mic. Save switches devices without restarting Qound; a clip that is playing continues on the new device.
  - Every device shows its real Windows name. The device chosen as Virtual Mic is not offered in the Speaker list.
  - Speaker or Mic set to "Windows default" follows the Windows default when the user changes it in Windows.
  - Virtual Mic: Qound picks CABLE Input by its exact VB-CABLE name, "CABLE Input (VB-Audio Virtual Cable)", and still finds it if the user renamed it in Windows. It never picks other VB-Audio devices such as "CABLE In 16ch" or "CABLE-A Input". If VB-CABLE isn't there, VoiceMeeter or Virtual Audio Cable is used and shown with its own real names (for example "VoiceMeeter Output" as the mic to pick in other apps).
- **Test (frame 17).** Plays a 2-second test chime once and shows striped horizontal meters, green to yellow to red with a peak mark, under Personal and Others, plus a Mic meter beside Mic Voice. All meters show only while Test runs.
- **Device unplugged.** If the Speaker or Mic is unplugged, Qound switches it to the Windows default and shows "\<device> disconnected. Using \<default> for now." When the device returns, Qound goes back to it. The Virtual Mic never falls back to the Windows default (see Virtual mic missing).
- **Virtual mic missing.** If CABLE Input disappears, clips keep playing to the Speaker only and the sidebar status card shows "Virtual mic not found" with a Fix button that opens setup at the virtual mic step.
- **No speaker.** If there is no output device or none can be opened, Qound still opens, clips don't play, and it shows "No speaker found. Plug one in or check Windows sound settings."
- **Mic access.** If there is no mic or Windows microphone access is off, Mic Voice and the 5-second test are turned off and Qound shows "Mic cannot be accessed. Turn on microphone access in Windows settings."
- **Noise cancellation.** Applies only to the real mic voice, never to clips.
  - Off, Standard (RNNoise, about 10 ms) or High quality (DeepFilterNet, about 40 ms). High quality shows "Adds about 40 ms of delay to your voice."
  - Strength slider 0 to 100% mixes processed and original voice.
  - Test records 5 seconds, keeps it in memory only, and plays it back once on the Speaker only (never into the Virtual Mic) with the current setting.
  - **CPU fallback:** if High quality cannot keep up (audio buffer runs late for 2 seconds), Qound switches to Standard, saves that choice, and shows "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard." The user can pick High quality again.
  - **A level is down** (its library is missing or won't load): Standard down switches to High quality; High quality down switches to Standard; both down switches to NC Off. Qound shows "\<level that failed> is down, changed to \<level now used>." For example "Standard is down, changed to High quality." A level that is down is greyed out.
  - **Standard down and High quality too slow:** the CPU fallback can't go to Standard, so it ends at NC Off, with "High quality is down, changed to NC Off."
  - **High quality not in this version:** if DeepFilterNet can't be built for v1, v1 ships without it and the High quality option is greyed out.

## Window, tray, updates and data

- **Closing the window.** With close to tray on, X hides the window and Qound keeps running.
  - **First close (frame 18):** dialog "Qound is still running" with "Qound is in the tray icon on the taskbar, running in the background.", a "Don't show this again" checkbox, and the buttons Quit instead and Got it. Got it keeps Qound in the tray. Quit instead exits fully, stopping all audio and hotkeys. The dialog shows on every close until "Don't show this again" is ticked. Ticked with Got it, later closes go to the tray without asking. Ticked with Quit instead, Close to tray is turned off, so later closes quit without asking.
  - With close to tray off, X exits fully.
- **Tray (frame 19).** Left-click opens the window. Right-click menu: Open Qound, Stop all sounds, Pause hotkeys (turns clip hotkeys off and on), Noise cancellation: \<level> (Off, Standard or High quality), Quit. Qound never shows tray balloons or notifications.
- **Single instance.** Starting Qound while it runs brings the existing window to the front, even while an app is full screen.
- **Start with Windows.** On by default, set when Qound first runs (the installer has no options). Starts hidden in the tray.
- **Open Qound hotkey.** Ctrl+Alt+Q shows and focuses the window.
- **Updates.** Checks GitHub Releases once a day when on. A new version shows a small banner in Settings and a dot on the tray icon; the user picks Update now (Velopack, restarts Qound) or Later. Nothing installs without that click.
- **Data.** Everything lives in `%AppData%\Qound`: `settings.json`, `library.json`, `Sounds\`, `logs\` (rolling, 7 days). Writes are atomic (write a temp file, then replace) so a crash never corrupts them. If a save fails (disk full, folder locked), the change is not kept and Qound shows "Changes not saved. Check your storage remaining."
- **Network.** The update check and the VB-CABLE download are the only network use. No telemetry, no accounts.

## Uninstall

- Started from Windows Settings > Apps or from Settings > General > Uninstall Qound in the app (frames 26 to 28).
- **Keep my sounds** (ticked by default) keeps `%AppData%\Qound\Sounds` and `library.json`, so a reinstall finds the library again. Unticked removes all of `%AppData%\Qound`.
- **Also remove VB-CABLE** (unticked by default) runs the VB-CABLE uninstaller after Qound is removed; Windows asks for admin permission. The note says other apps may use it too.
- Qound quits, removes its Start with Windows entry and its hotkeys, then uninstalls.
- The last screen confirms what was removed and what was kept.

## Errors and edge cases

Messages appear inside the Qound window as a small bar at the top of the page, never as a popup over other apps, and never while an app is full screen. One message shows at a time and a new one replaces it. Information hides after 6 seconds; errors stay until the user closes them.

| Situation | What Qound does | Message |
| --- | --- | --- |
| VB-CABLE download fails | Keeps the setup step open with Try again | "Couldn't download VB-CABLE. Check your connection and try again." |
| User declines admin prompt | Stays on the virtual mic step | "VB-CABLE wasn't installed. Qound needs it to send clips to other apps." |
| Clip can't be decoded | Doesn't play; tile gets a warning badge | "\<Clip> can't be played. The file may be damaged." |
| Clip file missing | Doesn't play | "File missing. Remove it or add it again." |
| Device unplugged (Speaker or Mic) | Falls back to Windows default | "\<device> disconnected. Using \<default> for now." |
| Virtual mic missing | Plays to Speaker only | "Virtual mic not found" (status card, Fix button) |
| No speaker | Opens; clips don't play | "No speaker found. Plug one in or check Windows sound settings." |
| Mic cannot be accessed (no mic, or Windows microphone access off) | Turns Mic Voice and the 5-second test off | "Mic cannot be accessed. Turn on microphone access in Windows settings." |
| Hotkey taken by a clip | Save disabled | "\<key> used by \<Clip>. Use another key." |
| Hotkey taken by a global key | Save disabled | "\<key> used by Stop all sounds. Use another key." (or "Turn hotkeys off and on", "Open Qound") |
| Hotkey taken by another app | Save disabled | "\<key> is used by another app. Use another key." |
| Saved hotkey taken by another app at start | Keeps it; key chip in the error colour | "\<key> is used by another app. Use another key." |
| High quality NC too heavy | Switches to Standard and saves it; if Standard is down, to NC Off | "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard." (if Standard is down: "High quality is down, changed to NC Off.") |
| A noise cancellation level is down (library missing or won't load) | Standard → High quality, High quality → Standard, both → NC Off; the level that is down is greyed out | "\<level that failed> is down, changed to \<level now used>." |
| Disk full on import | Stops import, keeps what was copied | "Not enough space to copy \<file>." |
| Settings file damaged | Renames it to `settings.bad.json`, loads defaults | "Settings were reset because the file was damaged." |
| Library file damaged | Keeps it as `library.bad.json`, rebuilds the list from the files in `Sounds` | "Your library was rebuilt because its file was damaged." |
| A save fails (disk full, folder locked) | The change is not kept | "Changes not saved. Check your storage remaining." |
| Update check fails | Silent; tries again next day | none |
| Unexpected crash | Writes the error to `logs\`, restarts nothing | Next launch: "Qound closed unexpectedly. Open logs" |
