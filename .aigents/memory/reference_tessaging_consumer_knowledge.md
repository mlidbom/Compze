---
name: tessaging-consumer-knowledge
description: "Where the knowledge about using Tessaging and building tevent hierarchies lives: Compze's docs, JAStudio's and Deskmancer's code and documents, the tcp-protocol branch; and two hazards found 2026-11-20"
metadata:
  node_type: memory
  type: reference
  originSessionId: 6be2c88a-5d10-4283-b8ed-0924885bc571
  modified: 2026-11-24T15:03:38.053Z
---

Gathered 2026-11-20 for answering the sessions tessaging-in-tooling (Claude tooling on Tessaging) and java-tessaging
(a Java participant). The tooling of those sessions is Cloyt now, and the Cloyd they knew, then a JetBrains plugin, is
Cloyt's UI, a .NET desktop application.

- **Compze's design, current:** `src/Compze.Tessaging/dev_docs/` (tessaging.md, tevent-delivery-model.md, peers.md,
  endpoint-declarations.md) and `src/Compze.Hosting/dev_docs/hosting.md`, and the published `src/Websites/Website/docs/tessaging/on-one-machine.md`. Since
  2026-11-24 Tessaging has public `_docs` too (`src/Websites/Website/docs/tessaging`, 8 pages written from the code), on the
  branch website-and-docs until merged.
- **compze.net is a December 2024 build:** pre-"T" names (`IEvent`, `IWrapperEvent`), reusable components unfinished.
  The local `_docs` are newer.
- **JAStudio's tevent hierarchy, as built:** `JAStudio.Core/Note/Tevents/` and `Note/Vocabulary/Tevents/` (one file of
  interfaces, one of classes; `PropertyUpdated` as a `new static class`; appliers only on `PropertyUpdated`), its
  composition in `AppBootStrapper.cs`, the record in `dev_docs/taggregates/shared/` (the-structure-of-the-notes-tevents.md,
  the-migration.md). Compze's side: the published pages `src/Compze.Teventive/Taggregates/_docs/taggregate-stores.md`
  and `the-memory-image-state-store.md`.
- **Deskmancer's same-machine Tessaging:** `Deskmancer/ExternalObservation/` and `Deskmancer.RealWindowsDriver`; the
  record in `dev_docs/WIP/Black-Box-Testability.md`. `Deskmancer.Events/README.md` is a second tevent-hierarchy example.
- **Across machines:** only on the branch `tcp-protocol` (TCP transport, `NetworkEndpointRegistry`), unmerged as of
  2026-11-20; its design in that branch's `src/Compze.Tessaging/dev_docs/TODO/tcp-transport-and-discovery-across-machines.md`.
- **Hazards found by reading, 2026-11-20:** `InterprocessEndpointRegistry.RetractEndpointAddress` removes a successor
  process's announcement under the same id (review: comment, Compze 1913b8935); nothing forgets a peer, so a
  best-effort publisher's 10,000-tevent queue for a departed subscriber fills and then fails publishes.
  `TessageHandlerRoster.GetTeventHandlers` delivered grouped by subscribed type (Compze 0c812bcff); by 2026-11-24
  handlers run in registration order, which a specification pins. `TypermediaHandlerExecutor` retries a throwing at-most-once typermedia tommand up to 5
  times, repeating effects outside the transaction; no TessageId dedup exists (review: comment, Compze 00d42ee93).
- **What remote typermedia lacks, as of 2026-11-20** (answered to Cloyd's sessions): no per-call deadline or
  CancellationToken (fixed 10 s connect, no response timeout), no cancellation across the wire, no graceful stop
  (stopping disposes pipes mid-handler; "never sent" and "unknown" told apart only by message text), no addressing of
  one instance, no AOT. The registry's mutex is named by the registry name alone, not its directory.
- **Addressing one endpoint among several:** Magnus, 2026-11-20, "probably needs to change no matter what we decide
  here", whether or not Cloyd joins Tessaging. Nothing designed; the gap and the options are in
  `src/Compze.Tessaging/dev_docs/TODO/addressing-one-endpoint-among-several.md` (Compze f58da2ab1).

See [[exactly-once-in-order-is-a-cornerstone]].
