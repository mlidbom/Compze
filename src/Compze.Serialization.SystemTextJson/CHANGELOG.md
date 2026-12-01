# Changelog

All notable changes to Compze.Serialization.SystemTextJson will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.1.0-alpha

- **Compze's serializer on System.Text.Json,** for each of Compze's components that keeps or sends a consumer's types:
  `SystemTextJsonTessagingSerializer()`, `SystemTextJsonTypermediaSerializer()`, `SystemTextJsonTeventStoreSerializer()`,
  `SystemTextJsonDocumentDbSerializer()` and `SystemTextJsonTaggregateSnapshotSerializer()` on a component registrar.
- **An endpoint's or a pure Typermedia client's serializer:** `SystemTextJsonSerializer()` on its builder.
- **The same JSON as Compze.Serialization.Newtonsoft,** under the same rules: a `$type` from the type map wherever a value's
  type differs from its member's declared type, every collection behind an interface included; ids as their Guid's text;
  a stored member the type no longer has fails the read unless `[RemovedMembers("…")]` names it. What one of the two
  stores, the other reads.
