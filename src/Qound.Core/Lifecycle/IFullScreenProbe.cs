namespace Qound.Core.Lifecycle;

/// <summary>Detects whether a game or app is currently running in full-screen / presentation mode (CLAUDE rule 5).</summary>
public interface IFullScreenProbe
{
    bool IsSomethingFullScreen();
}
