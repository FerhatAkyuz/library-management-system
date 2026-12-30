using Xunit;
namespace ATLAS.IntegrationTests;
public class SmokeTests { [Fact] public void AssemblyLoads() => Assert.NotNull(typeof(ATLAS.Infrastructure.AssemblyMarker)); }
