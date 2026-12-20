---
name: standard-snames-and-terms
description: >-
  The shapes and the standard technical terms our code and texts use, as before-and-after pairs from our own code.
  Read it before choosing a sname for a new type or a public member, before renaming one, and when a doc comment, a
  message or a document needs a word for what code does.
---

# Standard snames and terms

Name each thing as most .NET code names such a thing, in the field's standard terms. A sname that is already conventional
stays as it is. Every pair below is from Compze or Cloyt: the "before" was in the code, and the user chose or approved the
"after".

## Shapes

**A type is a noun, with its modifiers first.**

| Before | After |
|---|---|
| `HProcesses.IWhatRunsAgentHarnesses` | `IAgentHarnessRunner` |
| `HSessions.HowAnHSessionBegan` | `HSessionOrigin` |
| `EndpointProcessLock.ALookForAnAsk` | `HandoverRequestPollResult` |
| `InTheApi.HandlersOfTheTopicResource` | `TopicResourceHandlers` |
| `Waiting.MessagesWaitingForAnAigent` | `AigentMessageQueue` |
| `Peers.IPeerMemory`, `Peers.RememberedPeer` | `IKnownPeers`, `KnownPeer` |
| `RemoteCallLifetime.HowItsTokenIsCancelled.OnAThreadOfItsOwn` | `TokenCancellationMode.DedicatedThread` |
| `Exceptions.EndpointNotReadyWithinPatienceException` | `EndpointNotReadyException` |
| `McpServer.SurroundingsOfTheTopicsServer` | `TopicsServerDependencies` |
| `StageOfAnAigentStart`, `OutcomeOfAnAigentStart` | `AigentStartStage`, `AigentStartOutcome` |

**A method is a verb.** A query may be a noun.

| Before | After |
|---|---|
| `EndpointProcessLock.LookAsync` | `PollForHandoverRequestAsync` |
| `ExactlyOnceEndpointBuilder.KeepTheTommandRunnerLocksIn` | `StoreTommandRunnerLocksIn` |
| `TestingEndpointHost.AwaitEndpointsAtRestAsync` | `AwaitNoTessagesInFlightAsync` |
| `TestingEndpointHost.AwaitEndpointsHaveMetEachOtherAsync` | `AwaitEndpointsHaveDiscoveredEachOtherAsync` |
| `HandledIn`, `AnsweredFrom`, for what carries out a tommand or a tuery | `Execute` |
| `WhyItCannotBeATag` | `GetValidationError` |

**A method that returns something is `Get…`, or `Find…` when it may find nothing.**

| Before | After |
|---|---|
| `InterprocessEndpointRegistry.AddressOfAsync` | `GetAddressAsync` |
| `ITaggregateJsonFiles.PathOf` | `GetPath` |
| `ITaggregateJsonFiles.TaggregateWhoseFileIs` | `FindTaggregate` |
| `ITaggregateStoreBulkReader.ReferencesToAll` | `GetAllReferences` |

**A builder's option is an imperative verb,** as .NET's builders have: `UseSqlServer`, `AddLogging`.

| Before | After |
|---|---|
| `ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses` | `EnableProcessHandover` |
| `MemoryImageStateStoreBuilder.StoredInJsonFiles` | `StoreInJsonFiles` |
| `MemoryImageStateStoreBuilder.LoadingOnThreads` | `LoadOnThreads` |
| `TaggregateFilesBuilder.AcceptingNonAtomicCommitsWithADatabase` | `AllowNonAtomicCommitsWithDatabase` |

**A callback is registered with `On…`.**

| Before | After |
|---|---|
| `ExactlyOnceEndpointBuilder.WhenClaimed` | `OnClaimed` |
| `ExactlyOnceEndpointBuilder.WhenAskedToHandOver` | `OnHandoverRequested` |

**No article and no possessive in a sname:** a, an, the, its, their. Where dropping it leaves a clause, the sname is
rebuilt as a noun or a verb.

| Before | After |
|---|---|
| `IEndpoint.HandOverToASuccessorAsync` | `HandOverToSuccessorAsync` |
| `MemoryImageStateStoreBuilder.StoredInTheDomainDatabase` | `StoreInDomainDatabase` |
| `IFileSystemInMemory.RestartTheMachine` | `RestartMachine` |
| `TestingEndpointHost.EnvironmentWithoutItsEndpointRegistry` | `EnvironmentWithoutEndpointRegistry` |

**A property, a field or a parameter is a noun.**

| Before | After |
|---|---|
| `EndpointBuilder.HandlerAvailabilityPatience(patience)` | `HandlerAvailabilityTimeout(timeout)` |
| `FailedTessage.FailedTries` | `FailedHandlingAttempts` |
| `TommandExecutionPolicy.MaximumConcurrentTries` | `MaximumConcurrentHandlingAttempts` |
| `Coordinator.Line`, `Coordinator.WorkAwaitingItsTime` | `ReadyQueue`, `DelayedWorkQueue` |
| `Why` | `Reason` |

## A sname that looks conventional and tells less

The new sname tells someone who has never used the thing at least as much as the old one did. Shorter is no reason.

| Before | First choice, turned down | After |
|---|---|---|
| `Aigents.ChangesSubscribedTo` | `Aigents.Subscriptions` | `Aigents.ChangeSubscriptions` |
| `Ui.GoingBackAndForward` | `Ui.Navigation` | `Ui.HistoryNavigation` |
| `Records.InTheMemoryImage` | `Records.Storage` | `Records.MemoryImageStorage` |
| `Ui.Hub` | `Ui.Client` | `Ui.TapiClient` |
| `src/HostingAnInstallation` | `src/Hosting` | `src/InstallationHosting` |
| `SpecificationRunner.WatchingClasses` | `Monitoring` | `ClassWatching`, since its type is `WatchedSpecificationRun` |
| `aigents what-ending-would-lose` | `aigents preview-end` | `aigents show-end-losses`, after `ClaudeCodeEndLosses` |
| `Cloyt.ClaudesSetupForCodex.csproj` | `Cloyt.CodexSetup.csproj` | kept: its types and its program say `ClaudesSetupForCodex` |
| `rehearse-a-publish-over-the-published-build` | `rehearse-publish-upgrade` | kept. The user: "rehearse what? If you had not told me I would have had no clue whatsoever what those commands where for" |

## Standard terms, in snames, comments, messages and documents

| What happens | The term | Not |
|---|---|---|
| Data is written to a database or a file | store. A store persists its taggregates | keep |
| A lock, a reference or a connection stays in use | hold | keep |
| Something stays the same through a change | retain, preserve | keep |
| One run of something that may fail, and running it again | attempt, retry | try, tries |
| An operation or a value is turned down | reject | refuse |
| A process or a caller wants something done | request | ask |
| A method gives its result | return | answer |
| A peer or a server gives its reply | respond | answer |
| Others learn that something happened | notify, report, announce | tell, hear of |
| A value shows something | indicate, determine | tell |
| Work can't go on until other work has | block | hold up |
| How long a wait may last | timeout | patience |
| An argument is given to a call | pass | hand |
| A resource is given up | release | let go of, give back |
| Looking at a state again and again | poll | look |
| Messages or work wait their turn | queue, enqueue | line, waiting |
| An endpoint has received another's advertisement | discover | meet |
| A thing comes to exist, and a thing starts to run | create, start | begin, launch |

In a sentence:

| Before | After |
|---|---|
| "The publishing endpoint keeps the schedule in its durable inbox." | "The publishing endpoint stores the schedule in its durable inbox." |
| "Each class the store keeps is mapped to a type identity." | "Each class the store persists is mapped to a type identity." |
| "…is marked failed at its first try, since no try can mend that." | "…is marked failed at its first handling attempt, since no attempt can fix that." |
| "A start refused once it asked says the running process didn't answer." | "A start rejected after its request says the running process didn't respond." |
| "It waits, holding no thread, until every tevent has been observed." | "It waits, without blocking a thread, until every tevent has been observed." |
| "The partitioner answers an `OrderingPartitionId`." | "The partitioner returns an `OrderingPartitionId`." |

## What to avoid

- **A coined word where the field has a term:** "patience" for a timeout, "peer memory" for the known peers, "at rest" for
  no tessages in flight.
- **Two words for one concept:** `AtLeastOnce.ITommandAttempt` beside `FailedTessage.FailedTries`. Both say attempt now.
- **A sname that leaves out what it is about:** `Administration.ITessageTryFailed` became
  `ITessageHandlingAttemptFailed`. The user: "There is no such thing as trying a tessage. There is such a thing as trying
  to handle a tessage."
- **An article, a possessive or a clause in a sname:** `ITypeMap.TypesMappedToAGuidOfTheirOwn`. The user: "OfTheirOwn
  makes my head explode." Of `IStoredJson.WhatTheRewriteLost`: "reading that sure is a What-the-F moment."
- **A sname that needs its doc comment to be understood.**
- **A second word for what the types already say:** "monitoring" beside `WatchedSpecificationRun`, "end previews" beside
  `ClaudeCodeEndLosses`.
- **A suffix made up to get past a collision,** or a namespace named for the kind of its types, such as `…Operations`,
  where the domain has a word.
- **A coined word in prose for something that has a sname:** "pin" for a `JsonPropertyName` attribute. The user: "Please
  stop using the name pin. Use the actual property name. Not some made up term that you came up with."
- **A message that calls an argument something else than its sname:** "A topic needs a title" while the parameter was
  `line`.

## What stays

- **Plain English with no technical term behind it:** "keeps failing", "tries to take the lock", "a tommand tells its one
  handler to do something".
- **A short "For" or "Of" where the compound would mislead:** `QuestionForTheUser`, not `UserQuestion`. The user: "I'm
  not a fan of absolute bans, sometimes it can be clearer."
- **A tevent's nesting,** which reads as a sentence: `IAigentTevent.Running.Began.Resumed`.
- **The tueries of a typermedia resource, which are nouns:** each is a link that a navigator follows, not a call that
  fetches. `EndpointAdministration.FailedTessagesOf`, `FailedTessagesPage.Next`.
- **`ForTevent`, `ForTommand` and `ForTuery` on the registrars,** which read as "register a handler for".
- **A sname whose length is its warning:**
  `TeventStoreTestingExtensions.ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize`.
- **`When_…` specification classes and their facts,** which are sentences.
- **The words of a vendor's format or protocol:** "connection refused" is TCP's.

## Our conventions

- **Suffixes:** `…Tommand`, `…Tuery`, `…Resource` for what a tapi's tuery returns, `…TestDouble`, `…Snapshot` for a
  taggregate as its store holds it, `…Reader` and `…Updater` for a taggregate's read and write sides.
- **A factory method** is `From…`, `Create` or `Parse`, not `Of` or `In` alone.
- **New snames are spelled in American English.**
- **A rename never changes what is stored or sent:** a SQL column, a JSON key, an enum member stored as text, a file's
  name. The stored spelling is a literal: `public const string Id = "Id"; //Not nameof so that code refactoring does not break storage`.
  Nor a literal that is compared with what an installed build wrote, such as a type's stored name in a SQL `LIKE`.
