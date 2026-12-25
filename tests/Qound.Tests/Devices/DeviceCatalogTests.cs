using Qound.Core.Audio.Wasapi;
using Qound.Core.Devices;
using Qound.Tests.Audio;
using Xunit.Abstractions;

namespace Qound.Tests.Devices;

public sealed class DeviceCatalogTests(ITestOutputHelper output)
{
    [AudioDeviceFact]
    public void Lists_real_windows_devices_and_checks_virtual_mic()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var catalog = new MMDeviceCatalog();
        output.WriteLine($"Outputs: {catalog.Outputs.Count}, Inputs: {catalog.Inputs.Count}");
        foreach (var d in catalog.Outputs)
        {
            output.WriteLine($"  OUT: {d.Name} | Interface: {d.InterfaceName}");
        }

        var vm = VirtualMicFinder.Find(catalog.Outputs, catalog.Inputs);
        output.WriteLine(vm is null ? "No virtual mic found." : $"Virtual mic: {vm.PlaybackDevice.Name} -> {vm.OutputDisplayName}");
        Assert.NotEmpty(catalog.Outputs);
    }
}
