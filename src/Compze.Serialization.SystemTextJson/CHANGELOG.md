# Changelog

All notable changes to Compze.Serialization.SystemTextJson will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.1.0-0.stj-spike.1

- **The System.Text.Json spike build, never released to nuget.org:** this machine's pending-release feed only, for JAStudio to try Compze's serializer on System.Text.Json against its corpus. Never move a consumer's committed code onto it.
- **Compze's serializer on System.Text.Json:** `SystemTextJsonTaggregateSnapshotSerializer()`, `SystemTextJsonTeventStoreSerializer()`, `SystemTextJsonDocumentDbSerializer()`, `SystemTextJsonTessagingSerializer()` and `SystemTextJsonTypermediaSerializer()` register it behind each of Compze's serializer seams, and `SystemTextJsonSerializer()` fills an endpoint's serializer parameter. A polymorphic value is written with a `$type` holding the type map's `TypeId` for its type; non-public constructors, private setters and get-only auto-properties are read as they are.
