using Qound.Core.Lifecycle;
using Qound.Core.Settings;

namespace Qound.Tests.Lifecycle;

public sealed class TrayMenuModelTests
{
    [Fact]
    public void Menu_has_five_frame_19_items_in_order()
    {
        var model = TrayMenuModel.Build(hotkeysOn: true, NoiseCancellation.Standard);

        Assert.Equal(
            [TrayItemKind.OpenQound, TrayItemKind.StopAllSounds, TrayItemKind.ToggleHotkeys, TrayItemKind.NoiseCancellation, TrayItemKind.Quit],
            model.Items.Select(i => i.Kind));
        Assert.Equal("Open Qound", model.Items[0].Label);
        Assert.Equal("Stop all sounds", model.Items[1].Label);
        Assert.Equal("Pause hotkeys", model.Items[2].Label);
        Assert.Equal("Noise cancellation: Standard", model.Items[3].Label);
        Assert.Equal("Quit", model.Items[4].Label);
        Assert.False(model.UseDimmedIcon);
        Assert.Equal("Qound", model.Tooltip);
    }

    [Fact]
    public void Hotkeys_off_uses_resume_label_dimmed_icon_and_tooltip()
    {
        var model = TrayMenuModel.Build(hotkeysOn: false, NoiseCancellation.Off);

        Assert.Equal("Resume hotkeys", model.Items[2].Label);
        Assert.True(model.UseDimmedIcon);
        Assert.Equal("Qound · Hotkeys off", model.Tooltip);
    }

    [Fact]
    public void Noise_cancellation_submenu_greys_out_levels_that_are_down()
    {
        var down = new HashSet<NoiseCancellation> { NoiseCancellation.HighQuality };
        var model = TrayMenuModel.Build(hotkeysOn: true, NoiseCancellation.Standard, down);

        var sub = model.Items[3].SubItems!;
        Assert.Equal(3, sub.Count);
        Assert.True(sub[0].IsEnabled);  // Off
        Assert.True(sub[1].IsEnabled);  // Standard
        Assert.True(sub[1].IsSelected);
        Assert.False(sub[2].IsEnabled); // High quality down
    }
}
