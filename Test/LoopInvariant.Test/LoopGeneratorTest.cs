namespace CSharpV.Contracts.Test;

using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

[TestFixture]
internal class LoopGeneratorTest
{
    private const string Usage = """
        namespace Sample;

        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using CSharpV.Contracts;

        internal static class Usage
        {
            public static int Count(int[] array, List<int> list, ImmutableArray<int> immutable, Dictionary<int, int> dictionary, HashSet<int> set, string text, Span<int> span, ReadOnlySpan<int> readOnlySpan)
            {
                int count = 0;
                foreach (int x in array)
                {
                    Loop.Invariant(count <= array.Position);
                    Loop.Invariant(list.Position >= 0 && immutable.Position >= 0 && dictionary.Position >= 0 && set.Position >= 0);
                    Loop.Invariant(text.Position >= 0 && span.Position >= 0 && readOnlySpan.Position >= 0);

                    count = count + 1;
                }

                return count;
            }
        }
        """;

    [Test]
    [TestCase(LanguageVersion.CSharp14)]
    [TestCase(LanguageVersion.Latest)]
    [TestCase(LanguageVersion.Preview)]
    public void TestGeneratesFromCSharp14(LanguageVersion version)
    {
        _ = Generation.Run(Usage, version, out GeneratorDriverRunResult RunResult);
        GeneratedSourceResult Source = RunResult.Results.Single().GeneratedSources.Single();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(RunResult.Diagnostics, Is.Empty);
        Assert.That(Source.HintName, Is.EqualTo("CSharpV.Contracts.Loop.g.cs"));
        Assert.That(Source.SourceText.ToString(), Is.EqualTo(LoopSource.GetText(LoopGenerator.ToolName, LoopGenerator.ToolVersion)));
    }

    [Test]
    [TestCase(LanguageVersion.CSharp13)]
    [TestCase(LanguageVersion.CSharp7_3)]
    public void TestGeneratesNothingBeforeCSharp14(LanguageVersion version)
    {
        _ = Generation.Run(Usage, version, out GeneratorDriverRunResult RunResult);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(RunResult.Diagnostics, Is.Empty);
        Assert.That(RunResult.GeneratedTrees, Is.Empty);
    }

    [Test]
    public void TestToolVersion()
        => Assert.That(LoopGenerator.ToolVersion, Is.EqualTo("2.1.0"));

    [Test]
    public void TestUsageCompiles()
    {
        Compilation Compilation = Generation.Run(Usage, LanguageVersion.CSharp14, out _);

        Assert.That(Generation.GetProblems(Compilation), Is.Empty);
    }

    [Test]
    public void TestPositionBindsToLoop()
    {
        Compilation Compilation = Generation.Run(Usage, LanguageVersion.CSharp14, out _);
        SyntaxTree Tree = Compilation.SyntaxTrees.First();
        SemanticModel Model = Compilation.GetSemanticModel(Tree);
        List<MemberAccessExpressionSyntax> PositionList = [.. Tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>().Where(p => p.Name.Identifier.Text == "Position")];
        List<string> ReceiverList = [.. PositionList.Select(p => GetExtensionReceiver(Model, p))];

        Assert.That(ReceiverList, Is.EqualTo(new List<string>()
        {
            "System.ReadOnlySpan<T>",
            "System.Collections.Generic.IReadOnlyCollection<T>",
            "System.Collections.Generic.IReadOnlyCollection<T>",
            "System.Collections.Generic.IReadOnlyCollection<T>",
            "System.Collections.Generic.IReadOnlyCollection<T>",
            "string",
            "System.ReadOnlySpan<T>",
            "System.ReadOnlySpan<T>",
        }));
    }

    [Test]
    public void TestPositionWithLinq()
    {
        const string Source = """
            namespace Sample;

            using System.Collections.Generic;
            using System.Linq;
            using CSharpV.Contracts;

            internal static class Usage
            {
                public static int Run(int[] array, List<int> list, string text)
                {
                    int count = 0;
                    foreach (int x in array)
                    {
                        Loop.Invariant(count <= array.Position && list.Position >= 0 && text.Position >= 0);
                        Loop.Invariant(array.Take(count).All(y => y >= 0));

                        count = count + 1;
                    }

                    return count;
                }
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);

        Assert.That(Generation.GetProblems(Compilation), Is.Empty);
    }

    [Test]
    public void TestNoPositionOnEnumerable()
    {
        const string Source = """
            namespace Sample;

            using System.Collections.Generic;
            using CSharpV.Contracts;

            internal static class Usage
            {
                public static void Run(IEnumerable<int> values)
                {
                    foreach (int x in values)
                    {
                        Loop.Invariant(values.Position >= 0);
                    }
                }
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);

        Assert.That(Generation.GetProblems(Compilation).Select(p => p.Id), Is.EqualTo(new List<string>() { "CS9286" }));
    }

    [Test]
    [TestCase("i", true)]
    [TestCase("i, j", true)]
    [TestCase("i, j, big, small", true)]
    [TestCase("(long)i + j", true)]
    [TestCase("", false)]
    [TestCase("real", false)]
    [TestCase("huge", false)]
    public void TestDecreasesArguments(string arguments, bool isAccepted)
    {
        string Source = $$"""
            namespace Sample;

            using CSharpV.Contracts;

            internal static class Usage
            {
                public static void Run(int i, int j, long big, byte small, double real, ulong huge)
                {
                    while (i > 0)
                    {
                        Loop.Decreases({{arguments}});

                        i = i - 1;
                    }
                }
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);

        Assert.That(Generation.GetProblems(Compilation), isAccepted ? Is.Empty : Is.Not.Empty);
    }

    [Test]
    [TestCase("Invariant(Fail() > 0)")]
    [TestCase("Decreases(Fail())")]
    [TestCase("Decreases(i, Fail(), Fail())")]
    public void TestCallIsRemoved(string call)
    {
        string Source = $$"""
            namespace Sample;

            using System;
            using CSharpV.Contracts;

            public static class Usage
            {
                public static int Run()
                {
                    int i = 0;
                    while (i < 3)
                    {
                        Loop.{{call}};

                        i = i + 1;
                    }

                    return i;
                }

                private static int Fail() => throw new InvalidOperationException();
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);
        Assembly Assembly = Generation.Emit(Compilation);
        MethodInfo? Run = Assembly.GetType("Sample.Usage")?.GetMethod("Run");

        Assert.That(Run?.Invoke(null, null), Is.EqualTo(3));
    }

    [Test]
    [TestCase("ReadCollection")]
    [TestCase("ReadString")]
    [TestCase("ReadSpan")]
    public void TestPositionThrows(string methodName)
    {
        const string Source = """
            namespace Sample;

            using System;
            using System.Collections.Generic;
            using CSharpV.Contracts;

            public static class Usage
            {
                public static int ReadCollection() => new List<int>().Position;

                public static int ReadString() => "text".Position;

                public static int ReadSpan() => new ReadOnlySpan<int>([1]).Position;
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);
        Assembly Assembly = Generation.Emit(Compilation);
        MethodInfo? Method = Assembly.GetType("Sample.Usage")?.GetMethod(methodName);

        Assert.That(() => Method?.Invoke(null, null), Throws.TypeOf<TargetInvocationException>().With.InnerException.TypeOf<InvalidOperationException>().And.InnerException.Message.EqualTo("Position is defined only in loop invariants."));
    }

    [Test]
    public void TestGeneratedCodeAttribute()
    {
        Compilation Compilation = Generation.Run(Usage, LanguageVersion.CSharp14, out _);
        Assembly Assembly = Generation.Emit(Compilation);
        GeneratedCodeAttribute? Attribute = Assembly.GetType("CSharpV.Contracts.Loop")?.GetCustomAttribute<GeneratedCodeAttribute>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Attribute?.Tool, Is.EqualTo("C-Sharp-V.LoopInvariant"));
        Assert.That(Attribute?.Version, Is.EqualTo("2.1.0"));
    }

    private static string GetExtensionReceiver(SemanticModel model, MemberAccessExpressionSyntax access)
    {
        if (model.GetSymbolInfo(access).Symbol is not IPropertySymbol Property)
            return string.Empty;

        INamedTypeSymbol Extension = Property.OriginalDefinition.ContainingType;

        return Extension.ContainingType?.ToDisplayString() == "CSharpV.Contracts.Loop"
            ? Extension.ExtensionParameter?.Type.ToDisplayString() ?? string.Empty
            : string.Empty;
    }
}
