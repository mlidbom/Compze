---
name: write-tool-lf-breaks-exact-message-specs
description: "New files created with the Write tool land as LF, but the Compze repo is CRLF; in Compze.Must this silently breaks exact-message specs because raw-string-literal newlines inherit the source file's EOL."
metadata: 
  node_type: memory
  type: project
  originSessionId: 8426194a-a60c-4eb4-b40c-433b4564a1d9
  modified: 2026-11-13T03:03:56.546Z
---

The Write tool creates files with LF line endings, but this repo is CRLF (git normalizes to CRLF; `flexref sync` also rewrites to CRLF). For most code this is invisible, but **Compze.Must assertion messages are built from raw string literals (`$"""..."""`) whose embedded newlines are the source file's EOL.** Its specs assert the full message text exactly (e.g. `When_calling_Must_HaveCount`, `When_calling_Must_Satisfy`). So a Write-created (LF) assertion-source file makes those specs fail with an **empty DiffPlex diff** (line-based diff sees no line difference; only the CR bytes differ) — easy to misdiagnose.

**How to apply:** After creating or rewriting any `.cs` file in this repo with Write, convert it to CRLF before building (e.g. `unix2dos <file>`), or the exact-string specs will break. Verify with `grep -lU $'\r$' <file>`. The build and most tests pass regardless — only exact-message comparisons catch it.

**The `-U` is load-bearing (2026-11-10):** without it Git Bash's grep strips the CR before matching, so `grep -c $'\r$'` counted every line of LF files as CRLF, and I told Magnus Write-created files were "already CRLF". Most reliable is counting bytes: `python -c "b=open(f,'rb').read(); print(b.count(b'\r\n'), b.count(b'\n'))"`.

**Same trap via Git Bash text tools (verified 2026-06-10):** `sed -i` and `awk`-rewrite on a CRLF file silently convert the whole file to LF in the working tree. After any sed/awk batch edit, run `unix2dos` on every touched file (`git status --short` + loop). Git's autocrlf hides the damage from diffs but the working-tree bytes are what the compiler and raw-string specs see.

**A Python heredoc in Git Bash mangles non-ASCII characters (hit twice, 2026-11-13):** an em dash in a match string
passed through `python - <<'EOF'` arrives as a replacement character, so the match fails, and a script with several
edits stops halfway with the earlier files already written. Many Compze doc comments hold em dashes. For an edit whose
match text holds any non-ASCII character use the Edit tool; in a script keep the match text ASCII-only, and open files
with `encoding='utf-8'` as well as `newline=''`.

**Python variant — worse, because the edit itself silently no-ops (verified 2026-07-12):** `io.open(path)` WITHOUT `newline=''` translates CRLF→LF on READ, so a replacement string containing `\r\n` never matches — the script reports success while only the `\r\n`-free replacements applied, and the write then lands as LF. Cost half an hour of phantom-stale-build debugging. Always open with `newline=''` for both read and write when scripting edits in this repo, and never embed `\r\n` in match strings unless the file was read that way.
