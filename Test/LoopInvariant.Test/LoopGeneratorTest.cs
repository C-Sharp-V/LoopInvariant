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
                    Loop.Invariant(count <= array.Index);
                    Loop.Invariant(list.Index >= 0 && immutable.Index >= 0 && dictionary.Index >= 0 && set.Index >= 0);
                    Loop.Invariant(text.Index >= 0 && span.Index >= 0 && readOnlySpan.Index >= 0);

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
        => Assert.That(LoopGenerator.ToolVersion, Is.EqualTo("1.0.0"));

    [Test]
    public void TestUsageCompiles()
    {
        Compilation Compilation = Generation.Run(Usage, LanguageVersion.CSharp14, out _);

        Assert.That(Generation.GetProblems(Compilation), Is.Empty);
    }

    [Test]
    public void TestIndexBindsToLoop()
    {
        Compilation Compilation = Generation.Run(Usage, LanguageVersion.CSharp14, out _);
        SyntaxTree Tree = Compilation.SyntaxTrees.First();
        SemanticModel Model = Compilation.GetSemanticModel(Tree);
        List<MemberAccessExpressionSyntax> IndexList = [.. Tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>().Where(p => p.Name.Identifier.Text == "Index")];
        List<string> ReceiverList = [.. IndexList.Select(p => GetExtensionReceiver(Model, p))];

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
    public void TestNoIndexOnEnumerable()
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
                        Loop.Invariant(values.Index >= 0);
                    }
                }
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);

        Assert.That(Generation.GetProblems(Compilation).Select(p => p.Id), Is.EqualTo(new List<string>() { "CS9286" }));
    }

    [Test]
    public void TestInvariantIsRemoved()
    {
        const string Source = """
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
                        Loop.Invariant(Fail());

                        i = i + 1;
                    }

                    return i;
                }

                private static bool Fail() => throw new InvalidOperationException();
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
    public void TestIndexThrows(string methodName)
    {
        const string Source = """
            namespace Sample;

            using System;
            using System.Collections.Generic;
            using CSharpV.Contracts;

            public static class Usage
            {
                public static int ReadCollection() => new List<int>().Index;

                public static int ReadString() => "text".Index;

                public static int ReadSpan() => new ReadOnlySpan<int>([1]).Index;
            }
            """;

        Compilation Compilation = Generation.Run(Source, LanguageVersion.CSharp14, out _);
        Assembly Assembly = Generation.Emit(Compilation);
        MethodInfo? Method = Assembly.GetType("Sample.Usage")?.GetMethod(methodName);

        Assert.That(() => Method?.Invoke(null, null), Throws.TypeOf<TargetInvocationException>().With.InnerException.TypeOf<InvalidOperationException>().And.InnerException.Message.EqualTo("Index is defined only in loop invariants."));
    }

    [Test]
    public void TestGeneratedCodeAttribute()
    {
        Compilation Compilation = Generation.Run(Usage, LanguageVersion.CSharp14, out _);
        Assembly Assembly = Generation.Emit(Compilation);
        GeneratedCodeAttribute? Attribute = Assembly.GetType("CSharpV.Contracts.Loop")?.GetCustomAttribute<GeneratedCodeAttribute>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Attribute?.Tool, Is.EqualTo("C-Sharp-V.LoopInvariant"));
        Assert.That(Attribute?.Version, Is.EqualTo("1.0.0"));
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
