# Changelog

All notable changes to Compze.DependencyInjection.Extensions.Hosting will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## Unreleased

## 0.64.0-alpha

- **Every Compze package now releases at one version:** each release publishes all of them, at the same version.
  Upgrade them together, all to one version.

## 0.6.0-alpha

- **Depends on Compze.DependencyInjection,** for the service provider that Compze.DependencyInjection.Microsoft.Extensions.Hosting's and Compze.DependencyInjection.Autofac.Extensions.Hosting's factories hand a host, which disposes the container. Nothing else a consumer of this package sees changed.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- No longer references Microsoft.Extensions.Hosting.Abstractions, which .NET 11's shared framework includes.

## 0.4.0-alpha

- Version bumped in lockstep with the Compze.DependencyInjection package family (0.4.0-alpha). No functional changes.

## 0.3.0-alpha

- Initial pre-release
