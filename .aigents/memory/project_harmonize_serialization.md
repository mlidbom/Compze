---
name: project-harmonize-serialization
description: "2026-11-29 to 12-01: the memory image state store moved onto Compze's serializer, released (store 0.5.0-alpha); the tooling's hub moved through a never-released migration build, since cleaned up; what remains open."
metadata:
  node_type: memory
  type: project
  originSessionId: f2c61d72-f07a-4710-85ef-0f307a1cfb3e
  modified: 2026-12-01T22:54:11.734Z
---

Magnus decided (2026-11-29, forwarded by compze-owner-rep) that every Compze component storing or sending a consumer's
types serializes through Compze's serializer. The rule is `.claude/rules/02-universal-compze/01-strategy/016-...`.

- **Done:** the store serializes snapshots through `ITaggregateSnapshotSerializer` (Compze.Teventive internal seam),
  registered by `NewtonsoftTaggregateSnapshotSerializer()` or, since pluggable-serializers merged, the System.Text.Json
  package's `SystemTextJsonTaggregateSnapshotSerializer()`. Merged into main 2026-12-01 at c6d388908, released with the
  store at 0.5.0-alpha. The tooling's hub moved its rows through a migration build (`ReadingOnceWhatAnEarlierSerializerWrote`,
  never released, Magnus's "zero trace" constraint) and runs on the release. compze-owner-rep cleaned up the migration
  build's packages, branches and worktree, 2026-12-01.
- **Open when this was written:** JAStudio still pinned the store at 0.1.0-alpha, its corpus move to Compze's System.Text.Json
  serializer under way in its own repository. The design `dev_docs/WIP/consumer-types-serialize-through-compzes-serializer.md`
  still describes the first design (collections without `$type`, ids as objects): it should be cut down to what shipped.
  Two findings from the tooling's real data were never decided: a value object whose only constructor is private can't be
  read, and Compze.Must's `DeepEqual` failed on collections behind interfaces (since 2026-12-09 plain BCL collections behind interfaces are written without `$type` again, so it may bite again).

**Why:** the tooling's hub holds Magnus's ~2,300 topics in the store's PostgreSQL rows, and JAStudio's corpus is its data;
neither could start afresh, hence the one-time migration build.

**How to apply:** take up the open items above through compze-owner-rep. See [[project-release-wave-preparation]] for
why changelog entries go in the top (released) section: this effort bumped versions by hand once, wrongly.
