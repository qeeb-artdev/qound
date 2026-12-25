# Credits

Qound is free and open source under the [MIT licence](LICENSE). It is built with the free software and fonts below.
This file is the source text for the About page in the app.

## Libraries

| Name | Used for | Licence | Link |
|---|---|---|---|
| NAudio | Playing clips and reading the mic (WASAPI) | MIT | https://github.com/naudio/NAudio |
| NAudio.Vorbis | Reading OGG clips | MIT, © Andrew Ward | https://github.com/naudio/Vorbis |
| NVorbis | Ogg Vorbis decoder used by NAudio.Vorbis | MIT, © Andrew Ward | https://github.com/NVorbis/NVorbis |
| RNNoise | Noise cancellation, Standard | BSD 3-Clause, © Xiph.Org Foundation, Jean-Marc Valin and contributors | https://gitlab.xiph.org/xiph/rnnoise |
| DeepFilterNet | Noise cancellation, High quality | MIT or Apache 2.0 (your choice), © Hendrik Schröter and contributors | https://github.com/Rikorose/DeepFilterNet |
| CommunityToolkit.Mvvm | App structure (MVVM) | MIT, © .NET Foundation and contributors | https://github.com/CommunityToolkit/dotnet |
| H.NotifyIcon.Wpf | System tray icon and WPF tray menu | MIT, © havenDV and contributors | https://github.com/HavenDV/H.NotifyIcon |
| Velopack | Installer and updates | MIT | https://github.com/velopack/velopack |

Some of these are not in the code yet. They are listed because the app is planned to use them. Keep this table in
step with the packages the app really ships.

## VB-CABLE

Qound sends clips to **VB-CABLE**, a virtual audio cable made by VB-Audio Software (Vincent Burel).
VB-CABLE is **not part of Qound** and is **not bundled**. Setup downloads it from https://vb-audio.com/Cable/ only after
you click "Get VB-CABLE (free)". VB-CABLE is donationware: it is free to use, and VB-Audio asks you to pay what you
think it is worth if you find it useful. See https://vb-audio.com/Services/licensing.htm.

## Fonts

| Font | Used for | Licence |
|---|---|---|
| Plus Jakarta Sans, © 2020 The Plus Jakarta Sans Project Authors | All app text | SIL Open Font License 1.1 ([licence](src/Qound.App/Assets/Fonts/OFL.txt)) |
| Sora, © 2019 The Sora Project Authors | Only inside the "QounD" wordmark artwork (drawn as shapes, the font file is not shipped) | SIL Open Font License 1.1 |

The Plus Jakarta Sans files in `src/Qound.App/Assets/Fonts/` are static Regular, Medium, SemiBold and Bold cuts made
from the variable font, because WPF does not support variable font weights.

## Icons

| Name | Used for | Licence | Link |
|---|---|---|---|
| Lucide, © Lucide Icons and Contributors | UI icons (library grid, sliders, settings, close, info, alert), copied into the app as WPF geometry | ISC; icons derived from Feather are MIT, © Cole Bemis ([licence](src/Qound.App/Assets/Icons/Lucide-LICENSE.txt)) | https://lucide.dev |

## Test tools (not shipped with the app)

| Name | Licence |
|---|---|
| xUnit | Apache 2.0 |
| Microsoft.NET.Test.Sdk | MIT |
| coverlet | MIT |
| Microsoft.Extensions.TimeProvider.Testing | MIT |
