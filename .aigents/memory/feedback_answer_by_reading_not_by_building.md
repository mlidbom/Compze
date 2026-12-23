---
name: feedback_answer_by_reading_not_by_building
description: "A question that the settings or the code answer is answered by reading them: never build to measure what reading shows, least of all when Magnus says the machine is loaded by builds"
metadata:
  node_type: memory
  type: feedback
  originSessionId: c99e1f84-0118-4580-b0e9-4ddd9c18f8dc
---

When reading the settings or the code answers a question, read them, answer, and stop. Don't run builds to confirm or
measure the answer. If a number only a build can give seems worth having, say so and ask Magnus first.

**Why:** 2026-12-23, topic dffa8e7f9087416594c188052bcde36a (avoid-full-rebuilds-on-every-commit): Magnus asked which
Compze fprojs compile everything again after a commit, because builds overload the machine. Their Directory.Build.targets
files answered it. I built all nine in temporary clones instead, up to four at a time, for 4.5 minutes. "You don't need to
run them AT ALL this was a simple inspection task."

**How to apply:** "check which of these have the problem" is an inspection task. That the machine-manager rule lets every
build go ahead without asking is no reason to start one. Related: [[feedback_no_rerun_loops_of_whole_solution_test_runs]].
