using System.Reflection;

namespace FO3.Server.Tests;

/// <summary>Clean Architecture: references point inward only, and the inner projects know no framework.</summary>
public sealed class ArchitectureTests
{
    [Theory]
    [InlineData("FO3.Domain", "")]
    [InlineData("FO3.Application", "FO3.Domain")]
    [InlineData("FO3.Infrastructure", "FO3.Application,FO3.Domain")]
    public void References_point_inward(string project, string allowed)
    {
        var references = Assembly.Load(project).GetReferencedAssemblies().Select(a => a.Name!).ToList();
        Assert.Empty(references.Where(r => r.StartsWith("FO3.")).Except(allowed.Split(',')));
        if (project != "FO3.Infrastructure")
            Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.") || r.StartsWith("Npgsql"));
    }
}
