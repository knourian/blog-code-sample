using Xunit;
namespace Core.Tests;

public class TocTests
{
    [Theory]
    [InlineData("# First\n### Child\n## Next\n# Last", "- [First](#first)\n  - [Child](#child)\n  - [Next](#next)\n- [Last](#last)\n")]
    [InlineData("# Hello, World!\n## HELLO, World!", "- [Hello, World!](#hello-world)\n  - [HELLO, World!](#hello-world-1)\n")]
    [InlineData("```md\n# Not a heading\n```\nReal\n====", "- [Real](#real)\n")]
    [InlineData("Multi\nline\n====", "- [Multi line](#multiline)\n")]
    [InlineData("# **Install** `List<T>`", "- [Install List\\<T\\>](#install-listt)\n")]
    [InlineData("Only prose", "")]
    public void GeneratesOutline(string markdown, string expected) =>
        Assert.Equal(expected, Toc.Generate(markdown));
}
