# Commits and release notes

Use Conventional Commits. Choose `fix`, `perf`, `feat` or `build(package)` for changes
that affect consumers. Mark incompatible behavior or API changes with `!` and
explain the migration in a `BREAKING CHANGE:` footer.

- Add one optional `Release-note:` footer when the subject hides a user-visible
  effect, especially a corrected result, crash, compatibility change or required action.
  Write one sentence in English with a concrete example when useful. Omit it when
  the subject already works for users or the change is internal.
- Keep issue links separate. Use one `Fixes #N` per resolved issue and `Refs #N`
  for related work. Use full URLs for upstream issues. Preserve these lines and
  the release note in squash commits. Merge commits are ignored.
- Separate the footer block from the subject or body with a blank line.

```text
fix: emit method calls for the reflected value type

Release-note: Math.PI.GetType() now returns System.Double.
Fixes #4
```

See the [release checklist](docs/development/releasing.md) for a local preview.
