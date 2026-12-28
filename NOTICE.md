# Flee licensing and attribution

This distribution of [Liwoj/Flee](https://github.com/Liwoj/Flee) as a whole
uses the GNU Lesser General Public License, version 3 only
(`LGPL-3.0-only`). See [LICENSE](LICENSE) and the incorporated
[GNU GPL version 3](LICENSES/GPL-3.0.txt). The library comes without warranty.
The original terms for individual components remain available to their recipients.

The separately distributed user guide and examples have their own
[documentation licenses](https://github.com/Liwoj/Flee/blob/master/docs/LICENSING.md).

## Flee

- Copyright © Eugene Ciloci 2007. Original Visual Basic library and grammar.
- The C# API comments adapt Eugene Ciloci's original Flee XML documentation
  to the current implementation under the same library terms.
- Copyright © 2022 Flee Contributors. C# port by mparlak and contributors.
- Liwoj/Flee contributors modified the [upstream C# port](https://github.com/mparlak/Flee/tree/f3b4fe20653f8ab13657e136755c1885cf8fde7e)
  on 2026-12-22. Changes cover context cloning and lifetime, member binding,
  IL generation, integer literals, token matching, calculated values, tests
  and packaging. This fork also restores the original notices.

The Flee notices come from the original CodePlex source snapshot, cross-checked
against the 0.9.26.0 source distribution. Both are in `Flee.zip` in the
[Microsoft CodePlex Archive mirror](https://archive.org/details/sylirana_ms_codeplex_zips)
(`tars/mscodeplex-f-2.tar`, project `flee`). Paths in the headers refer to
`sourceCode/sourceCode.zip` inside that archive.

The [VB headers](https://github.com/shoff/Flee/blob/9ac28fb92e03e2e4fa0b1d3479c13dbf5674032e/Lib/PublicTypes/ExpressionContext.vb#L1-L4)
and the [grammar retained in the port](https://github.com/mparlak/Flee/blob/f3b4fe20653f8ab13657e136755c1885cf8fde7e/src/Flee/Parsing/Expression.grammar#L11-L14)
permit LGPL 2.1 or later. The [C# port's README](https://github.com/mparlak/Flee/blob/f3b4fe20653f8ab13657e136755c1885cf8fde7e/README.markdown#L47-L48)
names the LGPL without a version. This fork selects version 3 under
[LGPL 2.1 section 13](https://spdx.org/licenses/LGPL-2.1-or-later.html)
and LGPL 3 section 6. This choice also covers the LGPL 3 terms found
in later versions of the parser runtime.

## Grammatica

Parts of `src/Flee/Parsing` derive from Per Cederberg's Grammatica runtime,
including the tokenizer, parser, syntax tree, look-ahead and regular
expression classes. The C# port combines code from different generations
of the runtime. The restored headers identify the source notices for
that code. The exact revision used by the port is unknown.

The retired `Automaton` and `LookAheadReader` came from the
[earlier C# runtime](https://github.com/cederberg/grammatica/tree/9017e4f5bba50ac8cb5e963907425f10ecf89568/src/csharp/PerCederberg.Grammatica.Runtime).
For the remaining runtime sources, Grammatica changed only the headers
between the [LGPL revision](https://github.com/cederberg/grammatica/tree/eb4a62cd8958a44f29bbf017f025db6af2ce16a0/src/csharp)
and the BSD revision linked below. The fork preserves both attributions.
[`StackParser`](https://github.com/mparlak/Flee/commit/297bf9ae3ea5bed8e6bef726cd848efe946dab96)
is a later adaptation of `RecursiveDescentParser` and credits that source.

- [Earlier runtime distributed with VB Flee](https://github.com/shoff/Flee/tree/9ac28fb92e03e2e4fa0b1d3479c13dbf5674032e/Lib/Parsing/grammatica-1.5.alpha2)
  (LGPL 2.1 or later). Copyright (c) 2003-2005, 2004-2005 Per Cederberg. All rights reserved.
  The 26 VB files credit Eugene Ciloci for the conversion on 24 November 2007.
- [Grammatica v1.5 C# runtime](https://github.com/cederberg/grammatica/tree/5fc58641a6631d481c9dcf2b6accb9f5d8432d2a/src/csharp/PerCederberg.Grammatica.Runtime)
  (LGPL 3 or later). The additional files in the C# port have counterparts
  with the following notices. All rights reserved.
  - `ReaderBuffer`, `TokenStringDFA` — Copyright (c) 2004-2009 Per Cederberg.
  - `TokenMatch`, `TokenNFA` — Copyright (c) 2009 Per Cederberg.
  - `TokenRegExpParser` — Copyright (c) 2003-2009 Per Cederberg.
- On 17 May 2015, Per Cederberg [relicensed Grammatica under BSD](https://github.com/cederberg/grammatica/commit/9b42d5d37a7dd40a8085d20f15215d68310d5b73),
  including these five classes. The [v1.6 release notes](https://github.com/cederberg/grammatica/releases/tag/v1.6)
  published on GitHub on 10 March 2016 describe this change.
  Preserve the [complete BSD notice, conditions and disclaimer](LICENSES/Grammatica.txt)
  with source and binary redistributions. Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

## Corresponding source

The NuGet package contains the library project, source and build inputs in
`source/src/Flee/`. Extract the entire package and run
`dotnet build source/src/Flee/Flee.csproj -c Release -p:GeneratePackageOnBuild=false`
with the .NET SDK and access to the project's NuGet dependencies.
The package repository metadata identifies the source commit. The source
archive for that commit also contains the solution and tests.
