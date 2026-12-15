namespace Qound.Core.Presentation;

/// <summary>Clip lengths and positions as shown on tiles: "0:02", "12:05", "1:02:03", "0:01 / 0:02".</summary>
public static class TimeText
{
    /// <summary>Whole seconds, rounded down: minutes and seconds, with hours only when there are any.</summary>
    public static string Clip(TimeSpan time)
    {
        var seconds = (long)Math.Floor(Math.Max(0, time.TotalSeconds));
        var hours = seconds / 3600;
        var minutes = seconds / 60 % 60;
        var rest = seconds % 60;
        return hours > 0 ? $"{hours}:{minutes:00}:{rest:00}" : $"{minutes}:{rest:00}";
    }

    /// <summary>"0:01 / 0:02".</summary>
    public static string Progress(TimeSpan position, TimeSpan duration) => $"{Clip(position)} / {Clip(duration)}";
}
