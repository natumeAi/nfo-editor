using LiveNfoEditor.Core;

namespace LiveNfoEditor.Core.Tests;

public sealed class CoreAssemblyTests
{
    [Fact]
    public void AssemblyMarkerBelongsToCoreAssembly()
    {
        Assert.Equal("LiveNfoEditor.Core", typeof(CoreAssemblyMarker).Assembly.GetName().Name);
    }
}
