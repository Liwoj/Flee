With trim analysis enabled, expression compilation, batch dependency
discovery, method registration by name, import inspection and virtual
property lookup now report `IL2026`. Even a literal formula can fail a
build that treats warnings as errors. Preserve application members used
by formulas, including members on returned objects, and test the trimmed
application.
