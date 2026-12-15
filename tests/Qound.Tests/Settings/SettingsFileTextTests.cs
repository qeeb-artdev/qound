using System.Text;
using Qound.Core.Settings;

namespace Qound.Tests.Settings;

/// <summary>
/// Guards the exact text of settings.json, so moving the JSON options or the atomic write never changes what users
/// have on disk. The expected text was taken from the build before the shared options existed; the windowBounds block
/// was added on purpose with the window size and position (Q24).
/// </summary>
public sealed class SettingsFileTextTests : IDisposable
{
    private const string DefaultSettingsText = """
        {
          "version": 1,
          "personalVolume": 100,
          "othersVolume": 100,
          "micVoiceOn": true,
          "micVoiceVolume": 100,
          "noiseCancellation": "Standard",
          "noiseStrength": 70,
          "playingClipRule": "Restart",
          "hotkeysOn": true,
          "stopAllKey": "Pause",
          "toggleHotkeysKey": "Scroll Lock",
          "openQoundKey": "Ctrl+Alt+Q",
          "startWithWindows": true,
          "closeToTray": true,
          "firstCloseDialogShown": false,
          "checkForUpdates": true,
          "speakerDeviceId": "",
          "micDeviceId": "",
          "virtualMicDeviceId": "",
          "setupCompleted": false,
          "setupStep": 0,
          "windowBounds": {
            "left": null,
            "top": null,
            "width": 1120,
            "height": 700,
            "maximized": false
          }
        }
        """;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "qound-settings-text-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Default_settings_file_text_is_unchanged()
    {
        new SettingsStore(folder).Save();

        var bytes = File.ReadAllBytes(Path.Combine(folder, SettingsStore.FileName));

        Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..], "settings.json must be UTF-8 without a byte order mark.");
        Assert.Equal(DefaultSettingsText.ReplaceLineEndings(Environment.NewLine), Encoding.UTF8.GetString(bytes));
    }
}
