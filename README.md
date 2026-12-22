# Flee (Supports Net6.0, Net5.0, Netstandard2.1, Netstandard2.0)

Fast Lightweight Expression Evaluator.

## Project Description

Flee is an expression parser and evaluator for the .NET framework. It allows you to compute the value of string expressions such as sqrt(a^2 + b^2) at runtime. It uses a custom compiler, strongly-typed expression language, and lightweight codegen to compile expressions directly to IL. This means that expression evaluation is extremely fast and efficient.

## Features
* Fast and efficient expression evaluation
* Small, lightweight library
* Compiles expressions to IL using a custom compiler, lightweight codegen, and the DynamicMethod class
* Expressions (and the IL generated for them) are garbage-collected when no longer used
* Does not create any dynamic assemblies that stay in memory
* Backed by a comprehensive suite of unit tests
* Culture-sensitive decimal point
* Fine-grained control of what types an expression can use
* Supports all arithmetic operations including the power (^) operator
* Supports string, char, boolean, and floating-point literals
* Supports 32/64 bit, signed/unsigned, and hex integer literals
* Features a true conditional operator
* Supports short-circuited logical operations
* Supports arithmetic, comparison, implicit, and explicit overloaded operators
* Variables of any type can be dynamically defined and used in expressions
* CalculationEngine: Reference other expressions in an expression and recalculate in natural order
* Expressions can index arrays and collections, access fields and properties, and call functions on various types
* Generated IL can be saved to an assembly and viewed with a disassembler

## Using this fork

This is [Liwoj/Flee](https://github.com/Liwoj/Flee), based on the
[mparlak C# port](https://github.com/mparlak/Flee) of Eugene Ciloci's VB library.
The existing [Flee 2.0.0 NuGet package](https://www.nuget.org/packages/Flee/2.0.0)
is the upstream release. To build this fork from a source checkout, run
`dotnet build src/Flee/Flee.csproj -c Release`.

See the [upstream examples](https://github.com/mparlak/Flee/wiki/Examples)
for expression syntax and usage.

## License

This fork as a whole is distributed under the GNU Lesser General Public
License version 3 only (`LGPL-3.0-only`). See [LICENSE](LICENSE),
[GPL version 3](LICENSES/GPL-3.0.txt) and [NOTICE.md](NOTICE.md) for
attribution, component terms and the source of the changes.
The NuGet package includes these files and the corresponding library
source under `source/src/Flee/`.

## Checking release artifacts

Run these commands from a clean checkout of the intended release commit
in PowerShell 7 with the .NET SDK and Git. Use a fresh output directory.

```powershell
$out = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
dotnet pack src/Flee/Flee.csproj -c Release -p:GeneratePackageOnBuild=false -o $out
git archive --format=zip --output="$out/source.zip" HEAD
$package = Get-ChildItem $out -Filter '*.nupkg' -File
./test/Test-ReleaseArtifacts.ps1 -Package $package.FullName -SourceArchive "$out/source.zip"
```

Check both archives before distributing them. Keep the matching source
archive available with the binary release.
