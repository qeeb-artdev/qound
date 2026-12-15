# Qound app flow

> Index of the screens in the [design canvas](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) ("Qound logo and app look", page "App look"). The canvas is visual, so this file only lists the screens; open the canvas to see them. Frame numbers match the canvas and are used in the [behaviour spec](behaviour-spec.md) and the [UI spec](../DESIGN.md).

Navigation is Library, Mixer, Settings. There is no Routing page. The chosen logo is option A (three bars) on the canvas's "Logo options" page.

## Install and setup

| # | Screen | What it shows |
|---|---|---|
| 1 | Installer | One click, installs just for you, so no admin prompt where possible. |
| 2 | First open (welcome) | A short welcome starts the setup wizard. |
| 3 | Setup step 1: virtual mic | Detects one, or downloads free VB-CABLE with your okay. |
| 4 | Setup step 2: devices | Pick what you hear on, your real mic and the virtual mic, then test. |
| 5 | Setup step 3: noise cancellation | Off, Standard or High quality, with a 5-second test. |
| 6 | Done | Names the one mic to pick in whatever app you talk in. No app-specific steps. |

## Library, search and playing

| # | Screen | What it shows |
|---|---|---|
| 7 | Empty library | One big drop zone, with Add sounds as backup. |
| 8 | Sounds added | Files are copied into Qound's folder. Skipped files are listed, never dropped silently. |
| 9 | Search | Type part of a name to find any clip. |
| 10 | Right-click a clip | Rename, hotkey, volume, show file. Remove deletes Qound's copy only. |
| 11 | Playing | Click a tile and it plays once, to you and to anyone hearing your mic, then stops. |
| 12 | Set a hotkey | Press the key to set it. A free key or combo shows no message. A taken one shows a short error under the key and Save stays off. |
| 13 | In game | Hotkeys work while the game has focus, with no overlay or toast on screen. Ctrl+Num1 plays, Pause stops all, Scroll Lock turns hotkeys off. |
| 14 | Clip ends | It stops by itself at the end and the tile goes back to normal. |

## Mixer and tray

| # | Screen | What it shows |
|---|---|---|
| 15 | Mixer | Personal is what you hear, Others is what listeners hear, Mic Voice turns your real voice on or off. Change devices and Test sit at the bottom. |
| 16 | Change devices | A compact dialog with Speaker, Mic and Virtual Mic pickers. Save applies at once. |
| 17 | Test | Plays a short sound once. A striped level meter under each device lights up green to yellow to red, with the highest level marked, then it stops by itself. |
| 18 | First close | Qound explains it moved to the tray, so hotkeys keep working. |
| 19 | Tray menu | Right-click the tray icon for quick controls without opening the window. |

## Settings

| # | Screen | What it shows |
|---|---|---|
| 20 | General | Start-up, tray and update checks. Setup can be rerun anytime. |
| 21 | Audio | Devices, and what happens when you press a clip twice. |
| 22 | Mic | Noise cancellation level and strength, with a quick test. |
| 23 | Hotkeys | The global keys, and a switch to turn them all off. |
| 24 | Library | Sounds are always copied into Qound's own folder, which you can open. |
| 25 | About | Version, update check and licence. |

## Uninstall

| # | Screen | What it shows |
|---|---|---|
| 26 | Windows Apps | Uninstall from Windows Apps, like any other app. |
| 27 | Keep your sounds? | One clear choice about your sounds. VB-CABLE stays unless you tick the box. |
| 28 | Done | Says exactly what stayed and where. |

The canvas also has a "Qound open on the desktop" overview frame (unnumbered) and a "Font options" page, where Plus Jakarta Sans was chosen for all app text.
