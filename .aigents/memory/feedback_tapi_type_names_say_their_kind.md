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

**How to apply:** to every new tapi type, and to those I touch when renaming breaks no consumer. The typermedia pages'
samples follow it since 2026-12-21. Older names that don't: the administration API's public `FailedTessage` and
`FailedTessagesPage`, the TessageBus pages' samples such as `RegisterAccount`, and the AccountManagement sample.
