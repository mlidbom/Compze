---
name: feedback-no-bug-reports-to-microsoft
description: "Never suggest filing bug reports or issues with Microsoft (dotnet/runtime, Windows Feedback Hub etc.); Magnus won't champion one he doesn't fully understand"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-03T11:48:28.434Z
---

Don't propose filing issues or bug reports with Microsoft (dotnet/runtime, dotnet/aspnetcore, Windows through Feedback Hub, ...), and keep haigents from proposing them.

**Why:** Magnus, 2026-12-03, on topic 274330df (HttpClient.Send opening connections on the thread pool): "I have zero wish to champion a bug report towards microsoft under any circumstances. When I don't come anywhere near to fully understand what the report is even saying .... Nope." A public report goes out under his GitHub account.
Again 2026-12-08, on topic 234f2144 (a Windows port-tracker defect): "Driving a bug report process with microsoft is No Fun(TM) and even if they agree that it is a real bug, a fix is most likely months away at least. And on top of that, I never know enough about the context and complexities to be confident that it is a bug".


**How to apply:** work around the .NET limitation in our code, mark it with a todo at the code, and move on. Don't mention filing upstream as an option in designs or topics.
