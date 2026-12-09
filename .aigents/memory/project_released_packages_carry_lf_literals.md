---
name: project-released-packages-carry-lf-literals
description: Compze's nuget.org packages are built on Linux, so their raw/verbatim string literals hold LF line endings even when run on Windows; code splitting on Environment.NewLine breaks only for consumers, never in Compze's own tests
metadata:
  type: project
  originSessionId: 919e132b-79c2-45aa-936f-c4ecc84926cd
  modified: 2026-11-12T21:03:46.944Z
---

Create Releases builds on `ubuntu-latest` with `* text=auto`, so every multi-line string literal in a released package
ends its lines in LF. On Windows, `Environment.NewLine` is CRLF. Code that splits, searches or compares on
`Environment.NewLine` therefore misbehaves only in the released package on Windows: Compze's own test runs compile and
run on the same operating system, so they can't see it, and neither can a pending-release feed build made on Windows.

Found 2026-11-12 from JAStudio: Compze.Must 0.7.0-alpha's failure messages showed a stray `RemoveLine` placeholder,
because `StringCE.RemoveLinesWhere` split only at `Environment.NewLine`. Fixed in Compze.Must 0.8.0-alpha and
Compze.Internals.SystemCE 0.6.2-internal (`ReplaceLineEndings()` before splitting; `AssertionFailedException`
normalizes its whole message).

**Why:** the bug class is invisible to every local and CI test run.
**How to apply:** when code splits or searches text on `Environment.NewLine`, call `ReplaceLineEndings()` first, or
check for `\n`/`\r`; specify it with text holding both LF and CRLF, so the spec fails without the fix on either system.
