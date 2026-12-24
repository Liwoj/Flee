# FleeNext

[![FleeNext on NuGet](https://img.shields.io/nuget/vpre/FleeNext.svg?label=NuGet)](https://www.nuget.org/packages/FleeNext)

FleeNext (Fast Lightweight Expression Evaluator) compiles expressions written
as strings into .NET intermediate language (IL). Compile a formula once, then
evaluate it again as the values of its variables change.

This project continues the [C# port of Flee](https://github.com/mparlak/Flee)
based on Eugene Ciloci's original Visual Basic library.

## Installation

From the directory containing your application's `.csproj`, install the
latest FleeNext package from NuGet, including prerelease versions.

```sh
dotnet add package FleeNext --prerelease
```

To build from source instead, clone [Liwoj/Flee](https://github.com/Liwoj/Flee)
next to your application's project directory and add a project reference
with the .NET 10 SDK.

```sh
dotnet add reference ../Flee/src/Flee/Flee.csproj
```

## Quick start

This C# example calculates the total price of an order. Changing the quantity
updates the result without recompiling the expression.

```csharp
using System;
using System.Globalization;
using Flee.PublicTypes;

var context = new ExpressionContext();
context.Options.ParseCulture = CultureInfo.InvariantCulture;
context.Variables["price"] = 12.50m;
context.Variables["quantity"] = 3;

var total = context.CompileGeneric<decimal>("price * quantity");
Console.WriteLine(total.Evaluate().ToString("F2", CultureInfo.InvariantCulture)); // 37.50

context.Variables["quantity"] = 5;
Console.WriteLine(total.Evaluate().ToString("F2", CultureInfo.InvariantCulture)); // 62.50
```

Set `ParseCulture` before compilation when formulas need consistent decimal
and argument separators across machines. Output formatting is independent
of the expression syntax.

## Features

- Compile to a known result type with `CompileGeneric<T>`, or use
  `CompileDynamic` when the result type is determined by the expression.
- Combine arithmetic, comparisons, short-circuit logic and conditional
  expressions such as `if(quantity >= 10, price * 9 / 10, price)`.
- Access fields, properties, methods, arrays and indexers through the
  expression context.
- Use `CalculationEngine` to recalculate dependent expressions in order.

## Supported frameworks

The package includes builds for .NET 10, .NET 6, .NET 5 and .NET Standard
2.1 and 2.0. We test the .NET 10 build on .NET 10 and 11 (Windows and Linux)
and the .NET Standard 2.0 build on .NET Framework 4.8 (Windows).

FleeNext generates IL at runtime and requires a runtime that supports
dynamic code generation.

## Migrating from Flee 2.0.0

To migrate with NuGet, replace the `Flee` package reference with `FleeNext`.
To build from source, replace it with the project reference above.
In either case, keep your `Flee.*` imports.
Both packages supply `Flee.dll`. Installing both can cause assembly conflicts,
so check transitive dependencies for a second copy as well.

## Security

Use expressions from trusted sources. Expressions can call methods and
access members on objects you expose. Restrict the available types and
variables and treat expression evaluation as code execution.

## License and credits

FleeNext is distributed under the [GNU Lesser General Public License v3.0 only](https://github.com/Liwoj/Flee/blob/master/LICENSE)
(`LGPL-3.0-only`), which incorporates the [GNU GPL v3.0](https://github.com/Liwoj/Flee/blob/master/LICENSES/GPL-3.0.txt).
See [NOTICE.md](https://github.com/Liwoj/Flee/blob/master/NOTICE.md) for
credits, including Per Cederberg's Grammatica runtime, and the original
component licenses.
