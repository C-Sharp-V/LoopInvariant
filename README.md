# C#V Loop Invariant

[![Build status](https://ci.appveyor.com/api/projects/status/37kb2qp8gw2hp6i8?svg=true)](https://ci.appveyor.com/project/dlebansais/loopinvariant)
[![codecov](https://codecov.io/gh/C-Sharp-V/LoopInvariant/graph/badge.svg?token=OpLEux8orO)](https://codecov.io/gh/C-Sharp-V/LoopInvariant)
[![CodeFactor](https://www.codefactor.io/repository/github/c-sharp-v/loopinvariant/badge)](https://www.codefactor.io/repository/github/c-sharp-v/loopinvariant)
[![Mutation testing badge](https://img.shields.io/endpoint?style=flat&url=https%3A%2F%2Fbadge-api.stryker-mutator.io%2Fgithub.com%2FC-Sharp-V%2FLoopInvariant%2Fmaster)](https://dashboard.stryker-mutator.io/reports/github.com/C-Sharp-V/LoopInvariant/master)
[![NuGet](https://img.shields.io/nuget/v/C-Sharp-V.LoopInvariant.svg)](https://www.nuget.org/packages/C-Sharp-V.LoopInvariant)

Use the C#V Loop Invariant package in your project to write loop invariants for the C#V contract verification. Loop invariants are written in plain C#, with calls of a small helper class that this package adds to your project, and the code compiles with the regular C# compiler.

Without invariants, the verifier knows nothing about the variables that a loop assigns, in the body and after the loop. A postcondition that depends on what the loop computed, such as a count, or the absence of overflow of a counter, cannot be proved, even when it holds. Invariants are optional: a loop without them is verified as before.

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

3. Reference the package:

```xml
<ItemGroup>
    <PackageReference Include="C-Sharp-V.LoopInvariant" Version="2.1.0">
        <PrivateAssets>all</PrivateAssets>
    </PackageReference>
</ItemGroup>
```

The package contains a source generator, which adds the `internal` static class `CSharpV.Contracts.Loop` to your project. There is no assembly to deploy with your application.

4. Add `using CSharpV.Contracts;` to the files that contain loop invariants.

## Usage

### Writing an invariant

An invariant is a call of `Loop.Invariant`, with a boolean condition:

```cs
for (int i = 0; i < n; i++)
{
    Loop.Invariant(0 <= i && i <= n);
    Loop.Invariant(sum == i);

    sum = sum + 1;
}
```

The condition follows the same rules as the conditions of preconditions and postconditions (see the [Verification][csharpv-verification-usage] package).

`Loop.Invariant` has no effect at runtime: the compiler removes the calls, including the evaluation of their condition, so an invariant costs nothing in your application.

### Where to put invariants

| Loop | Place of the invariants |
|---|---|
| `while`, `for` and `foreach` | The first statements of the body |
| `do` | The last statements of the body |

The body must be a block, with braces. A loop can have several invariants, one after the other: each is checked separately. A call of `Loop.Invariant` at any other place is reported as an error.

### What an invariant means

An invariant must hold each time the condition of the loop is evaluated:
+ For `while`, `for` and `foreach`, before the first iteration and after each iteration, including the last one.
+ For `do`, after each iteration: the invariant doesn't need to hold before the first iteration.

The verifier checks that the invariant holds at these points. In the body and after the loop, it knows that the invariant held when the condition was evaluated, and nothing more about the variables that the loop assigns.

The invariant is only the condition of the call, not the condition combined with the condition of the loop. Although the call is placed where the condition of the loop is true, the invariant must also hold when the loop exits. In `for (int i = 0; i < n; i++)`, the invariant is `i <= n`, not `i < n`, which is false after the last `i++`.

A `break` statement needs no invariant: the invariants are not checked when the loop exits with `break`. A `continue` statement goes to the evaluation of the condition, where the invariants are checked.

### The position in a `foreach` loop

In a `foreach` loop, the invariant often depends on the number of elements already processed, which C# gives no name to. Write it as `<collection>.Position`, where `<collection>` is the collection of the loop:

```cs
foreach (int x in values)
{
    Loop.Invariant(0 <= count && count <= values.Position);

    if (x > 0)
        count = count + 1;
}
```

`values.Position` is a position in `values`, from 0, which is also the number of elements of `values` that the loop has processed before the current iteration:
+ In the invariants of the loop, this is the position of the next element, and the number of completed iterations: 0 before the first iteration, and the number of elements after the last one.
+ In the body, including in the invariants of a nested loop, it is the position of the current element: the current element is not counted until its iteration completes.

You don't have to state that `0 <= values.Position` and that `values.Position` is at most the number of elements of the collection: the verifier knows it. For a collection such as `List<T>`, the number of elements is also its `Count`.

`Position` is available on the collections that a `foreach` loop supports: arrays, `string`, `ReadOnlySpan<T>`, `Span<T>`, and collections that implement `IReadOnlyCollection<T>`, such as `List<T>`, `ImmutableArray<T>`, `Dictionary<TKey, TValue>` or `HashSet<T>`. It is not available on `IEnumerable<T>`: an `IEnumerable<T>` parameter used as a sequence has no `Position`.

If the type of the collection has its own member named `Position`, C# uses that member instead, and it is not the position in the loop.

`Position` can only be used in the condition of an invariant, and it has no value at runtime: never use it elsewhere.

#### Writing the collection

`<collection>` is not evaluated: it only designates the loop. It must be written as a name or as a chain of member accesses with no evaluation in it, such as `values`, `this.values`, `order.Lines` or `row.Cells`. It starts with a local variable, a parameter, `this`, a field or a property, followed by fields or properties. A method call, an element access such as `lists[0]`, an operator or any other expression is reported as an error.

The collection of `Position` and that of the `foreach` statement must designate the same variables, fields and properties, in the same order, but `this.` can be added or left out: `values.Position` and `this.values.Position` are the same.

#### Nested loops

In nested loops, each loop has its own position, and an invariant can use the position in any enclosing `foreach` loop. If several enclosing loops have the same collection, `Position` designates the innermost one.

```cs
/// <precondition cref="ArgumentException" condition="table.Rows.Count &lt;= 1000 &amp;&amp; table.Columns.Count &lt;= 1000"/>
/// <postcondition condition="result == (long)table.Rows.Count * table.Columns.Count"/>
int CountCells(Table table)
{
    int count = 0;
    foreach (Row row in table.Rows)
    {
        Loop.Invariant(count == table.Rows.Position * table.Columns.Count);

        foreach (Column column in table.Columns)
        {
            Loop.Invariant(count == table.Rows.Position * table.Columns.Count + table.Columns.Position);

            count = count + 1;
        }
    }

    return count;
}
```

In the inner invariant, `table.Rows.Position` is the position of the current row, and `table.Columns.Position` the number of columns already counted in that row.

### Proving that a loop ends

The verifier proves that every loop ends. It finds the reason by itself for most loops, such as `for (int i = 0; i < n; i++)`, and reports an error when it cannot.

You can help the verifier using `Loop.Decreases`, and a value that decreases in each iteration:

```cs
while (left > 0 || right > 0)
{
    Loop.Invariant(left >= 0 && right >= 0);
    Loop.Decreases((long)left + right);

    if (left > 0)
        left--;
    else
        right--;
}
```

In the example above only one of the two variables decreases in each iteration, so neither of them proves alone that the loop ends. Their sum does. If the value can be too large for an `int`, convert one of its operands, as with `(long)left` here.

The value is an integer, and in each iteration:
+ It is at least 0 at the start of the iteration. This is usually known from the condition of the loop, or from an invariant.
+ It is lower at the end of the iteration. It can be negative after the last one.

An iteration that ends with `break` has nothing to prove.

If the condition of the loop calls a method, or reads something that changes by itself such as the time of a `Stopwatch`, the verifier doesn't know in the body that the condition was true. Test it in the body instead, with `break`: `while (true) { Loop.Decreases(i); if (i <= 0 || watch.Elapsed >= limit) break; ... }`.

Similarly to `Loop.Invariant`, `Loop.Decreases` has no effect at runtime. Write it once per loop, after the invariants.

Using `Loop.Decreases` in a `foreach` loop is an error, since such a loop always ends.

#### Several values

Sometimes one value decreases while another starts again. Write both values, the one that starts again last:

```cs
while (row > 0 || column > 0)
{
    Loop.Invariant(row >= 0 && column >= 0);
    Loop.Decreases(row, column);

    if (column > 0)
    {
        column--;
    }
    else
    {
        row--;
        column = 5;
    }
}
```

The values are compared in order: in each iteration, `row` decreases, or `row` doesn't change and `column` decreases. Here `row + column` would be refused, since it increases when `row` decreases.

### Variables an invariant can use

An invariant is checked when the condition of the loop is evaluated, where the variables declared in the body don't exist. An invariant cannot use:
+ The iteration variable of its `foreach` loop, because the invariant is checked between two elements, before the first one and after the last one, when there is no current element.
+ A local variable declared in the body of a `do` loop, before the invariants. This restriction comes from the way the invariant is implemented, and could be lifted in the future.
+ A pattern variable declared in the condition of the loop, such as `n` in `while (o is Node n)`, because the invariant is checked before the condition is evaluated: the first time, `n` has no value, and the following times, it still holds the value of the previous iteration.

The same rules apply to the values of `Loop.Decreases`.

An invariant can use the variables declared before the loop, including those declared in the body of an enclosing loop, and the iteration variable of an enclosing `foreach` loop. Store a value that the invariant needs in a variable declared before the loop.

## Examples

All examples have `using System;` and `using CSharpV.Contracts;`.

A `for` loop:

```cs
/// <precondition cref="ArgumentException" condition="n >= 0"/>
/// <postcondition condition="result == n"/>
int Count(int n)
{
    int sum = 0;
    for (int i = 0; i < n; i++)
    {
        Loop.Invariant(0 <= i && i <= n);
        Loop.Invariant(sum == i);

        sum = sum + 1;
    }

    return sum;
}
```

A `while` loop, whose invariant also proves that `sum` doesn't overflow:

```cs
/// <precondition cref="ArgumentException" condition="n >= 0 &amp;&amp; n &lt; 1000"/>
/// <postcondition condition="result == 2 * n"/>
int Double(int n)
{
    int i = 0;
    int sum = 0;
    while (i < n)
    {
        Loop.Invariant(0 <= i && i <= n);
        Loop.Invariant(sum == 2 * i);

        sum = sum + 2;
        i = i + 1;
    }

    return sum;
}
```

A `do` loop, whose invariant is false when the loop starts, since `i` is 0, but true each time the condition is evaluated:

```cs
/// <postcondition condition="result >= 1"/>
int AtLeastOnce(int n)
{
    int i = 0;
    do
    {
        i = i + 1;

        Loop.Invariant(1 <= i);
    }
    while (i < n);

    return i;
}
```

A `foreach` loop, with `Position`:

```cs
/// <postcondition condition="result >= 0 &amp;&amp; result &lt;= values.Count"/>
int CountPositive(List<int> values)
{
    int count = 0;
    foreach (int x in values)
    {
        Loop.Invariant(0 <= count && count <= values.Position);

        if (x > 0)
            count = count + 1;
    }

    return count;
}
```

A `while` loop that merges two sorted arrays, whose end cannot be proved without `Loop.Decreases`:

```cs
/// <precondition cref="ArgumentException" condition="first.Length &lt;= 1000 &amp;&amp; second.Length &lt;= 1000"/>
int[] Merge(int[] first, int[] second)
{
    int[] merged = new int[first.Length + second.Length];
    int i = 0;
    int j = 0;

    while (i < first.Length || j < second.Length)
    {
        Loop.Invariant(0 <= i && i <= first.Length);
        Loop.Invariant(0 <= j && j <= second.Length);
        Loop.Decreases(first.Length - i + second.Length - j);

        if (j == second.Length || (i < first.Length && first[i] <= second[j]))
        {
            merged[i + j] = first[i];
            i++;
        }
        else
        {
            merged[i + j] = second[j];
            j++;
        }
    }

    return merged;
}
```

## Errors

The following uses are reported as unsupported features when the code is verified:

| Code | Error |
|---|---|
| CAWD6011 | A call of `Loop.Invariant` or `Loop.Decreases` that is not among the first statements of the body of a `while`, `for` or `foreach` loop, or the last statements of the body of a `do` loop, or a body that is not a block |
| CAWD6012 | `Position` outside the condition of an invariant |
| CAWD6013 | `Position` on an expression that is not a name or a chain of member accesses, or that is not the collection of an enclosing `foreach` loop |
| CAWD6014 | An invariant, or a value of `Loop.Decreases`, that uses a variable that doesn't exist yet when it is checked |
| CAWD6016 | A second call of `Loop.Decreases` in the same loop, a call in a `foreach` loop, a call with an array instead of several values, or a value whose type is not an integer type, such as `char` |

An invariant that doesn't hold is reported as a verification error, on the invariant. A value that doesn't decrease, or that has no lower bound, is reported on the call of `Loop.Decreases`.

## Specification

The exact rules of the translation of loop invariants are in the [specification of the CAWD Translation Library][cawd-translation-specification].

[csharpv-verification-setup]: https://github.com/C-Sharp-V/Verification/blob/master/README.md#setup
[csharpv-verification-usage]: https://github.com/C-Sharp-V/Verification/blob/master/README.md#usage
[cawd-translation-specification]: https://github.com/C-Sharp-V/CawdTranslation/blob/master/Doc/CAWD-TranslationLibrary-Specifications.md#loop-invariants
