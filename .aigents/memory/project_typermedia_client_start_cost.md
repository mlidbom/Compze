---
name: project_typermedia_client_start_cost
description: "What a short-lived process pays to compose Compze's typermedia client and make one call to an endpoint already up, measured 2026-12-10"
metadata:
  node_type: memory
  type: project
  originSessionId: 2c73ab33-8774-45d3-9ee8-d5de0641a16a
  modified: 2026-12-11T12:21:45.261Z
---

Measured 2026-12-10 by compze-owner-rep (topic f37be20cef244effa481dbc9ef993c42, Magnus asked what a command line
program would pay to send one typermedia call instead of the tooling's own pipe relay). Rough: the machine was at 47–91%
load.

- **Compze typermedia client + one tuery, JIT:** median 354–373 ms wall, 2,218 methods JIT-compiled in 210 ms.
- **The same, published ReadyToRun:** median 203–231 ms; 788 methods still JIT-compiled (50 ms), about 145 ms from Main
  to exit.
- **The tooling's raw pipe relay (`ClaudeTooling.exe hub start`), JIT:** 84–91 ms.

Measured with the tooling's `ClaudeTooling.Hub.Typermedia.ForScripts.exe` (composes the pure client,
`ClientOfTheHubsTypermediaApi`), built from tooling commit b77b801, timed by `ClaudeTooling.exe measure-a-command 30
[--split-dotnet-starts] -- <command>`. The tooling is Cloyt since 2026-12-11, and that program is `cloyt-api-for-scripts`
now.

**JIT settings don't help (2026-12-10, same topic):** `DOTNET_TieredPGO=0` + `DOTNET_TC_CallCountingDelayMs=10000`, which
the tooling's specifications gain from, saved at most ~15–30 ms processor time per run: they act after the first
compilation, and a sub-second process barely tiers up. Only ahead-of-time compilation removes the first compilation.

**Why it matters:** a hook or status line runs once per event, so start-up cost is paid on every run. Not yet split:
the ~145 ms after Main (container, type map, serializer, pipe connect, call). That split would say what Compze could
cut. Not checked: whether an endpoint keeps state for each short-lived client peer.
