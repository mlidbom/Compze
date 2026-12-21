---
name: tapi-type-names-say-their-kind
description: every type of a tapi is named for its kind, *Resource, *Tuery or *Tommand, in Compze's own code, specifications and documentation samples
metadata:
  type: feedback
---

Name each type of a tapi for its kind: `EditorResource`, `RunningEditorsTuery`, `OpenDocumentTommand`. The methods that
create them stay plain: `editor.OpenDocument(path)` returns an `OpenDocumentTommand`.

**Why:** Magnus, 2026-12-21, with the go for endpoint-addressed typermedia: "Make sure to use a naming standard for tapi
types: *Resource, *Tommand, *Tuery".

**How to apply:** to every new tapi type. Renaming the older ones, 15 public types and several samples, waits for Magnus's
answer on [Rename the older tapi types to *Resource, *Tuery and *Tommand](cloyt:topic?id=b05a3e1821b448aaa921b3d1c1f75e8f),
which lists them. To find them all, look for every class that derives from a tuery or tommand type, strictly-local ones
included: my first list missed `DocumentDbApi`, `TeventStoreApi` and the `...Link` types.
