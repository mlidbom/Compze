# Changelog

All notable changes to Compze.Tessaging.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Abstractions 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  its code unchanged. Compze.Tessaging's changelog says how to raise it.

## 0.109.0-alpha

- **An exactly-once tevent is sampled as the outbox stores it:** in the wrapper it is published in. `Tessage` sampled it without one, so
  nothing guarded the wrapper. The check fails once, storing a new sample of each tevent you list: commit them. The samples stored
  before still read, and you may delete them.
- **Fixed: most of a taggregate's exactly-once tevents couldn't be sampled.** The check demanded a value in `TaggregateId`, which a tevent
  gets only as its taggregate publishes it. List them with `Tessage<TTaggregate>(tevent)` of the new package
  Compze.Teventive.Tessaging.Testing.
- **A tevent already in its publisher's own wrapper can be listed:** `Tessage(wrappedTevent)`.

## 0.108.0-alpha

- The first release: this store's part of what Compze.Serialization.Testing had for every store until now.
