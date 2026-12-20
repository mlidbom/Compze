---
name: feedback-check-my-assumption-before-calling-a-limit
description: "Before telling Magnus that a design he proposed can't do something, find the assumption of my own it rests on, and ask about that instead (2026-12-20: a migration I assumed ran inside an endpoint)"
metadata:
  type: feedback
---

Before I present a limit of a design Magnus proposed as a finding, I find which assumption of my own the limit rests on. If
it rests on how I assumed something would be run or used, I ask about the assumption, and call nothing a limit yet.

On 2026-12-20 I posted "the database-wide status can't be kept for a database that several endpoints share", with a
recommendation to change his design, on the topic
[Data migrations: one status for the database, or each stored value says its versions?](cloyt:topic?id=d765674fdf1441f0a897071faf807fcb).
It rested on my assumption that the migration ran in an endpoint's own container as it started. Magnus: "You seem to be
assuming that the migration tool is an endpoint, or limited to the assemblies used by one endpoint. I sure as heck expected
it to be custom code that is explicitly executed". And after I withdrew it: "You seriously spooked me here. Glad it was
just an assumption gone awry and not some fundamental limitation that I had missed!"

**Why:** a headline that says his design can't work costs him a real scare and a round of topics, and he had already said
how he saw it: "for any application to be very easily able to run a migration".

**How to apply:** my reading, not his words: write "this assumes X: is that how you mean it?" as the post, when the limit
disappears if X is otherwise. Read his earlier posts for what he already said of X first.
