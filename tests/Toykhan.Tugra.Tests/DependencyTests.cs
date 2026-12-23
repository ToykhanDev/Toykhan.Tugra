namespace Toykhan.Tugra.Tests;

public class DependencyTests
{
    [Fact]
    public void The_library_references_only_the_framework()
    {
        var references = typeof(CodeColor).Assembly.GetReferencedAssemblies();

        Assert.NotEmpty(references);
        Assert.All(references, reference => Assert.True(
            reference.Name!.StartsWith("System.", StringComparison.Ordinal) || reference.Name is "netstandard" or "mscorlib",
            $"The library references {reference.Name}."));
    }
}
