namespace CSharpV.Contracts.Test;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using NUnit.Framework;

internal static class Generation
{
    private static readonly List<MetadataReference> References = [.. GetPlatformAssemblies().Select(p => MetadataReference.CreateFromFile(p))];

    public static Compilation Run(string source, LanguageVersion version, out GeneratorDriverRunResult RunResult)
    {
        CSharpParseOptions ParseOptions = new(version);
        SyntaxTree Tree = CSharpSyntaxTree.ParseText(source, ParseOptions);
        CSharpCompilationOptions Options = new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);
        CSharpCompilation Compilation = CSharpCompilation.Create("TestAssembly", [Tree], References, Options);
        GeneratorDriver Driver = CSharpGeneratorDriver.Create([new LoopGenerator().AsSourceGenerator()], parseOptions: ParseOptions);

        Driver = Driver.RunGeneratorsAndUpdateCompilation(Compilation, out Compilation OutputCompilation, out _);
        RunResult = Driver.GetRunResult();

        return OutputCompilation;
    }

    public static List<Diagnostic> GetProblems(Compilation compilation)
        => [.. compilation.GetDiagnostics().Where(p => p.Severity >= DiagnosticSeverity.Warning)];

    public static Assembly Emit(Compilation compilation)
    {
        using MemoryStream Stream = new();
        EmitResult Result = compilation.Emit(Stream);

        Assert.That(Result.Diagnostics, Is.Empty);

        return Assembly.Load(Stream.ToArray());
    }

    private static string[] GetPlatformAssemblies()
        => AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string Paths ? Paths.Split(Path.PathSeparator) : [];
}
