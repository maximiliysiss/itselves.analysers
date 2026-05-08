using System.Linq;
using Itselves.Analysers.Renamer.Attributes;
using Itselves.Analysers.Renamer.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Itselves.Analysers.Renamer.Tests;

public class RenameGeneratorTests
{
    [Fact]
    public void GeneratesStaticMethodAlias()
    {
        Assert.Equal("value", StaticAliases.Foo2());
    }

    [Fact]
    public void GeneratesVoidMethodAlias()
    {
        StaticAliases.ResetCounter();

        StaticAliases.Increment2();

        Assert.Equal(1, StaticAliases.Counter);
    }

    [Fact]
    public void GeneratesInstanceMethodAliasWithParameters()
    {
        var aliases = new InstanceAliases();

        var value = 2;
        var result = aliases.Sum2(ref value, 3, "x");

        Assert.Equal("x:10", result);
        Assert.Equal(7, value);
    }

    [Fact]
    public void GeneratesMultipleAliasesForSameMember()
    {
        Assert.Equal("value", StaticAliases.Foo3());
    }

    [Fact]
    public void GeneratesPropertyAlias()
    {
        PropertyAliases.Value2 = "updated";

        Assert.Equal("updated", PropertyAliases.Value);
        Assert.Equal("updated", PropertyAliases.Value2);
    }

    [Fact]
    public void GeneratesNestedTypeAlias()
    {
        Assert.Equal(12, NestedAliases.Inner.Calculate2(5));
    }

    [Fact]
    public void ReportsDiagnosticForNonPartialContainingType()
    {
        const string source = """
namespace Itselves.Analysers.Renamer.Attributes;

[System.AttributeUsage(System.AttributeTargets.Method | System.AttributeTargets.Property, AllowMultiple = true)]
public class RenameAttribute : System.Attribute
{
    public RenameAttribute(string name) => Name = name;

    public string Name { get; }
}
""";
        const string consumerSource = """
using Itselves.Analysers.Renamer.Attributes;

public class NonPartial
{
    [Rename("Alias")]
    public void Original()
    {
    }
}
""";

        var syntaxTrees = new[]
        {
            CSharpSyntaxTree.ParseText(source),
            CSharpSyntaxTree.ParseText(consumerSource)
        };
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location)
        };

        var compilation = CSharpCompilation.Create(
            "Tests",
            syntaxTrees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var driver = CSharpGeneratorDriver.Create(new RenameGenerator());
        driver = (CSharpGeneratorDriver)driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out _);
        var diagnostics = driver.GetRunResult().Diagnostics;

        var diagnostic = Assert.Single(diagnostics.Where(d => d.Id == "RENAMER001"));
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }
}

public static partial class StaticAliases
{
    public static int Counter { get; private set; }

    [Rename("Foo2")]
    [Rename("Foo3")]
    public static string Foo() => "value";

    [Rename("Increment2")]
    public static void Increment()
    {
        Counter++;
    }

    public static void ResetCounter()
    {
        Counter = 0;
    }
}

public partial class InstanceAliases
{
    [Rename("Sum2")]
    public string Sum(ref int left, int right, string prefix = "result")
    {
        left += right + 2;
        return $"{prefix}:{left + right}";
    }
}

public static partial class PropertyAliases
{
    public static string Value { get; set; } = "initial";

    [Rename("Value2")]
    public static string OriginalValue
    {
        get => Value;
        set => Value = value;
    }
}

public static partial class NestedAliases
{
    public static partial class Inner
    {
        [Rename("Calculate2")]
        public static int Calculate(int value) => value + 7;
    }
}
