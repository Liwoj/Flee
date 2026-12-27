# C# style for Flee

Use PowerShell 7.4+ and the .NET 11 SDK from the repository root.
Rider and other EditorConfig-aware editors can use the root configuration
without a plugin. The CLI is the reference for blocking checks.

```powershell
./tools/Format-CSharp.ps1                   # Fix changed and new C# working files
./tools/Format-CSharp.ps1 -Check            # Check those files without editing
./tools/Format-CSharp.ps1 -All -Check       # Same check as CI, all tracked C# files
./tools/Format-CSharp.ps1 -All              # Deliberate repository-wide cleanup
```

Both Windows and Ubuntu C# style checks must pass before merging into master.
Run the formatter before committing and review the diff before staging.
An empty selection skips the SDK entirely. Project-aware
checks may need NuGet restore. Use the formatter only on trusted checkouts.

To trace a line through the style migration, run
`git blame --ignore-revs-file .git-blame-ignore-revs -- path/to/File.cs`.
Preserve the listed commit IDs when merging the migration PR.

## What runs

- **Check** identifies rules covered in whole or part by the CLI. All selected
  sources except generated designers get SDK whitespace formatting and a file
  boundary check. The library, NUnit suites, shared test sources and benchmarks
  also get project-aware style checks. Standalone documentation examples,
  migration programs and package consumers get whitespace checks only so their
  imports and bindings stay independent of the test harness.
- **Editor** identifies additional layout preferences. Reformatting engines
  differ, particularly around wrapping and blank lines. Preserve intentional
  layout when the CLI accepts it.
- **Suggest** identifies nonblocking choices. Review changes in context.
- **Guide** identifies design and review conventions for authors and agents.

[The script](../../tools/Format-CSharp.ps1) lists the blocking diagnostics.
Only the net10.0 workspace is used to avoid conflicting multi-target fixes.
Unused imports (IDE0005) are advisory. A using directive that appears unused
on this target can be essential to another one.
Review conditional branches and test the other targets after changes.
The CLI checks formatter output, not every warning offered by an IDE.
Preserve existing public contracts, exact literal values and external names.
Keep the named regions used by the documentation site.

## Syntax and declarations

1. **Check** Always brace control-flow bodies, including early exits. Keep ordinary else-if chains. See 61 for consecutive using statements.
2. **Check** Use `var` when the type is apparent, such as a named constructor. Spell out built-in types and types hidden by calls or property access. Allow required inference.
3. **Suggest** Use target-typed `new()` in explicitly typed declarations. Prefer `var item = new Item();` for locals. Name constructors in returns and arguments. See 30 for collections.
4. **Check** Use file-scoped namespaces where legal. Preserve name resolution.
5. **Check** Place imports outside the namespace, System first, sorted without blank group separators. Remove unused imports after checking all targets. Guard target-specific imports with the same conditional as their uses.
6. **Guide** Disable SDK implicit imports. Curate a small GlobalUsings.cs per project. Keep production Flee namespaces local. Consider NUnit in tests. Keep standalone samples self-contained.
7. **Check** Omit `this.` except when needed to disambiguate or preserve binding.
8. **Suggest** Private and internal instance fields use `_camelCase`, static fields `s_camelCase`, constants PascalCase. Constants take precedence over static rules.
9. **Suggest** Use expression-bodied properties for one-line expressions only.
10. **Suggest** Apply the same rule to methods.
11. **Check** Use block-bodied constructors.
12. **Suggest** Allow expression-bodied accessors only for one-line expressions. See 52 for layout.
13. **Guide** Prefer ordinary constructors. Allow positional records and record structs. Disable suggestions to convert classes to primary constructors.
14. **Check** Use C# type keywords in declarations, static access and typeof expressions.
15. **Check** Specify accessibility wherever applicable except ordinary interface members. Preserve implicit requirements for explicit implementations.
16. **Suggest** Mark fields readonly when possible. Check mutation, value-type behavior and reflection before migration. Readonly references can still point to mutable objects.
17. **Suggest** Prefer auto-properties. Review reflection and serialization before removing a backing field.
18. **Guide** Require mandatory data through constructors and get-only properties. Prefer init for optional initialization where supported. Preserve mutable contracts and existing public setters.
19. **Suggest** Prefer C# 14 `field` for custom accessors when only the property needs storage and the project supports it. Keep explicit storage if other code needs direct access.
20. **Suggest** Use `is null` and `is not null`. Preserve intentional overloaded equality.
21. **Suggest** Combine type checks and casts with patterns, including `is not T value`. Keep as-casts when a nullable result is intended.
22. **Suggest** Use switch expressions for simple mappings and statements for complex branches.
23. **Suggest** Allow simple conditional expressions, including multiline forms. Avoid nesting them.
24. **Suggest** Prefer ?? and ??= including fallback chains. Preserve synchronization and evaluation order.
25. **Guide** Keep Utility.AssertNotNull for argument validation. Prefer ?? throw for other missing required results. Evaluate guard helpers separately.
26. **Suggest** Prefer ?. and ?[] for expected absence. Preserve failures for invalid states.
27. **Suggest** Prefer object initializers even for one assignment when semantics permit.
28. **Suggest** Prefer collection initializers over consecutive Add calls when equivalent.
29. **Guide** Prefer dictionary entries `{ key, value }` so duplicate keys fail. Use indexer assignments for intentional replacement.
30. **Suggest** Use collection expressions with an existing explicit target type, including returns. Preserve var plus constructors or inferred arrays for locals. Check concrete type, allocation and overload selection.
31. **Editor** Add a trailing comma to multiline lists where legal, including enums and switch expressions. Omit it on one line.
32. **Suggest** Prefer default over default(T) where inference and overload resolution allow.
33. **Suggest** Use nameof for C# symbols. Preserve external names, expression source and test inputs.
34. **Guide** Prefer interpolation. Keep resource templates, explicit cultures, constant concatenation and incremental builders where appropriate.
35. **Guide** Prefer raw literals for embedded quotes and multiline text. Keep ordinary escapes and verbatim paths where clearer. Preserve exact whitespace.
36. **Guide** Use static lambdas selectively to prevent unintended captures. Avoid mandating them throughout LINQ.
37. **Check** Mark capture-free local functions static where supported.
38. **Suggest** Prefer static private methods when instance state is unused. Preserve delegate contracts, reflection and public API.
39. **Suggest** Prefer method groups over forwarding lambdas when equally clear and equivalent in binding and evaluation timing.
40. **Guide** Prefer LINQ method syntax. Allow query syntax for complex joins, multiple sources and let bindings.

## Layout

41. **Editor** Keep short chains of one or two calls inline. Prefer splitting longer chains. Always split around multiline lambdas. Put each chained call on a new line with a leading dot and one extra indent.
42. **Editor** Aim for 120 columns. Allow justified exceptions for URLs, expressions and literals.
43. **Editor** Keep up to three call arguments inline when they fit. Split four or more regardless of width. When split, break after the opening parenthesis, indent each argument one level and close after the last.
44. **Editor** Use the same threshold and layout for declarations, including constructors, delegates, local functions and interface methods.
45. **Editor** Start : base(...) and : this(...) on a new line indented one level. Apply 43 to the arguments.
46. **Editor** Start each generic where clause on a new line indented one level.
47. **Editor** Keep the base type and interfaces inline up to 120 columns without a count limit. Otherwise use one item per line.
48. **Editor** Start continuation lines with the operator, including &&, ||, ??, ? and :.
49. **Suggest** Parenthesize mixed precedence explicitly, including arithmetic. Avoid redundant outer parentheses.
50. **Check** Allman braces. Put else, catch and finally on new lines. See the compact forms below.
51. **Editor** Put the opening and closing braces of empty blocks on separate lines.
52. **Editor** Keep auto-properties inline. Put custom accessors on separate lines, including field-backed accessors. See 9 and 12.
53. **Editor** Separate members by one blank line. Group related fields without blank lines within a group.
54. **Editor** Separate logical phases and argument checks. Leave one blank line before return, throw, break and continue unless first in the block or switch section. No blank lines just inside braces or consecutive blank lines. Keep attached comments with their statements.
55. **Guide** Order constants, static fields, instance fields, static constructor, constructors, finalizer, events, properties, indexers, operators, methods and nested types. Within groups prefer public, internal, protected, private, then logical order. Preserve initialization dependencies. Avoid alphabetical reordering.
56. **Guide** Avoid organizational regions without substituting banner comments. Preserve functional regions such as documentation snippet boundaries.
57. **Guide** Match file names to primary types. Give public top-level types separate files. Allow closely related small helpers and test fixtures alongside their main type.
58. **Guide** Prefer private nested types for one owner, file-local types for helpers shared within one file where legal, internal types across files. Check metadata consumers.
59. **Suggest** Prefer sealed for internal and private classes without subclasses. Decide public inheritance deliberately.
60. **Suggest** Use using declarations, including await using, when disposal at scope exit is appropriate. Keep explicit blocks for shorter lifetimes.
61. **Guide** Stack consecutive using statements over one shared block without intermediate braces.
62. **Guide** Brace switch sections declaring locals. Keep simple sections unbraced and share one block across labels with a common body.
63. **Editor** Separate switch sections by a blank line. Keep consecutive labels together and switch expression arms compact.
64. **Editor** Keep one short property assignment inline. Split multiple assignments and nested initializers, including anonymous objects.
65. **Editor** Keep simple collections inline up to 120 columns regardless of count. Split dictionaries, complex items and nested initializers. Apply 31.
66. **Editor** Place each attribute on its own line. Keep parameter attributes with the parameter.
67. **Suggest** Omit the Attribute suffix at usage sites where unambiguous. Keep full names in declarations and type references.
68. **Check** No inner padding in parentheses or square brackets. Use spaces inside inline braces.
69. **Check** Space binary operators on both sides. Keep unary operators, increments, decrements and member access tight.
70. **Editor** Do not vertically align declarations, assignments, dictionaries or switch arms using extra spaces.
71. **Check** Use four spaces per indent and continuation level. Set tab width to four.
72. **Check** Use LF for all C# files in EditorConfig and Git attributes. Preserve Source Link blob identity.
73. **Check** Use UTF-8 without BOM. Check generators before normalizing their output.
74. **Check** Remove trailing spaces, tabs and whitespace-only indentation. No outer blank lines. End nonempty files with exactly one LF. Protect literal contents, including raw and verbatim strings.
75. **Check** Prefer the SDK's standard C# modifier order. Align Rider with it.

## Naming, literals and documentation

76. **Guide** Use T for a single general parameter and descriptive T-prefixed names for multiple parameters or when informative. Preserve existing public names.
77. **Guide** Capitalize two-letter acronyms such as IL and IO, except Id. Treat longer acronyms as words, e.g. Xml, Url, Api and Ast. Lowercase the initial acronym in camelCase.
78. **Guide** Use natural positive boolean predicates without compulsory prefixes. Avoid double negatives.
79. **Guide** Name arguments for bool and null literals and ambiguous values. Skip obvious or redundant names.
80. **Guide** Use PascalCase enum members without prefixes. Use singular enum names and plural flag sets with None = 0. Avoid Enum and Flags suffixes.
81. **Guide** Explicitly number public and contract-sensitive enum values. Preserve existing values. Prefer bit shifts for individual flags. Allow implicit numbering for internal implementation details.
82. **Guide** Group decimal digits in threes from five digits onward. Group hex digits in fours and bits in fours or eights. Respect identifiers, years and expression test data.
83. **Guide** Use uppercase suffixes, hex digits and E for exponents. Keep 0x and 0b lowercase.
84. **Guide** Omit redundant suffixes only when arithmetic, overloads, boxing and tested types are unchanged.
85. **Guide** Write identifiers, comments, XML documentation and test descriptions in English. Preserve localized resources and intentional test inputs.
86. **Guide** Explain rationale, invariants, compatibility, runtime behavior, synchronization and IL details. Preserve useful historical context. Avoid narrating obvious code.
87. **Guide** Prefer standalone // comments with one space, aligned with the code and immediately above it. Use complete punctuated sentences for prose. Allow concise inline annotations such as IL stack states. Avoid banners and commented-out code.
88. **Guide** Document public and protected API, including constructors, operators, enum members, parameters, return values and significant exceptions. Document internals selectively. Address missing API documentation separately.
89. **Editor** Use multiline summary, remarks and example elements. Keep short remaining tags inline. Wrap longer descriptions around 120 columns.
90. **Guide** Use semantic XML tags such as see with cref or langword, paramref, typeparamref, c, code and para. Distinguish C# references from Flee expressions.
91. **Guide** Prefer `<inheritdoc />` with implementation-specific additions. Supply cref for ambiguous or alternative sources. Verify packaged documentation separately.

## Tests and enforcement

92. **Guide** Name tests MethodName_Scenario_ExpectedResult or Feature_Scenario_ExpectedResult. Avoid bulk renaming historical tests.
93. **Guide** Separate Arrange, Act and Assert with blank lines and no redundant headings. Allow combined Act and Assert for exceptions.
94. **Guide** Parameterize equivalent scenarios with independently identifiable cases. Use separate data sources for complex inputs and avoid branching on test data.
95. **Guide** Verify one logical scenario per test with as many related assertions as needed.
96. **Guide** Name test classes after the subject or feature with a Tests suffix and match the file name.
97. **Guide** Prefer local setup. Extract factories returning fresh instances for repeated complex initialization. Reserve shared setup for genuine lifecycle needs.
98. **Guide** Set culture explicitly when it affects the outcome. Keep tests of defaults possible and restore any ambient culture changes.
99. **Guide** Assert exception type and relevant structured properties. Check exact messages only when testing wording or a guaranteed contract.
100. **Guide** Block formatting and verified unambiguous style violations. Keep contextual changes advisory and design decisions in review. Start with the SDK and existing dependencies. Require no new editor plugins.

## Examples of interacting rules

```csharp
private readonly List<string> _names = [];

public bool Contains(string name) => _names.Contains(name);

private static int CountMatches(
    IEnumerable<string> names,
    string prefix,
    StringComparison comparison,
    int limit)
{
    int matches = names
        .Where(name => name.StartsWith(prefix, comparison))
        .Take(limit)
        .Count();

    return matches;
}
```

Even a short four-argument call wraps. Three arguments can stay inline.

```csharp
int count = CountMatches(
    names,
    prefix,
    StringComparison.Ordinal,
    limit: 10);

string[] subset = names.Take(count).ToArray();
```
