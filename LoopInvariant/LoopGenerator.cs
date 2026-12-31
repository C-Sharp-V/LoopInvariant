namespace CSharpV.Contracts;

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// Adds the <c>CSharpV.Contracts.Loop</c> class, which states loop invariants and why loops end, to a project that uses C# 14 or later.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class LoopGenerator : IIncrementalGenerator
{
    /// <summary>
    /// The name of the generated file.
    /// </summary>
    public const string HintName = "CSharpV.Contracts.Loop.g.cs";

    /// <summary>
    /// The tool name of the <c>GeneratedCode</c> attribute of the generated class.
    /// </summary>
    public const string ToolName = "C-Sharp-V.LoopInvariant";

    /// <summary>
    /// Gets the version of the <c>GeneratedCode</c> attribute of the generated class: the first three parts of the version of the generator.
    /// </summary>
    public static string ToolVersion { get; } = typeof(LoopGenerator).Assembly.GetName().Version.ToString(3);

    /// <inheritdoc cref="IIncrementalGenerator.Initialize(IncrementalGeneratorInitializationContext)"/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<bool> IsSupportedProvider = context.ParseOptionsProvider.Select(static (options, cancellationToken) => IsSupported(options));
        context.RegisterSourceOutput(IsSupportedProvider, static (context, isSupported) => AddSource(context, isSupported));
    }

    // A cast rather than a pattern: Roslyn runs this generator only for C#, and a pattern would add a branch that cannot be reached.
    private static bool IsSupported(ParseOptions options)
        => ((CSharpParseOptions)options).LanguageVersion >= LanguageVersion.CSharp14;

    private static void AddSource(SourceProductionContext context, bool isSupported)
    {
        if (isSupported)
            context.AddSource(HintName, SourceText.From(LoopSource.GetText(ToolName, ToolVersion), Encoding.UTF8));
    }
}
