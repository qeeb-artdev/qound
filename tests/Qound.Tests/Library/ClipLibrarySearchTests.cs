using Qound.Core.Library;

namespace Qound.Tests.Library;

public sealed class ClipLibrarySearchTests : LibraryFixture
{
    private async Task<ClipLibrary> WithNames(params string[] names)
    {
        var library = LoadedLibrary();
        await library.ImportAsync(names.Select(n => SourceFile(n + ".mp3")));
        return library;
    }

    [Fact]
    public async Task Search_is_case_insensitive_and_matches_parts_of_names()
    {
        var library = await WithNames("Airhorn", "Big HORN", "Laugh");

        Assert.Equal(["Airhorn", "Big HORN"], library.Search("horn").Select(c => c.Name));
        Assert.Equal(["Laugh"], library.Search("AUG").Select(c => c.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Empty_search_returns_every_clip_in_order(string? text)
    {
        var library = await WithNames("C", "A", "B");

        Assert.Equal(["C", "A", "B"], library.Search(text).Select(c => c.Name));
    }

    [Fact]
    public async Task No_matches_gives_the_spec_message()
    {
        var library = await WithNames("Airhorn");

        Assert.Empty(library.Search("zzz"));
        Assert.Equal("No clips match zzz", LibraryMessages.NoMatches("zzz"));
    }
}
