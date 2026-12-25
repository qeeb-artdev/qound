using Qound.Core.Lifecycle;

namespace Qound.Tests.Lifecycle;

public sealed class AutoStartSyncTests
{
    [Fact]
    public void Setting_on_adds_entry_moved_exe_rewrites_and_off_removes()
    {
        var fake = new FakeAutoStart();
        var sync = new AutoStartSync(fake);

        sync.Apply(startWithWindows: true, @"C:\Users\Me\AppData\Local\Qound\current\Qound.exe");
        Assert.True(fake.IsEnabled);
        Assert.Equal("\"C:\\Users\\Me\\AppData\\Local\\Qound\\current\\Qound.exe\" --background", fake.RegisteredCommand);
        Assert.Equal(1, fake.EnableCalls);

        // Same path -> no redundant rewrite
        sync.Apply(startWithWindows: true, @"C:\Users\Me\AppData\Local\Qound\current\Qound.exe");
        Assert.Equal(1, fake.EnableCalls);

        // Moved exe -> rewritten
        sync.Apply(startWithWindows: true, @"D:\Qound\Qound.exe");
        Assert.Equal("\"D:\\Qound\\Qound.exe\" --background", fake.RegisteredCommand);
        Assert.Equal(2, fake.EnableCalls);

        // Off -> removed
        sync.Apply(startWithWindows: false, @"D:\Qound\Qound.exe");
        Assert.False(fake.IsEnabled);
        Assert.Null(fake.RegisteredCommand);
        Assert.Equal(1, fake.DisableCalls);
    }

    private sealed class FakeAutoStart : IAutoStart
    {
        public int EnableCalls { get; private set; }
        public int DisableCalls { get; private set; }
        public bool IsEnabled => RegisteredCommand is not null;
        public string? RegisteredCommand { get; private set; }

        public void Enable(string command)
        {
            EnableCalls++;
            RegisteredCommand = command;
        }

        public void Disable()
        {
            DisableCalls++;
            RegisteredCommand = null;
        }
    }
}
