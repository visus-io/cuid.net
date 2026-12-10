# Agent Instructions

Developer and AI-agent guide for this repository.
This document follows the ASD-STE100 (Simplified Technical English) style: short sentences, one instruction per sentence, active voice.

@ARCHITECTURE.md

## Language and Runtime

- Language version is C# 14 (`LangVersion` in `Directory.Build.props`).
- The library targets `netstandard2.0`, `netstandard2.1`, `net8.0`, and `net10.0`.
- The test project targets `net48`, `net8.0`, and `net10.0`. All three must pass.

## Code Style

Follow `.editorconfig` exactly. Key rules:

- **No `var`**. Use explicit types everywhere.
- **Allman braces**. **Indentation**: 4 spaces (2 for `.json`, `.props`). **Line endings**: LF.
- **Private fields**: `_camelCase`. Public members: `PascalCase`.
- **Explicit accessibility modifiers** on every non-interface member.
- Prefer `readonly` fields, null-coalescing operators, and collection initializers.
- **Trailing comma** on multiline initializers.
- Add XML doc comments on every public API member.
- Add `[MethodImpl(AggressiveInlining)]` on hot-path internal methods.
- Use `stackalloc` and `Span<T>` for temporary buffers. Avoid heap allocations in hot paths.
- Use `CommunityToolkit.Diagnostics.Guard` for all parameter validation. Do not write manual `if`/`throw` checks.
- Use `readonly struct` for value types. Implement `IEquatable<T>` and override `GetHashCode`.

## Project Rules

- Put new supporting types in `src/cuid.net/`, in the existing flat layout.
- `Cuid2` and `Cuid` must not depend on each other. They share only `Fingerprint.cs` and `Utils.cs`.
- Never add a `Version` attribute to a `<PackageReference>`. `Directory.Packages.props` manages all versions.
- Reuse the existing caches (`Context.IdentityFingerprint`, the environment-variable `Lazy<byte[]>`, the `[ThreadStatic]` digests). Do not recompute per-process state per instance.
- **Never dispose or re-create the cached `[ThreadStatic] IncrementalHash` per call.** Its `SafeHandle` reclaims the native context on its own. A per-call `using` adds an allocation to the construction hot path. See ARCHITECTURE.md, Performance Details.
- Add every new deprecation to `Obsoletions.cs`. Do not inline a new `[Obsolete]` diagnostic id.
- Do not push release tags. MinVer derives the version from `v*` tags. Only maintainers push them.

## Multi-Targeting

- Wrap APIs unavailable on netstandard in `#if NETSTANDARD` or `#if NET8_0_OR_GREATER`.
- `Microsoft.Bcl.HashCode` and `PolySharp` exist for the netstandard targets only. Do not reference them from `net8.0`/`net10.0` code paths.

## Testing

Framework: **TUnit** + **AwesomeAssertions** + **Verify** (snapshot).

- Group tests with `[Property("Category", "…")]`. Use `[Arguments(…)]` for parameterized cases.
- Run collision-resistance tests for **10 000 iterations**, concurrently.
- Run tests on all frameworks before you submit: `dotnet test --framework net48 && dotnet test --framework net10.0`.

When you add or change a public API:
1. Add full XML doc comments.
2. Add unit tests for construction, equality, and edge cases.
3. Run `dotnet test`. `ApiTests` fails once. Accept the new `.verified.txt` snapshot.

## YAML and Workflow Files

- After you change a `.yml`/`.yaml` file, run `yamllint` on it if installed (config: `.yamllint.yml`).
- If the file is under `.github/workflows/`, also run `actionlint` on it if installed.

## Commits and PRs

`.github/workflows/lint_pullrequest.yml` enforces **Conventional Commits**:

```
<type>: <subject in lowercase>
```

Allowed types: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, `revert`.

The PR title must match the commit message format. The subject must **not** start with an uppercase letter.

## Documentation

- Update `ARCHITECTURE.md` in the same change when you change the public API, the construction pipeline, or a supporting type's responsibility.
- Update `README.md` when you change user-facing behavior (a new option, a changed default, a new supported type).
