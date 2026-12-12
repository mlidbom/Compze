---
name: project-released-packages-carry-lf-literals
description: Compze's nuget.org packages are built on Linux, so their raw/verbatim string literals hold LF line endings even when run on Windows; code splitting on Environment.NewLine breaks for consumers on Windows; since 2026-12-09 Compze's own Windows test runs see it too
metadata:
  type: project
  originSessionId: 919e132b-79c2-45aa-936f-c4ecc84926cd
  modified: 2026-12-09T12:50:09.240Z
---

Create Releases builds on `ubuntu-latest`, so every multi-line string literal in a released package
ends its lines in LF. On Windows, `Environment.NewLine` is CRLF. Code that splits, searches or compares on
`Environment.NewLine` therefore misbehaves in the released package on Windows. While Windows checkouts held CRLF,
Compze's own Windows test runs compiled CRLF literals and couldn't see it, nor could a pending-release feed build made
on Windows.

Found 2026-11-12 from JAStudio: Compze.Must 0.7.0-alpha's failure messages showed a stray `RemoveLine` placeholder,
because `StringCE.RemoveLinesWhere` split only at `Environment.NewLine`. Fixed in Compze.Must 0.8.0-alpha and
Compze.Internals.SystemCE 0.6.2-internal (`ReplaceLineEndings()` before splitting; `AssertionFailedException`
normalizes its whole message).

**Why:** until 2026-12-09 the bug class was invisible to every local and CI test run, as Windows checkouts held CRLF.
Since then they hold LF too ([[lf-checkouts-and-the-platform-newline]]), so Windows runs, locally and in CI's Windows
jobs, compile the same LF literals as the released packages and can catch it.
**How to apply:** when code splits or searches text on `Environment.NewLine`, call `ReplaceLineEndings()` first, or
check for `\n`/`\r`; specify it with text holding both LF and CRLF, so the spec fails without the fix on either system.
