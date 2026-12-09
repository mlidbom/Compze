---
name: lf-checkouts-and-the-platform-newline
description: "Since 2026-12-09 the Compze repositories' checkouts hold LF on Windows too: a multi-line raw string literal holds LF while Environment.NewLine, AppendLine, AssertionFailedException's message and the serializer's indented JSON give CRLF there, so an exact comparison of the two fails on Windows only; Windows' writers still write CRLF."
metadata:
  type: project
---

Since 2026-12-09 the `.gitattributes` of Compze, Compze.Utilities, Compze.DbPool, Compze.Build.FlexRef and
Compze.Build.InternalizedSourceReferences check text out with LF, `* text=auto eol=lf`, batch files CRLF; their
`.editorconfig` has Rider and Visual Studio write LF (topic 8d41e0460d294da8a7ee1f1c35083a03). So the Write tool,
`sed -i`, heredocs and scripts write what the checkout holds, and need no conversion afterwards.

**A multi-line raw or verbatim string literal holds LF on every system,** while `Environment.NewLine`, `AppendLine`,
`WriteLine`, the message of Compze.Must's `AssertionFailedException` and Compze's serializer's indented JSON give CRLF
on Windows. A spec that compares such text exactly with a literal states the newline it specifies:
`"""...""".ReplaceLineEndings()`, and a `const` holding one becomes `static readonly`. The switch broke 22 Compze.Must
specs and 25 serialization specs that way, on Windows only: Linux CI can't see this class, CI's Windows jobs can.
Never loosen the comparison instead.

**What still writes CRLF on Windows:** Python's text mode, `open(path, 'w')` without `newline=''` or `newline='\n'`;
PowerShell's `Set-Content` and `Out-File` of several lines; .NET's `WriteAllLines`. Git stores LF all the same, but the
working copy holds CRLF until the file is next checked out. Open with `newline=''` to keep what was read.

**A Python heredoc in Git Bash mangles non-ASCII characters (hit twice, 2026-11-13):** an em dash in a match string
passed through `python - <<'EOF'` arrives as a replacement character, so the match fails, and a script with several
edits stops halfway with the earlier files already written. For an edit whose match text holds any non-ASCII character
use the Edit tool; in a script keep the match text ASCII-only, and open files with `encoding='utf-8'`.

Related: [[project-released-packages-carry-lf-literals]].
