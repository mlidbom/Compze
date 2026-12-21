---
name: tapi-type-names-say-their-kind
description: a tapi's types are named *Resource or *Page, Get…Tuery or List…Tuery, and …Tommand; a link stays Link only when it leads to one specific resource; the skill standard-snames-and-terms has the pairs
metadata:
  type: feedback
---

Name each type of a tapi for its kind, as the shared skill `standard-snames-and-terms` has it in before-and-after pairs:

- **What a tuery returns:** `EditorResource`, or a `…Page`. A page is an alternative to a resource, so never `…PageResource`.
- **Tueries begin with a verb:** `GetAccountTuery` for one thing, `ListRunningEditorsTuery` for several.
- **Tommands end in `Tommand`:** `OpenDocumentTommand`.
- **`…Link` stays** for a general-purpose tuery that leads to one specific resource: `TaggregateLink`, `EntityLink`,
  `NewableResultLink`. A query against a store is no link: `GetTaggregateForUpdateTuery`.
- **The members that create them are plain:** `editor.OpenDocument(path)` returns an `OpenDocumentTommand`.

**Why:** Magnus, 2026-12-21: "Which of these do I assume when I see just AccountTuery?" The topic is
[Rename the older tapi types to *Resource, *Tuery and *Tommand](cloyt:topic?id=b05a3e1821b448aaa921b3d1c1f75e8f).

**How to apply:** to every new tapi type. The older public ones and the samples were renamed on 2026-12-21, on the branch
`addressable-typermedia`. To find a tapi's types, look for every class that derives from a tuery or tommand type,
strictly-local ones included: a first list missed `DocumentDbApi` and `TeventStoreApi`.
