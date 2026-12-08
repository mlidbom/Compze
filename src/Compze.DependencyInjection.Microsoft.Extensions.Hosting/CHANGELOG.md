# Changelog

All notable changes to Compze.DependencyInjection.Microsoft.Extensions.Hosting will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.6.0-alpha

- **`MicrosoftServiceProviderFactory` hands the host a service provider whose disposal disposes the container,** rather than the underlying Microsoft DI service provider: so a host's disposal first stops the singletons whose stop needs the container, such as Compze.Tessaging's engine with tevents left for its observers to observe, as disposing the container itself does. Before, the host's disposal bypassed the container's.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection.Microsoft 0.10.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection.Extensions.Hosting 0.6.0-alpha (was 0.5.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection.Extensions.Hosting 0.5.0-alpha (was 0.4.0-alpha), Compze.DependencyInjection.Microsoft 0.6.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- Version bumped in lockstep with the Compze.DependencyInjection package family (0.4.0-alpha). No functional changes.

## 0.3.0-alpha

- Initial pre-release
