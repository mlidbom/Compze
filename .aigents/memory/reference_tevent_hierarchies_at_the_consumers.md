---
name: reference_tevent_hierarchies_at_the_consumers
description: "Where to see tevent hierarchies built on Compze.Teventive in real use: JAStudio's notes and Deskmancer's window events, and the documents that explain them"
metadata:
  type: reference
---

- **JAStudio's notes:** `Note/Tevents` and `Note/Vocabulary/Tevents` in `C:\Dev\JAStudio\src\JAStudio.Core`, one file of interfaces and one of classes
  in each. Why they are shaped so is in `dev_docs/taggregates/shared`: `the-structure-of-the-notes-tevents.md` and `the-migration.md`.
- **Deskmancer's window events:** `C:\Dev\Deskmancer\Deskmancer.Events`, explained in its `README.md`.
- **Compze's own pages:** `src/Compze.Teventive/Taggregates/_docs/taggregate-stores.md` and `the-memory-image-state-store.md`.

**How to apply:** look at these before changing Compze.Teventive's API for tevents, or giving advice on a hierarchy: a change is tried on real code.
