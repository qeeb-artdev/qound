using Qound.Core.Library;
using Qound.Core.Storage;

namespace Qound.Tests.Library;

public sealed class LibraryMessagesTests
{
    [Fact]
    public void Every_message_matches_the_spec_text()
    {
        Assert.Equal("6 sounds added", LibraryMessages.Added(6));
        Assert.Equal("1 sound added", LibraryMessages.Added(1));
        Assert.Equal("2 files skipped (not a supported sound)", LibraryMessages.Skipped(2));
        Assert.Equal("1 file skipped (not a supported sound)", LibraryMessages.Skipped(1));
        Assert.Equal("No clips match horn", LibraryMessages.NoMatches("horn"));
        Assert.Equal(
            "Remove Airhorn? This deletes Qound's copy, not your original file.",
            LibraryMessages.ConfirmRemove("Airhorn"));
        Assert.Equal("Not enough space to copy Airhorn.mp3.", LibraryMessages.NotEnoughSpace("Airhorn.mp3"));
        Assert.Equal("Your library was rebuilt because its file was damaged.", LibraryMessages.Rebuilt);
        Assert.Equal("Changes not saved. Check your storage remaining.", StorageMessages.NotSaved);
    }
}
