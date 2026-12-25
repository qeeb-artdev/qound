using Qound.Core.Hotkeys;
using Qound.Core.Presentation;
using Qound.Core.Settings;
using Qound.Tests.Library;

namespace Qound.Tests.Hotkeys;

public sealed class HotkeyServiceTests : LibraryFixture
{
    private (HotkeyService Service, FakeRegistrar Registrar, FakeActions Actions, SettingsStore Settings, MessageQueue Messages) Create(
        Core.Library.ClipLibrary library)
    {
        var registrar = new FakeRegistrar();
        var actions = new FakeActions();
        var settings = new SettingsStore(Path.Combine(Data, "settings"));
        var messages = new MessageQueue(Time);
        var service = new HotkeyService(library, settings, registrar, messages, actions);
        return (service, registrar, actions, settings, messages);
    }

    [Fact]
    public async Task Registers_global_and_clip_keys_and_dispatches_presses()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3")]);
        var clip = library.Clips[0];
        library.SetHotkey(clip.Id, "Num1");
        var (service, registrar, actions, _, _) = Create(library);

        service.Start();

        Assert.Contains(KeyChord.Parse("Pause"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Scroll Lock"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Ctrl+Alt+Q"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Num1"), registrar.Registered.Values);

        registrar.Press(KeyChord.Parse("Num1"));
        registrar.Press(KeyChord.Parse("Pause"));
        registrar.Press(KeyChord.Parse("Ctrl+Alt+Q"));

        Assert.Equal([clip.Id], actions.Played);
        Assert.Equal(1, actions.StopAllCount);
        Assert.Equal(1, actions.OpenCount);
    }

    [Fact]
    public async Task Hotkeys_off_unregisters_clip_keys_only_and_toggle_flips_and_saves()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3")]);
        library.SetHotkey(library.Clips[0].Id, "Num1");
        var (service, registrar, actions, settings, _) = Create(library);
        service.Start();

        registrar.Press(KeyChord.Parse("Scroll Lock"));

        Assert.False(settings.Current.HotkeysOn);
        Assert.DoesNotContain(KeyChord.Parse("Num1"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Pause"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Scroll Lock"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Ctrl+Alt+Q"), registrar.Registered.Values);

        registrar.Press(KeyChord.Parse("Scroll Lock"));

        Assert.True(settings.Current.HotkeysOn);
        Assert.Contains(KeyChord.Parse("Num1"), registrar.Registered.Values);
        Assert.Empty(actions.Played);
    }

    [Fact]
    public async Task Removed_clip_key_is_unregistered_and_rename_keeps_registration()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3")]);
        var id = library.Clips[0].Id;
        library.SetHotkey(id, "Num1");
        var (service, registrar, _, _, _) = Create(library);
        service.Start();
        var originalRegCount = registrar.RegisterCalls;

        library.Rename(id, "Loud horn");
        Assert.Equal(originalRegCount, registrar.RegisterCalls);

        library.Remove(id);
        Assert.DoesNotContain(KeyChord.Parse("Num1"), registrar.Registered.Values);
    }

    [Fact]
    public async Task Startup_conflict_marks_clip_and_reports_once()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3")]);
        var id = library.Clips[0].Id;
        library.SetHotkey(id, "F12");
        var (service, registrar, _, _, messages) = Create(library);
        registrar.TakenByOtherApps.Add(KeyChord.Parse("F12"));

        service.Start();
        service.Sync();

        Assert.Contains(id, service.ConflictedClipIds);
        Assert.Equal("F12", library.Clips[0].Hotkey);
        Assert.Equal("F12 is used by another app. Use another key.", messages.Current?.Text);
    }

    [Fact]
    public async Task Capture_suspends_and_resumes_registrations()
    {
        var library = LoadedLibrary();
        await library.ImportAsync([SourceFile("Airhorn.mp3")]);
        library.SetHotkey(library.Clips[0].Id, "Num1");
        var (service, registrar, _, _, _) = Create(library);
        service.Start();
        Assert.NotEmpty(registrar.Registered);

        service.BeginCapture();
        Assert.Empty(registrar.Registered);

        service.EndCapture();
        Assert.Contains(KeyChord.Parse("Num1"), registrar.Registered.Values);
        Assert.Contains(KeyChord.Parse("Pause"), registrar.Registered.Values);
    }

    internal sealed class FakeRegistrar : IHotkeyRegistrar
    {
        public Dictionary<int, KeyChord> Registered { get; } = [];
        public HashSet<KeyChord> TakenByOtherApps { get; } = [];
        public int RegisterCalls { get; private set; }

        public event EventHandler<int>? Pressed;

        public RegisterResult TryRegister(int id, KeyChord chord)
        {
            RegisterCalls++;
            if (TakenByOtherApps.Contains(chord) || Registered.Values.Contains(chord))
            {
                return RegisterResult.TakenByOtherApp;
            }

            Registered[id] = chord;
            return RegisterResult.Ok;
        }

        public void Unregister(int id) => Registered.Remove(id);

        public bool IsTakenByOtherApp(KeyChord chord) =>
            TakenByOtherApps.Contains(chord) || Registered.Values.Contains(chord);

        public void Press(KeyChord chord)
        {
            var match = Registered.FirstOrDefault(kv => kv.Value == chord);
            if (match.Key != 0)
            {
                Pressed?.Invoke(this, match.Key);
            }
        }
    }

    private sealed class FakeActions : IHotkeyActions
    {
        public List<Guid> Played { get; } = [];
        public int StopAllCount { get; private set; }
        public int OpenCount { get; private set; }

        public void PlayClip(Guid clipId) => Played.Add(clipId);

        public void StopAll() => StopAllCount++;

        public void OpenQound() => OpenCount++;
    }
}
