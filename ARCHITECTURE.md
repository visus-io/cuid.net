# ARCHITECTURE

This document describes the internal design of the cuid.net library.
Read it before you change `Cuid2`, `Cuid`, or any of their supporting types.

---

## Solution Layout

The library lives entirely in `src/cuid.net/`. The layout is flat by design:

```
src/cuid.net/
├── Cuid2.cs                            Recommended CUID type (CUIDv2)
├── Cuid.cs                             Deprecated CUID type (CUIDv1, VISLIB0001)
├── Fingerprint.cs                      Host-identity generation, both fingerprint versions
├── Utils.cs                            Base-36 encode/decode, random-byte generation
├── Obsoletions.cs                      Shared diagnostic ID and message for obsoleted APIs
├── Abstractions/
│   └── FingerprintVersion.cs           Enum: None, One (Cuid), Two (Cuid2)
├── Extensions/
│   └── StringExtensions.cs             Zero-allocation TrimPad/WriteTo span helpers
└── Serialization/
    └── Json/Converters/
        └── CuidConverter.cs            System.Text.Json converter for Cuid (v1 only)
```

Each identifier type owns its full pipeline: timestamp, counter,
fingerprint, random bytes, and string assembly.

---

## Cuid2 (recommended)

`Cuid2` is an immutable `readonly struct` with `[StructLayout(LayoutKind.Sequential)]`.
It implements `IEquatable<Cuid2>`. Its value is opaque and cryptographically
strong. Its length is 4 to 32 characters (default 24).

### Construction Pipeline

The constructor runs these steps in order:

1. Capture `DateTimeOffset.UtcNow` as ticks since the Unix epoch (`_timestamp`).
2. Increment the process-local `Counter` (lazy singleton, seeded once from
   random bytes, `Interlocked.Increment`).
3. Fetch the cached fingerprint, `Context.IdentityFingerprint`.
4. Generate a random lowercase-alphabetic prefix (`Utils.GenerateCharacterPrefix()`).
5. Generate `maxLength` random bytes (`Utils.GenerateRandom`).
6. Hash the timestamp, counter, fingerprint, and random bytes with SHA-3 512.
   Base-36 encode the hash, prepend the prefix, and truncate to `maxLength`.

### Performance Details

`ComputeValue()` selects one of two hash paths on every call:

- **Native** (`net10.0` when `SHA3_512.IsSupported`):
  `ComputeValueNative()` uses one `[ThreadStatic] IncrementalHash` per
  thread. It never disposes the instance. `IncrementalHash` holds its native
  digest context in a `SafeHandle` (for example `SafeEvpMdCtxHandle` on
  Linux). The `SafeHandle` finalizes the native context once the
  thread-static reference becomes unreachable, so the cache does not leak.
  `TryGetHashAndReset` clears the state after each hash. `stackalloc`
  provides the 16-byte timestamp/counter block and the output buffer.
- **Fallback** (all netstandard targets, and `net10.0` without
  native SHA3-512): `ComputeValueFallback()` uses one `[ThreadStatic]
  Sha3Digest` (BouncyCastle) per thread. `net10.0` uses the
  `Span<byte>` overloads. netstandard uses the array-based
  `BlockUpdate`/`DoFinal` overloads.

### Equality

`Equals` compares the scalar fields first (`_counter`, `_maxLength`,
`_prefix`, `_timestamp`). It then compares `_fingerprint` and `_random` with
`ReferenceEquals`, then `SequenceEqual`. Two `default(Cuid2)` values are
equal. A default value never equals a constructed value.

---

## Cuid (deprecated)

`Cuid` is a `readonly struct`. It implements `IComparable`, `IComparable<Cuid>`,
`IEquatable<Cuid>`, and `IXmlSerializable`. It carries
`[Obsolete]` with diagnostic `VISLIB0001` (from `Obsoletions.cs`). It is
sortable, always 25 characters, and leaks its creation timestamp. It exists
only for backward compatibility. Do not use it in new code.

`CuidConverter` handles JSON. `[XmlRoot("cuid")]` handles XML.

### Construction Pipeline

`NewCuid()` writes a fixed 25-character layout with `TrimPad`/`WriteTo` span
writes:

| Part        | Width | Source                                                         |
|-------------|-------|----------------------------------------------------------------|
| Prefix      | 1     | Literal `c`                                                    |
| Timestamp   | 8     | `ticks / 10000`                                                |
| Counter     | 4     | Process-local `Counter`, wraps at `36^4`                       |
| Fingerprint | 4     | Cached `FingerprintVersion.One`                                |
| Random      | 8     | Random value modulo `s_maxRandomValue` (`36^8 − 1`)            |

### Parsing

`Parse`, `TryParse`, and the `Cuid(string)` constructor all call
`TryParseCuid`. It rejects a string that is not exactly 25 characters, does
not start with `c`, or contains an uppercase or non-alphanumeric character.
It decodes the timestamp with `Utils.Decode`, the counter and random value
with `Utils.DecodeUlong`, and the fingerprint with `Encoding.UTF8.GetBytes`.

### Ordering

`CompareTo` does not compare strings lexically. It compares `_counter`, then
`_random`, then `_timestamp`, and returns the first non-zero result.

---

## Fingerprint Generation

`Fingerprint.Generate(FingerprintVersion)` produces the host-identity bytes.
Each fingerprint is computed once per process and cached.

- **Version Two** (`Cuid2`): the system name, the process ID, and the
  sorted, concatenated environment variables, packed into one buffer. The
  system name is `Environment.MachineName`. If that is unavailable, it is a
  random 32-byte hex string (truncated to 15 characters on Windows).
- **Version One** (`Cuid`): 4 characters from the process ID and an integer
  checksum of the machine name. It exists only to keep `Cuid`'s wire format
  stable.

The environment-variable snapshot is cached in a `Lazy<byte[]>`. The
process ID is cached in a static readonly field.

---

## Supporting Types

| File                      | Role                                                                                                              |
|---------------------------|---------------------------------------------------------------------------------------------------------------------|
| `Utils.cs`                | `Encode` base-36 encodes a byte span or a `ulong`. `Decode`/`DecodeUlong` reverse it. `GenerateRandom()` uses `RandomNumberGenerator`. `GenerateCharacterPrefix()` produces `Cuid2`'s prefix. |
| `Obsoletions.cs`          | Defines the `"VISLIB0001"` diagnostic ID and its message.                                                        |
| `Extensions/StringExtensions.cs` | Internal `TrimPad`/`WriteTo` span helpers. They replace `string.Create` on netstandard2.0 in `Cuid` and in `Fingerprint`'s legacy path. |
| `Abstractions/FingerprintVersion.cs` | Internal enum: `None = 0`, `One = 1`, `Two = 2` (the default for `Fingerprint.Generate`).            |
| `Serialization/Json/Converters/CuidConverter.cs` | `JsonConverter<Cuid>`. Reads empty or null as `Cuid.Empty`. Writes `Cuid.Empty` as `null`. `Cuid2` needs no converter. |

---

## Multi-Targeting

`net10.0` sets `IsTrimmable`. The library guards
`DateTimeOffset.UnixEpoch`, `string.Create`, and `Convert.ToHexString` with
`#if NETSTANDARD` or `#if NETSTANDARD2_0`, with a manual or array-based
fallback.

---

## Testing Strategy

Tests live in `tests/cuid.net.tests/`.

- The collision test in `Cuid2Tests.cs` runs `Parallel.For` over
  `s_highConcurrencyIterations` and asserts every value is unique. It
  exercises the counter and the cached fingerprint under concurrency.
- `ApiTests.cs` compares the public API surface against
  `ApiTests.PublicApi_HasNoBreakingChanges_Async.verified.txt`. This is the
  guard against accidental breaking changes.
- `FingerprintTests.cs` covers the system-name fallbacks through the
  internal `Fingerprint.GetSystemName(Func<string>)` seam. The seam
  replaces `Environment.MachineName` with an empty or throwing provider.
- `ComputeValueNative()` runs only where `SHA3_512.IsSupported` is true
  (for example on the Windows CI runner). It shows as uncovered on macOS.

---

## Code Analysis

`Directory.Build.props` sets `AnalysisMode` to `AllEnabledByDefault`,
`AnalysisLevel` to `latest`, and `EnforceCodeStyleInBuild` to `true`.
SonarCloud runs on every CI build.
