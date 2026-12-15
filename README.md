# Qound

Qound is a free, open-source soundboard for Windows.

It plays your sound clips into a virtual microphone, so people hear them in any app that lets you pick a mic. You
hear the clips on your own speakers or headphones at the same time.

## What you need

- A Windows PC
- [VB-CABLE](https://vb-audio.com/Cable/), a free virtual audio cable from VB-Audio. Qound does not include it.
  Setup offers to download it for you after you click "Get VB-CABLE (free)".

In the app you want to talk in, pick **CABLE Output** as your microphone. Qound sends clips to **CABLE Input**.

## Status

Qound is in early development. There is no release yet.

## Building from source

You need the current .NET LTS SDK on Windows.

```
dotnet restore
dotnet build -c Release
dotnet test
dotnet run --project src/Qound.App
```

## Privacy

Qound uses the network only to check for updates and to download VB-CABLE. There is no telemetry and no account.
Your mic audio is never saved to disk.

## Licence

MIT. See [LICENSE](LICENSE). Third-party libraries, VB-CABLE and fonts are listed in [CREDITS.md](CREDITS.md).
