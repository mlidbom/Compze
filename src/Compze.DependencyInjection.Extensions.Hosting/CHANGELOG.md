# Changelog

All notable changes to Compze.DependencyInjection.Extensions.Hosting will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.69.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.6.0-alpha

- **Depends on Compze.DependencyInjection,** for the service provider that Compze.DependencyInjection.Microsoft.Extensions.Hosting's and Compze.DependencyInjection.Autofac.Extensions.Hosting's factories hand a host, which disposes the container. Nothing else a consumer of this package sees changed.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- No longer references Microsoft.Extensions.Hosting.Abstractions, which .NET 11's shared framework includes.

## 0.4.0-alpha

- Version bumped in lockstep with the Compze.DependencyInjection package family (0.4.0-alpha). No functional changes.

## 0.3.0-alpha

- Initial pre-release
