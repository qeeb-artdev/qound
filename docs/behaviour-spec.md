# Qound behaviour spec

> In-repo copy of the [Qound behaviour spec](https://claude.ai/artifact/G1Tca4EKVGqmDdvKcTW1WD) (Claude Doc), taken on 2026-12-15. If this file and the online doc ever differ, ask the owner which one is current.

What Qound does on every screen and in every edge case, with the exact wording users see. Read it with the [brief](brief.md) (decisions), the [app flow](app-flow.md) and [design canvas](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) (screens) and the [UI spec](../DESIGN.md) (visuals). Frame numbers refer to the canvas.

## Defaults

Values on a fresh install. Every one is saved to settings.json the moment the user changes it.

| Setting | Default | Where it changes |
| --- | --- | --- |
| Personal (what you hear) | 100% | Mixer |
| Others (what listeners hear) | 100% | Mixer |
| Mic Voice | On | Mixer, tray menu |
| Mic Voice volume | 100% | Mixer |
| Clip volume | 100% each | Clip right-click menu |
| Noise cancellation | Standard | Setup step 3, Mixer, Settings > Mic, tray |
| Noise strength | 70% | Setup step 3, Settings > Mic |
| Pressing a clip that is playing | Restart it | Settings > Audio |
| Hotkeys | On | Library header, Settings > Hotkeys, tray |
| Stop all sounds | Pause | Settings > Hotkeys |
| Turn hotkeys off and on | Scroll Lock | Settings > Hotkeys |
| Open Qound | Ctrl + Alt + Q | Settings > Hotkeys |
| Clip hotkeys | None | Clip right-click menu |
| Start with Windows | On (installer checkbox) | Installer, Settings > General |
| Close to tray | On | Settings > General, first-close dialog |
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

- **Adding clips.** Add sound, drag and drop onto the window, or drop a folder. Accepted: MP3, WAV, OGG and FLAC. Each file is **copied** into `%AppData%\Qound\Sounds`; the original is never moved or changed. Clip name = file name without extension.
- **Skipped files.** Unsupported or unreadable files are not added. After the import, one message lists them: "2 files skipped (not a supported sound)" with a Show list link.
- **Duplicates.** A file with the same content as an existing clip is added again as "Name (2)"; Qound does not block it.
- **Long clips.** Anything is allowed. Clips over 10 minutes show a small note in the tile's details, nothing more.
- **Search.** Filters tiles by name as the user types, case-insensitive; Esc clears it. No results shows "No clips match \<text>".
- **Tile actions (right-click menu).** Play, Set hotkey, Rename, Clip volume (0 to 150%), Show in folder, Remove.
- **Rename.** Inline; empty names are refused and the old name comes back.
- **Remove.** Asks once: "Remove \<clip>? This deletes Qound's copy, not your original file." Removing also frees its hotkey.
- **Reorder.** Drag a tile; the order is saved at once.
- **Missing file.** If a copied file was deleted outside Qound, the tile shows a warning badge and playing it shows "File missing. Remove it or add it again."
- **Empty library (frame 7).** Shows the drop area and Add sound button.

## Playback and hotkeys

- **Play once.** A click on a tile or its hotkey plays the clip once to both outputs: Speaker at Personal volume and Virtual Mic at Others volume, each times the clip volume. It stops when it ends. There is no loop.
- **Playing state.** The tile shows a progress bar and the amber outline while it plays.
- **Pressing a clip that is playing.** Follows the setting "When a playing clip is pressed again": Restart it (default), Stop it, or Play another copy on top.
- **Several clips.** Different clips can play together and are mixed.
- **Stop all.** The Stop all button or its hotkey (default Pause) stops every clip at once.
- **Mic Voice.** The user's real mic is mixed into the Virtual Mic under the clips when Mic Voice is on, at the Volume slider level. Off sends only clips.
- **Setting a hotkey (frame 12).** The dialog waits for a key or a combo. A free combo shows no message; Save keeps it.
  - Taken by another clip: small inline error under the field, "\<key> used by \<Clip>. Use another key." Save stays disabled.
  - Taken by Windows or another app (registration fails): "\<key> is used by another app. Use another key."
  - Esc cancels; Backspace clears the hotkey.
- **Global hotkeys.** Hotkeys work while Qound is hidden in the tray and while a game or app is full screen.
- **Toggle hotkeys.** Scroll Lock (default) turns all clip hotkeys off or on. The tray icon and sidebar show "Hotkeys off" while they are off.
- **Full screen.** No overlay or toast appears at all when any app is full screen. Hotkeys still work.

## Mixer, devices and noise cancellation

- **Sliders (frame 15).** Personal (what you hear), Others (what listeners hear), Mic Voice on or off, Volume (voice level). Changes apply at once, even mid-clip, and are saved.
- **Change devices (frame 16).** Compact dialog with Speaker, Mic and Virtual Mic. Save switches devices without restarting Qound; a clip that is playing continues on the new device.
- **Test (frame 17).** Plays a test chime once and shows striped horizontal meters, green to yellow to red with a peak mark, under Personal and Others, plus the live Mic meter.
- **Device unplugged.** Qound switches that output to the Windows default and shows "\<device> disconnected. Using \<default> for now." When the device returns, Qound goes back to it.
- **Virtual mic missing.** If CABLE Input disappears, clips keep playing to the Speaker only and the sidebar status card shows "Virtual mic not found" with a Fix button that opens setup at the virtual mic step.
- **Noise cancellation.** Applies only to the real mic voice, never to clips.
  - Off, Standard (RNNoise, about 10 ms) or High quality (DeepFilterNet, about 40 ms). High quality shows "Adds about 40 ms of delay to your voice."
  - Strength slider 0 to 100% mixes processed and original voice.
  - Test records 5 seconds and plays it back with the current setting.
  - **CPU fallback:** if High quality cannot keep up (audio buffer runs late for 2 seconds), Qound switches to Standard and shows "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard."

## Window, tray, updates and data

- **Closing the window.** With close to tray on, X hides the window and Qound keeps running.
  - **First close (frame 18):** dialog "Qound is in the tray icon on the taskbar, running in the background." Got it keeps Qound in the tray and never shows the dialog again. Quit instead exits fully, stopping all audio and hotkeys.
  - With close to tray off, X exits fully.
- **Tray (frame 19).** Left-click opens the window. Right-click menu: Open Qound, Stop all, Hotkeys on/off, Quit.
- **Single instance.** Starting Qound while it runs brings the existing window to the front.
- **Start with Windows.** Starts hidden in the tray.
- **Open Qound hotkey.** Ctrl+Alt+Q shows and focuses the window.
- **Updates.** Checks GitHub Releases once a day when on. A new version shows a small banner in Settings and a dot on the tray icon; the user picks Update now (Velopack, restarts Qound) or Later. Nothing installs without that click.
- **Data.** Everything lives in `%AppData%\Qound`: `settings.json`, `library.json`, `Sounds\`, `logs\` (rolling, 7 days). Writes are atomic (write a temp file, then replace) so a crash never corrupts them.
- **Network.** The update check and the VB-CABLE download are the only network use. No telemetry, no accounts.

## Uninstall

- Started from Windows Settings > Apps or from Settings > General > Uninstall Qound in the app (frames 26 to 28).
- **Keep my sounds** (ticked by default) keeps `%AppData%\Qound\Sounds` and `library.json`, so a reinstall finds the library again. Unticked removes all of `%AppData%\Qound`.
- **Also remove VB-CABLE** (unticked by default) runs the VB-CABLE uninstaller after Qound is removed; Windows asks for admin permission. The note says other apps may use it too.
- Qound quits, removes its Start with Windows entry and its hotkeys, then uninstalls.
- The last screen confirms what was removed and what was kept.

## Errors and edge cases

Messages appear inside the Qound window as a small bar at the top of the page, never as a popup over other apps, and never while an app is full screen.

| Situation | What Qound does | Message |
| --- | --- | --- |
| VB-CABLE download fails | Keeps the setup step open with Try again | "Couldn't download VB-CABLE. Check your connection and try again." |
| User declines admin prompt | Stays on the virtual mic step | "VB-CABLE wasn't installed. Qound needs it to send clips to other apps." |
| Clip can't be decoded | Doesn't play; tile gets a warning badge | "\<Clip> can't be played. The file may be damaged." |
| Clip file missing | Doesn't play | "File missing. Remove it or add it again." |
| Device unplugged | Falls back to Windows default | "\<device> disconnected. Using \<default> for now." |
| Virtual mic missing | Plays to Speaker only | "Virtual mic not found" (status card, Fix button) |
| Hotkey taken by a clip | Save disabled | "\<key> used by \<Clip>. Use another key." |
| Hotkey taken by another app | Save disabled | "\<key> is used by another app. Use another key." |
| High quality NC too heavy | Switches to Standard | "High quality noise cancellation was too heavy for this PC, so Qound switched to Standard." |
| Disk full on import | Stops import, keeps what was copied | "Not enough space to copy \<file>." |
| Settings file damaged | Renames it to `settings.bad.json`, loads defaults | "Settings were reset because the file was damaged." |
| Update check fails | Silent; tries again next day | none |
| Unexpected crash | Writes the error to `logs\`, restarts nothing | Next launch: "Qound closed unexpectedly. Open logs" |
