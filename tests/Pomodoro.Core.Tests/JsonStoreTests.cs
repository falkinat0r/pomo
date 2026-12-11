using Pomodoro.Core.Models;
using Pomodoro.Core.Persistence;

namespace Pomodoro.Core.Tests;

public class JsonStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "PomodoroTest-" + Guid.NewGuid().ToString("N"));

    public JsonStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }

    private string PathFor(string name) => Path.Combine(_dir, name);

    [Fact]
    public void Load_MissingFile_ReturnsFallback()
    {
        var fallback = AppSettings.CreateDefault();
        var loaded = JsonStore.Load(PathFor("missing.json"), fallback);
        Assert.Same(fallback, loaded);
    }

    [Fact]
    public void SaveAndLoad_RoundTrip_PreservesValues()
    {
        var settings = new AppSettings
        {
            FocusMinutes = 40,
            ShortBreakMinutes = 8,
            LongBreakMinutes = 20,
            FocusesBeforeLongBreak = 6,
            AutoStartNextPhase = true,
            SoundEnabled = false,
            Theme = ThemeMode.Dark,
            CloseBehavior = CloseBehavior.Exit,
            AlwaysOnTop = true,
        };

        var path = PathFor("settings.json");
        JsonStore.Save(path, settings);
        var loaded = JsonStore.Load(path, AppSettings.CreateDefault());

        Assert.Equal(40, loaded.FocusMinutes);
        Assert.Equal(8, loaded.ShortBreakMinutes);
        Assert.Equal(20, loaded.LongBreakMinutes);
        Assert.Equal(6, loaded.FocusesBeforeLongBreak);
        Assert.True(loaded.AutoStartNextPhase);
        Assert.False(loaded.SoundEnabled);
        Assert.Equal(ThemeMode.Dark, loaded.Theme);
        Assert.Equal(CloseBehavior.Exit, loaded.CloseBehavior);
        Assert.True(loaded.AlwaysOnTop);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsFallback_AndKeepsBackup()
    {
        var path = PathFor("corrupt.json");
        File.WriteAllText(path, "{ das ist kein valides JSON für AppSettings: [");

        var fallback = AppSettings.CreateDefault();
        var loaded = JsonStore.Load(path, fallback);

        Assert.Equal(25, loaded.FocusMinutes); // Defaultwerte
        Assert.False(File.Exists(path));       // Original umbenannt
        var backups = Directory.GetFiles(_dir, "corrupt.json.corrupt-*");
        Assert.Single(backups);
    }

    [Fact]
    public void Save_IsAtomic_NoTempFileLeft()
    {
        var path = PathFor("atomic.json");
        JsonStore.Save(path, AppSettings.CreateDefault());
        JsonStore.Save(path, new AppSettings { FocusMinutes = 30 });

        Assert.Single(Directory.GetFiles(_dir, "atomic.json*"));
        var loaded = JsonStore.Load<AppSettings>(path, null!);
        Assert.Equal(30, loaded.FocusMinutes);
    }
}
