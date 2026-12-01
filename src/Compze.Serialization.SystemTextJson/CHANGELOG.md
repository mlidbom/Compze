# Changelog

All notable changes to Compze.Serialization.SystemTextJson will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.2.0-alpha

- **Breaking: a value behind a member declared as `object` is written with its `$type`, and read back as its own type,** as behind an interface. Until now it was written without one, and read back as a `JsonElement`. A value written as a single value, such as a number, a text or one of Compze's ids, has no room for a `$type`, so it fails when written there, saying why: a `Dictionary<string, object>` holding numbers or texts now fails when written.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **Compze's serializer on System.Text.Json,** for each of Compze's components that keeps or sends a consumer's types:
  `SystemTextJsonTessagingSerializer()`, `SystemTextJsonTypermediaSerializer()`, `SystemTextJsonTeventStoreSerializer()`,
  `SystemTextJsonDocumentDbSerializer()` and `SystemTextJsonTaggregateSnapshotSerializer()` on a component registrar.
- **An endpoint's or a pure Typermedia client's serializer:** `SystemTextJsonSerializer()` on its builder.
- **The same JSON as Compze.Serialization.Newtonsoft,** under the same rules: a `$type` from the type map wherever a value's
  type differs from its member's declared type, every collection behind an interface included; ids as their Guid's text;
  a stored member the type no longer has fails the read unless `[RemovedMembers("…")]` names it. What one of the two
  stores, the other reads.
