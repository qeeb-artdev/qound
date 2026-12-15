# Qound UI spec

> In-repo copy of the [Qound UI spec](https://claude.ai/artifact/2mZDkp1ZJWXmpquwcqaXmC) (Claude Doc), taken on 2026-12-15. If this file and the online doc ever differ, ask the owner which one is current.
>
> Updated 2026-12-15 with the owner's answers in [docs/core-build-plan.md](docs/core-build-plan.md#decisions) (fonts, meters, tray icon). The online doc has the same changes.

Exact visual rules for building the Qound WPF app so it matches the [design canvas](https://claude.ai/artifact/L4cd1zdDd4bqJvHuaSp5RZ) (screen list: [docs/app-flow.md](docs/app-flow.md); behaviour: [docs/behaviour-spec.md](docs/behaviour-spec.md)). Dark theme only in v1. Colours and fonts ship in the Asset Pack, which the owner keeps outside the repo; the files the app needs are copied into `src/Qound.App/Assets/`.

## Type

All app text uses Plus Jakarta Sans, bundled as WPF resources in four static cuts made from the variable font: `Fonts\PlusJakartaSans-Regular.ttf` (400), `-Medium.ttf` (500), `-SemiBold.ttf` (600) and `-Bold.ttf` (700). WPF can't use the weights of a variable font, so the variable file `PlusJakartaSans[wght].ttf` is not shipped. Sora Bold is used only inside the QounD wordmark artwork, never for UI text. Sizes are WPF device-independent pixels.

| Style | Size | Weight | Line height | Used for |
| --- | --- | --- | --- | --- |
| Page title | 24 | 700 | 1.1 | Library, Mixer, Settings headers in the main window |
| Section title | 20 | 700 | 1.1 | Wizard step titles, "Keep your sounds?" |
| Dialog title | 14 to 16 | 700 | 1.2 | Hotkey, Change devices, close-to-tray dialogs (compact dialogs use 14) |
| Body | 14 | 400 | 1.45 | Default text, inputs, dropdowns, menu items |
| Clip name | 15.4 | 700 | 1.3 | Clip tile titles |
| Button | 13 | 700 | 1 | All buttons, nav items |
| Small | 12 | 400 to 700 | 1.4 | Hints, durations, status lines, the hotkey error line |
| Label | 12 | 700 | 1.3 | Caramel section labels ("Devices", "Virtual mic") |
| Key chip | 11 | 700 | 17 px | Hotkey chips (Num1, Ctrl+Num1) |
| Context menu | 11.7 | 400 | 1.4 | Right-click menu options; the clip name at its top is 14.3 / 700 |

Rules: sentence case everywhere, no all-caps labels, no letter spacing except the wordmark.

## Colours

Load Colours\\Qound-Colors.xaml as a merged ResourceDictionary. Each token below exists as a Color (key + ".Color") and a SolidColorBrush (key). Use tokens only, never raw hex in views.

| Token | Hex | Use |
| --- | --- | --- |
| Brand.NightBlack | #14100D | Window background |
| Brand.AmberOrange | #FF7A2F | Logo, primary buttons, active and playing states |
| Brand.Caramel | #C9894B | Section labels |
| Brand.WarmOffWhite | #F3E9DD | Main text |
| Surface.Sidebar | #181310 | Left navigation |
| Surface.TitleBar | #1B1511 | Title bar |
| Surface.Card | #1F1813 | Cards, inputs, clip tiles |
| Surface.Raised | #241C16 | Menus, key chips, secondary buttons |
| Surface.Selected | #2A2019 | Selected nav item |
| Surface.ActiveTile | #2A1C12 | Playing tile, selected option card |
| Border.Subtle | #2E251D | Dividers |
| Border.Default | #3A2F25 | Inputs, buttons, slider track |
| Border.Strong | #4A3C2F | Dialogs, menus, key chips |
| Text.Secondary | #C9B8A6 | Nav labels, secondary text |
| Text.Muted | #B3A28F | Hints, durations |
| Text.Disabled | #9C8B79 | Window buttons, off toggles |
| State.Success | #8BDDA4 | Ready, sounds added, live dot |
| State.Error | #FF8A7A | Hotkey conflict text |
| State.ErrorBorder | #FF6B5A | Key box in conflict |
| State.Danger | #FF9C66 | Remove from library |
| Meter.Green / Yellow / Red | #2BE33F / #FFD21F / #FF3B2F | Lit meter stripes: 0 to 65%, 65 to 85%, 85 to 100% |
| Meter.GreenOff / YellowOff / RedOff | #173A1E / #3A330F / #3A1512 | Unlit stripes |
| Waveform.Idle | #5A4A3B | Tile waveform when not playing |
| Overlay.Dim | #0A0806 at 62% | Behind dialogs |

Primary buttons use Night Black text on Amber Orange (contrast about 7:1). All text meets 4.5:1 on its surface.

## Spacing, corners and shadows

Spacing runs on a 2 px base; the common steps are 6, 8, 10, 12, 14, 16, 18 and 22.

| Element | Corner radius | Padding | Gap |
| --- | --- | --- | --- |
| Window | 10 | n/a | n/a |
| Card, clip tile, option card | 10 | 10 to 12 | 6 inside a tile |
| Button | 8 | 8 x 14 (compact: 5 x 10) | 6 between icon and text |
| Input, dropdown | 8 (compact 6) | 7 x 10 (compact 4 x 8) | 8 |
| Dialog | 12 (compact 10) | 18 (compact 12 to 14) | 10 (compact 7 to 8) |
| Context menu | 10 | 6 | items 6 x 10 |
| Key chip | 5, bottom border 2 | 0 x 6 | n/a |
| Nav item | 8 | 8 x 10 | 9 between icon and label |
| Tile grid | n/a | n/a | 10 |

Shadows, all pure black: window 0 / 18 blur 40 / 45%; dialog 0 / 20 blur 50 / 60%; menu 0 / 14 blur 30 / 50%. Nothing else casts a shadow.

## Window and layout

One custom-chrome window (WindowChrome, no system title bar) at 1120 x 700 by default, minimum 900 x 600, resizable, position and size remembered.

- **Title bar**: 40 high, Surface.TitleBar, brandmark 18 px + QounD wordmark at 15 px on the left, minimise, maximise and close on the right (40 x 34 each, Text.Disabled glyphs, close turns red on hover).
- **Sidebar**: 200 wide, Surface.Sidebar, 1 px Border.Subtle on its right. Nav items Library, Mixer, Settings. At the bottom, a status card: label "Virtual mic", the device name "CABLE Output", and a green dot with "Live · NC Standard" (noise cancellation level).
- **Content area**: padding 22 top, 26 sides. Header row (page title, count, right-aligned controls), then the page.
- **Library grid**: clip tiles in a uniform grid, 4 columns at the default width, tile minimum 200 wide, columns added or removed as the window resizes. Scrolls vertically.
- **Now playing bar**: pinned to the bottom of the Library page, a card with a 34 px amber play circle, clip name, "to you + your mic", a progress bar up to 260 wide, the time, and "Stop all" with its key chip on the right. Hidden when nothing plays.
- **Settings**: a second, 110 wide list of sections (General, Audio, Mic, Hotkeys, Library, About) beside the section content.
- **Dialogs**: centred on the window over Overlay.Dim. Standard width 330, compact 250 to 290.
- **Full screen rule**: Qound never draws over other apps. No overlay, toast or notification while a game or app is full screen.

## Components and states

Hover lightens a surface by one step; pressed darkens it by one step; keyboard focus shows a 2 px Amber Orange ring outside the control. Disabled controls drop to 45% opacity and ignore input.

| Component | Normal | Hover / pressed | Other states |
| --- | --- | --- | --- |
| Primary button | Amber fill, Night Black text | Hover #FF8C4A, pressed #E86A22 | Disabled 45% (Save when a hotkey is taken) |
| Secondary button | Surface.Raised, Border.Default, off-white text | Hover Surface.Selected | Icon + text, 6 px gap |
| Search input | Surface.Card, Border.Default, search icon, placeholder in Text.Muted | Focus: Amber border | Filters tiles as you type |
| Dropdown | Like the input, chevron on the right | Open list styled as the context menu | Compact size in dialogs |
| Toggle | 34 x 20 track; on = Amber with dark knob, off = Border.Default with grey knob | Knob slides 150 ms | Hotkeys, Mic Voice, General settings |
| Slider | 6 px Border.Default track, Amber fill, 16 px off-white thumb; value in Text.Muted on the right | Thumb grows to 18 on drag | Personal, Others, Volume, Strength |
| Checkbox / radio | 16 px, 2 px #6B5A49 border | Checked: Amber fill (checkbox) or 5 px Amber ring (radio) | Option cards turn Surface.ActiveTile with Amber border when chosen |
| Clip tile | Surface.Card, Border 1 px #33291F, name, waveform (Waveform.Idle), duration, key chip or "no key" | Hover Border.Strong | Playing: Amber border, Surface.ActiveTile, waveform fills Amber left to right, play glyph, "0:01 / 0:02". Returns to normal when the clip ends |
| Key chip | Surface.Raised, Border.Strong, 2 px bottom border | n/a | Shown on tiles, in dialogs and menus |
| Hotkey dialog | Compact, key box with the pressed keys | n/a | Free key: no message. Taken key: key box border State.ErrorBorder, one line "Num1 used by Airhorn. Use another key." in State.Error under it, no background, Save disabled |
| Context menu | Surface.Raised, Border.Strong, clip name at top, dividers in Border.Default | Item hover #3A2A1C | Remove in State.Danger |
| Level meter | 24 stripes, 2 px gaps, 10 px high, under the Personal and Others sliders, and a Mic meter beside Mic Voice | Lit stripes by level, unlit in the Off colours | The highest level holds one lit stripe for 1.5 s. Shown only while Test runs |
| Status note | Small text with a check icon in State.Success | n/a | "6 sounds added" plus skipped files on the right |
| Warning box | #2E2214 fill, #6A4A22 border, #F0D9B5 text | n/a | Used only for the VB-CABLE note in setup |

Motion: 150 ms ease-out for hovers, toggles and dialogs; no motion when Windows animations are turned off.

## Icons and brand assets

UI icons are simple 24 px line icons, 2 px stroke, round caps, drawn at 14 to 16 px in Text.Secondary (Amber when their item is active). Use one open-source set, such as Lucide or Fluent System Icons, converted to WPF Geometry resources. Needed: library grid, mixer sliders, settings gear, search, plus, play, stop, mic, headphones, routing node, check, record dot, folder, keyboard, info, chevron down.

| Asset | File in the Asset Pack | Where it goes |
| --- | --- | --- |
| App icon | App-Icon\\Qound.ico | Project ApplicationIcon, window icon, installer, Start menu |
| Tray icon | Tray-Icon\\Qound-tray.ico | NotifyIcon in the tray |
| Tray icon, hotkeys off | The dimmed tray icon in the Asset Pack's Tray-Icon folder (copy it into `src/Qound.App/Assets/Icons/`) | Tray while clip hotkeys are off, with the tooltip "Qound · Hotkeys off" |
| Title bar mark | Logo\\SVG\\Qound-brandmark-amber.svg | Title bar, About page, welcome screen (as a WPF DrawingImage) |
| Wordmark | Logo\\SVG\\Qound-wordmark-on-dark.svg | Title bar next to the mark, installer |
| Combomark | Logo\\SVG\\Qound-combomark-on-dark.svg | README, GitHub social image, installer banner |
| Colours | Colours\\Qound-Colors.xaml | App.xaml merged dictionary |
| Font | Fonts\\PlusJakartaSans-Regular, -Medium, -SemiBold and -Bold .ttf (static cuts made from the variable font) | Embedded font resources, set as the default FontFamily |

## Screens

Frame numbers match the canvas. Suggested view names follow MVVM: one View and one ViewModel each.

| Frames | Screen | WPF view |
| --- | --- | --- |
| 1 | Installer | Velopack setup. Its built-in UI is minimal, so match only the icon, name and colours where it allows |
| 2 | Welcome | WelcomeView (first run only) |
| 3 to 5 | Setup: virtual mic, devices, noise | SetupWizardView with three steps and a step bar |
| 6 | You're ready | SetupDoneView |
| 7 to 11, 14 | Library: empty, added, search, menu, playing, clip ended | LibraryView with ClipTile, ContextMenu and NowPlayingBar |
| 12 | Hotkey | HotkeyDialog |
| 13 | In game | No UI: hotkeys only, nothing drawn on screen |
| 15, 17 | Mixer, Test running | MixerView with LevelMeter |
| 16 | Change devices | DevicesDialog |
| 18 | First close | CloseToTrayDialog |
| 19 | Tray menu | TrayMenu (NotifyIcon context menu) |
| 20 to 25 | Settings: General, Audio, Mic, Hotkeys, Library, About | SettingsView with one section view each |
| 26 to 28 | Uninstall: Windows Apps, keep sounds, done | Velopack uninstall hook with UninstallDialog and UninstallDoneView |
