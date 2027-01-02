With AOT analysis enabled, calls that compile expressions now report
`IL3050`. Builds that treat this warning as an error may fail on upgrade.
Use a runtime that supports dynamic code generation. Native AOT remains
unsupported, even with `EmitToAssembly` disabled.
