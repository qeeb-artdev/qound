using Qound.Core;

namespace Qound.Tests;

public class AppInfoTests
{
    [Fact]
    public void ProductName_IsQound()
    {
        Assert.Equal("Qound", AppInfo.ProductName);
    }
}
