# C#V Loop Invariant

Loop invariants for the C#V contract verification, written in plain C#.

## Supported platforms

The C#V Loop Invariant package is supported on Windows, Linux and macOS (macOS is untested).

The project platform must be `x64`. `AnyCPU` is *not* supported.

## Setup

1. Install the [Verification][csharpv-verification-setup] package. The loop invariants are checked when your code is verified.

2. Use C# 14 or later. This is the default with the .NET 10 SDK for projects that target .NET 10. For other target frameworks, set the language version in your project file:

```xml
<PropertyGroup>
    <LangVersion>14</LangVersion>
</PropertyGroup>
```

With an earlier language version, the package adds nothing to your project.

3. Reference this package:

```xml
<ItemGroup>
    <PackageReference Include="C-Sharp-V.LoopInvariant" Version="2.0.0">
        <PrivateAssets>all</PrivateAssets>
    </PackageReference>
</ItemGroup>
```

The package contains a source generator, which adds the `internal` static class `CSharpV.Contracts.Loop` to your project. There is no assembly to deploy with your application.

4. Add `using CSharpV.Contracts;` to the files that contain loop invariants.

## Documentation

See the [full documentation][csharpv-loopinvariant-readme] for how to write and use loop invariants.

[csharpv-verification-setup]: https://github.com/C-Sharp-V/Verification/blob/master/README.md#setup
[csharpv-loopinvariant-readme]: https://github.com/C-Sharp-V/LoopInvariant/blob/master/README.md
