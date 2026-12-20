---
name: project-taggregate-store-spike
description: "The taggregate store spike (2026-11-16 to 2026-11-19): released to nuget.org and merged to main; the end review's record, and that this Compze session supports JAStudio's agents through their migration"
metadata:
  node_type: memory
  type: project
  originSessionId: 8637568c-7b58-4dd1-b55c-939a38c15f2a
  modified: 2026-12-20T22:40:00.000Z
---

Magnus decided on 2026-11-16 to spike the taggregate store design so that JAStudio's ~80,000 notes can be taggregates
stored as JSON state. Its documents, the design and every decision, were deleted from `dev_docs/taggregate-improvements/`
on 2026-12-20 on Magnus's go, as notes on the effort as it went: git history holds them, and the tag
`archive/taggregate-effort-2026-11` keeps the prototype branches. The one still edited with the code, the tables storage's
design, is now `src/Compze.Teventive.MemoryImageStateStore/dev_docs/the-memory-image-state-store-in-tables.md`.

- **Done, 2026-11-19:** the branch `taggregate-store-spike` was fast-forwarded into main (022aa32bb), and Create Releases
  published 17 packages to nuget.org, among them the new Compze.Teventive.MemoryImageStateStore and .MemoryPack
  0.1.0-alpha, and Compze.Teventive 0.7.0-alpha. JAStudio runs on them.
- **The end review:** defects D1 to D13, Magnus's decisions Q1 to Q13, the final public API check, and the documentation
  pass, recorded in the deleted `shared/reviews/end-review-consolidated.md`. The store as consumers use it is on the
  published pages `src/Compze.Teventive/Taggregates/_docs/taggregate-stores.md` and `the-memory-image-state-store.md`.
- **Supporting JAStudio:** Magnus: "stick around and support the JAStudio agent until they have completed the entire
  migration and everything they can test themselves work." JAStudio's session to work with is taggregates-opus.
- **How a Compze change reaches JAStudio now:** through packages, not project references: a version bump and changelog
  entry, then `C-Publish-ToPendingReleaseFeed` (`-Replace` for a version already there), and nuget.org on Magnus's go.
- **Weighing what JAStudio asks for:** Compze's rules 011 and 012 say how (2026-11-17): good API for every consumer, not
  a kitchen-sink member that spares JAStudio a refactoring which would make its code better.
- **Push every branch worked on, as it goes:** see [[feedback-push-work-branches-as-you-go]]. **Watch CI after
  pushing:** see [[feedback_watch_ci_after_pushing]].
