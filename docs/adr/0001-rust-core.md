# ADR 0001: a Rust core, grown piece by piece

**Status:** proposed, 2026-12-10 · **Decides:** the maintainer

## Context

The brief asks for cryptography, signing, storage and networking in a shared Rust workspace. Today they are
about 34,000 lines of C# (`Core` and `Infrastructure`), under about 42,000 lines of UI, with about 2,200 tests,
many pinned to reference implementations. People's money depends on those bytes being exactly right.

## What was measured

`core/phobia-vault` opens the wallet's vault file. It passes against files written by the C# code, including a
duress vault and a non-ASCII password.

Opening the same vault on the same PC (Windows 11, release builds, 2026-12-10):

| Implementation | Time |
|---|---|
| C# (Konscious Argon2id) | **376 ms** median of 10 (331–406) |
| Rust (`argon2` 0.5) | **435 ms** (criterion, 432–438) |

**Rust was not faster.** Both derive the two slots in parallel; the Rust crate also computes the two lanes of
each derivation one after the other, and the C# library runs them side by side. This is one operation on one
machine, and it is the operation that dominates unlock.

The slowness people noticed on unlock was elsewhere: a UI-thread deadlock (fixed) and page layout (open,
ROADMAP N.3). Neither is helped by changing the language of the core.

## Options

| Option | Gain | Cost and risk |
|---|---|---|
| A. Rewrite everything in Rust now | One language for core and a future iOS app | Many months with no user-visible change; every signing path re-proved; a mistake loses funds |
| B. **Grow a Rust core piece by piece** (recommended) | Secrets that can really be wiped; a core an iOS or native Android UI can share (UniFFI); each piece proved against the C# one before it replaces it | Two languages for a long time; native builds per platform |
| C. Stay in C# | No migration risk | The phrase stays in .NET strings that cannot be wiped (COMPLIANCE R5); no path to a native iOS UI |

## Decision (proposed)

Option B. The reason is **secret hygiene and one core for future platforms, not speed**.

Rules for every piece:

1. It reads and writes exactly the existing formats. Wallet files and phrases never change.
2. It passes the same vectors as the C# code, plus files the C# code wrote.
3. It runs beside the C# code in tests, comparing results, before the app calls it.
4. The app switches one piece at a time, in its own release, with the C# path kept for one release.

| Step | Piece | Done when |
|---|---|---|
| 0 | Vault reader (this change) | Parity tests and benchmark in CI. Not used by the app |
| 1 | Vault writer | A vault written by Rust opens in C#, and the other way round |
| 2 | BIP-39 and BIP-32/44/49/84/86 derivation | Every address in the C# test suite derived identically |
| 3 | Bitcoin-family signing | Byte-identical transactions for the C# vectors |
| 4 | Binding into the app (C ABI for .NET; UniFFI when a native UI exists) | One release behind a switch |

## User interface

Keep Avalonia. It already ships Windows, Linux and Android from one code base and is not Chromium. A second UI
stack (Tauri, Slint, SwiftUI, Compose) would mean rebuilding every screen before anyone gains anything. iOS
needs a Mac to build and an Apple developer account; neither is in place.

## Consequences

- The README and release notes do not say "written in Rust" until the app actually calls it.
- An external audit (AUDIT_SCOPE) reviews the C# code that runs; Rust pieces are added to its scope as they
  start being used.
