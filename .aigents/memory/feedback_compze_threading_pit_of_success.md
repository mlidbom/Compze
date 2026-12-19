---
name: compze-threading-pit-of-success
description: "Compze.Threading (and .Interprocess) holds only well-thought-out, stable, tested synchronization abstractions; a one-consumer special need stays in its repository"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 6be2c88a-5d10-4283-b8ed-0924885bc571
  modified: 2026-11-26T21:39:33.188Z
---

Compze.Threading and Compze.Threading.Interprocess hold only synchronization abstractions that are well thought out,
stable and tested. A special need of one consumer stays in that consumer's repository, however general its code.

Magnus, 2026-11-26, moving IProcessSemaphore out to Cloyt, its only user: "We do not want abstractions that are
not well thought out, stable and tested in Compze.Threading. It is supposed to be pit of success stable thread
synchronization library, not a dumping ground for whatever special case need comes up at a particular moment."

**Why:** the semaphore came in on 2026-11-24 for Cloyt's SandboxAdmission. Its first real load found a flaw within
the day: a take waited behind takes that were only finishing. Earlier the same day he declined lock-free sharing between
thread priorities, after asking three questions: is it a common need, is the design sure enough for a library about to
go stable, and would having it in Compze make the consumer's life much easier.

**How to apply:** ask those three questions of every proposed Threading primitive before recommending it, and of an
existing one when a consumer finds it lacking. A no means it belongs in the consumer's repository. Since 2026-12-19
threading-head owns Compze.Threading, its own fproj, and weighs such wishes; a Compze aigent asks these questions before
it sends one.
Related: [[shared-helper-library-dependencies]], [[utilities-are-their-own-fproj]].
