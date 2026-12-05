# Changelog

All notable changes to Compze.Tessaging.Transport.AspNetCore will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.8.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- A request on a route of any other version of the transport protocol, earlier or later, receives HTTP 426 with the endpoint's own version in the header `Compze-Protocol`, before dispatch. A client of Compze.Tessaging then says which version each of the two speaks and which process to upgrade. Before, only the routes of the versions before this one were answered so, without the header, and a later version's route received 404.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **`AspNetCoreEndpointTransport()` on an endpoint's `EndpointBuilder`** declares the endpoint's transport protocol in one call, as `NamedPipeEndpointTransport()` and `TcpEndpointTransport(listenOn)` do for theirs.
  - The notes for 0.3.0-alpha below say it exists. It did not: an endpoint had to declare `TransportProtocol(registrar => registrar.AspNetCoreEndpointTransport())`, which still works.
- **Breaking:** the HTTP routes are those of version 3 of the transport protocol, under `/compze/v3/`. A typermedia call says how many milliseconds remained until its deadline in `Compze-Deadline-Remaining-Ms`, which replaces the instant in `Compze-Deadline-Unix-Ms`: the receiving endpoint counts them from when the call arrives, by its own clock. A request on a route of version 2 receives HTTP 426 before dispatch, as a legacy one does. Upgrade both endpoints and clients.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- Graceful shutdown gives Kestrel up to two seconds to finish handed-off replies. Forced stop aborts active HTTP requests.
- HTTP reports a pre-execution refusal for an unreadable typermedia request. A tommand whose result cannot be
  serialized or encoded rolls back and reports a handler failure. Stopping the endpoint interrupts pending
  response writes after admitted work has finished.
- **Breaking:** version 2 HTTP routes return typed remote-call outcomes. A legacy request receives HTTP 426 before dispatch.
  Upgrade both endpoints and clients for the new protocol.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Reads the name of each tessage's type, which Compze.Tessaging now sends with it,** for an endpoint's fatal failure on a tevent of a type it doesn't map: a request from an endpoint of an earlier version fails.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.2-alpha (was 0.15.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **No longer sends the endpoint server's logs to Seq, nor depends on `Seq.Extensions.Logging`.** The ASP.NET Core server each endpoint hosts added a Seq logger provider for the hard-coded address `http://192.168.0.11:5341`, so every application using the package tried to post its log events there. The server now logs only through the providers ASP.NET Core's `WebApplication` sets up by default. Code that compiled against Seq's types through this package's dependency must reference `Seq.Extensions.Logging` itself.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.0-alpha), Compze.DependencyInjection 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.0-alpha (was 0.9.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.DependencyInjection.Extensions.Hosting 0.5.0-alpha (was 0.4.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.4.1-alpha), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **The package is `Compze.Tessaging.Transport.AspNetCore`**: the ASP.NET Core transport for Tessaging, kept as its own package so the web stack never rides into consumers that do not want it. Previously published as [Compze.Internals.Transport.AspNet](https://www.nuget.org/packages/Compze.Internals.Transport.AspNet/) 0.2.0-alpha.
- `TransportRequestController` serves the best-effort-tevent route (`internal/tessaging/best-effort-tevent`, `TransportRequestKind.BestEffortTevent`) alongside the existing kinds.
- The protocol declaration composes: `AspNetCoreEndpointTransport()` on an endpoint's `EndpointBuilder` fills the endpoint's transport-protocol parameter.
- `AspNetCoreEndpointTransportClient()`: the client-side transport declaration the package was missing. A pure `TypermediaClient` speaking ASP.NET Core now composes without borrowing the server's declaration.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- `TransportRequestController` serves the transient-tevent route (`internal/tessaging/transient-tevent`, `TransportRequestKind.TransientTevent`) alongside the existing kinds.
- The protocol declaration composes: `AspNetCoreEndpointTransport()` on `ComposeEndpoint`'s composer returns the endpoint's `EndpointFoundation`.
- `AspNetCoreEndpointTransportServer`: the one Kestrel server per endpoint — consolidating the two near-identical per-style servers that previously lived in `Compze.Tessaging.Hosting.AspNetCore` and `Compze.Typermedia.Hosting.AspNetCore`.
- One dispatch surface instead of per-feature controllers: `TransportRequestController` serves every communication style's routes by rebuilding each `TransportRequest` from route, headers and body and dispatching through the endpoint's `TransportRequestHandlerMap` — the very same contributed request handlers the named-pipe server serves. The per-feature MVC controllers (`TessagingController`, `TypermediaController`) and the `AspNetCoreControllerContribution` application-part mechanism are gone, and with them the `Compze.Tessaging.Hosting.AspNetCore` and `Compze.Typermedia.Hosting.AspNetCore` assemblies.

## 0.1.0-alpha

- Initial pre-release
