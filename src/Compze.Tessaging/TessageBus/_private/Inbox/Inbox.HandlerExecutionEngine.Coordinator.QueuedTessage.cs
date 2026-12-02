using Compze.Tessaging.Administration;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging.TessageBus._private.TessageHandling;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>The handling of one received tessage: tried, and tried again while it fails, for as long as the endpoint's<br/>
         /// <see cref="RetryPolicy"/> allow, and then marked failed. Until it is handled or marked failed, a tessage that keeps its<br/>
         /// place in the order (<see cref="HandlingOrder.AsAdmitted"/>) holds up every other tessage that keeps its place.</summary>
         ///<remarks>A try counts only when the endpoint could record it. When it couldn't, such as when the endpoint's database<br/>
         /// is unreachable, it is the endpoint that is failing, not the tessage: the tessage is tried again once the endpoint<br/>
         /// has waited, and neither the try nor the wait counts toward its failing time. Stopping the endpoint's handling ends a wait to<br/>
         /// be tried again, and cancels the token a running try's handlers were handed; a try that fails once handling has<br/>
         /// stopped doesn't count either. The tessage is then left unhandled for the recovery scan at the endpoint's next start.</remarks>
         // ReSharper disable once MemberCanBePrivate.Local Resharper is just confused....
         internal class HandlerExecutionTask
         {
            internal readonly TransportTessage.InComing TransportTessage;
            readonly Coordinator _coordinator;
            readonly Func<object, IUnitOfWorkResolver, CancellationToken, Task> _tessageTask;
            readonly ITaskRunner _taskRunner;
            readonly ITessageStorage _tessageStorage;
            readonly IScopeFactory _scopeFactory;
            readonly TessageHandlerExecutor _executor;
            readonly RetryPolicy _retryPolicy;
            readonly AdministrationTeventDispatcher _administrationTevents;
            readonly CancellationToken _stopping;

            ///<summary>How long the transaction of a try of the tessage's handling may run before it times out, as its handlers'<br/>
            /// registrations chose.</summary>
            readonly TimeSpan _transactionTimeout;
            readonly HandlingRetrySchedule _handlerFailures = new();
            readonly HandlingRetrySchedule _endpointFailures = new();

            ///<summary>How the tessage's handling has failed, up to its last recorded failed try, this endpoint's earlier<br/>
            /// processes included.</summary>
            HandlingFailuresSoFar _failuresSoFar;

            ///<summary>When the time that counts toward the failing time of <see cref="_failuresSoFar"/> began: when this<br/>
            /// execution began, when its last failed try was recorded, or when a wait for the endpoint ended. A<br/>
            /// <see cref="Stopwatch"/> timestamp.</summary>
            long _failingClockStartedAt;

            ///<summary>True once the next try is the one made as the tessage's retries run out: after it fails, the tessage is<br/>
            /// marked failed, however close to the limit the clock then reads. A wait ends a little early or late by the<br/>
            /// stopwatch, and the last try is decided, not measured.</summary>
            bool _theNextTryIsTheLast;

            internal TessageId TessageId { get; }

            ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
            internal EndpointId Sender { get; }

            ///<summary>Whether the tessage keeps its place in the order the inbox handles tessages in, as its handlers' registrations<br/>
            /// chose (<see cref="HandlingOrder"/>).</summary>
            internal bool KeepsItsPlaceInTheOrder { get; }

            ///<summary>True for a tessage the endpoint sent itself, which took its place in the line as it was admitted, in its<br/>
            /// sender's transaction. False for one the recovery scan enqueued, whatever sent it: such tessages are in the line<br/>
            /// before any the endpoint sends itself in this process.</summary>
            internal bool IsSentByTheEndpointToItself { get; }

            ///<summary>True while the transaction of the sender of a tessage the endpoint sent itself hasn't committed: the tessage<br/>
            /// has its place in the line, and neither it nor any tessage the endpoint sent itself behind it may be handled yet.</summary>
            internal bool AwaitsItsSendersCommit { get; private set; }

            ///<summary>The sender of this tessage, which the endpoint sent itself, committed: the tessage may be handled.</summary>
            internal void ItsSenderCommitted() => AwaitsItsSendersCommit = false;

            const string ExecuteTaskName = $"{nameof(HandlerExecutionTask)}_{nameof(Execute)}";

            public void Execute() => _taskRunner.Run(ExecuteTaskName, ExecuteCoreAsync);

            async Task ExecuteCoreAsync()
            {
               _failingClockStartedAt = Stopwatch.GetTimestamp();
               try
               {
                  await HandleTryingAgainWhileItFailsAsync().caf();
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested)
               {
                  this.Log().Info($"Leaving tessage {TessageId} unhandled: the endpoint stopped handling while the tessage was being tried, or waited to be tried again. The recovery scan at the endpoint's next start enqueues it again, ahead of the tessages behind it.");
                  _coordinator.LeftUnhandledAtStop(this);
               }
            }

            async Task HandleTryingAgainWhileItFailsAsync()
            {
               while(true)
               {
                  _stopping.ThrowIfCancellationRequested();

                  if(await TryHandleAsync().caf() is not {} failure)
                  {
                     _coordinator.Succeeded(this);
                     return;
                  }

                  //A try that fails once handling has stopped is the endpoint stopping, not the tessage failing: its handlers were
                  //handed the stopping token, cancelled, and gave up. So the try doesn't count, and the tessage is left unhandled
                  //for the next start.
                  _stopping.ThrowIfCancellationRequested();

                  var recording = await RecordFailedTryAsync(failure).caf();
                  if(recording == FailedTryRecording.AlreadyHandled)
                  {
                     _coordinator.Succeeded(this);
                     return;
                  }
                  if(recording == FailedTryRecording.NotRecorded)
                  {
                     await WaitForTheEndpointAsync().caf();
                     continue;
                  }

                  if(_theNextTryIsTheLast || _retryPolicy.GivesUpAfterFailingFor(_failuresSoFar.FailingTime))
                  {
                     await MarkFailedAsync(failure).caf();
                     return;
                  }

                  await WaitBeforeTryingAgainAsync(failure).caf();
               }
            }

            ///<summary>One try: a unit of work that claims the tessage, runs its handlers and marks it succeeded, all of which<br/>
            /// commit or roll back as one.</summary>
            ///<returns>Null when the tessage was handled, or was not this execution's to handle; otherwise what the try failed with.</returns>
            async Task<Exception?> TryHandleAsync()
            {
               var claimed = true;
               try
               {
                  //A unit of work, so that what the handler's work finds from the transaction alone, such as the taggregate
                  //stores' unit of work, finds this one.
                  await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
                  {
                     //The claim rides this handling transaction, so it and the handler's work commit or roll back as one:
                     //a second execution of the same tessage - whatever produced it - skips before running any handler.
                     if(!await _tessageStorage.TryClaimForHandlingAsync(TransportTessage, _stopping).caf())
                     {
                        claimed = false;
                        return;
                     }
                     //The success write is provisional until the handler's transaction commits. Do the cancellable SQL
                     //before entering the handler: a handler that completes despite forced stop can still commit its work.
                     await _tessageStorage.MarkAsSucceededAsync(TransportTessage, _stopping).caf();
                     _stopping.ThrowIfCancellationRequested();
                     await _tessageTask(TransportTessage.DeserializeTessageAndCacheForNextCall(), unitOfWork, _stopping).caf();
                  }, _transactionTimeout).caf();
               }
#pragma warning disable CA1031 //Whatever a try fails with, the tessage is tried again or marked failed: see HandleTryingAgainWhileItFailsAsync.
               catch(Exception exception)
#pragma warning restore CA1031
               {
                  return exception;
               }

               if(claimed) this.Log().Debug($"Transactional tessage {TessageId} completed successfully");
               else this.Log().Info($"Skipping tessage {TessageId}: it is not this execution's to handle - its handling already finished, or another live handling execution holds its claim.");
               return null;
            }

            enum FailedTryRecording { Recorded, AlreadyHandled, NotRecorded }

            ///<summary>Records the failed try, adding the time since <see cref="_failingClockStartedAt"/> to the tessage's<br/>
            /// failing time. Only a recorded try counts toward the retry policy.</summary>
            async Task<FailedTryRecording> RecordFailedTryAsync(Exception failure)
            {
               var failuresSoFar = _failuresSoFar.AndAFailedTryAfterFailingFor(_failuresSoFar.FailingTime + Stopwatch.GetElapsedTime(_failingClockStartedAt));
               HandlingFailure details;
#pragma warning disable CA1031 // Consumer exception properties can fail before the database is touched.
               //bug: A throwing Message or StackTrace getter prevents the retry policy from ever counting this failure.
               //   HandlingFailure.Of should produce diagnostic text even when the exception cannot describe itself.
               try { details = HandlingFailure.Of(failure); }
               catch(Exception unreadable)
               {
                  this.Log().Error(unreadable, $"Cannot prepare the failed try of tessage {TessageId} for storage.");
                  return FailedTryRecording.NotRecorded;
               }
#pragma warning restore CA1031
               //CancelAsync publishes the token in the same turn as StopDispatching. Take permission to write
               //after reading the consumer's exception properties. A stop can still roll back the database write before commit.
               _stopping.ThrowIfCancellationRequested();
               try
               {
                  if(!await _tessageStorage.TryRecordFailedTryAsync(TransportTessage, details, failuresSoFar.FailingTime, _stopping).caf())
                     return FailedTryRecording.AlreadyHandled;
               }
#pragma warning disable CA1031 // A failed acknowledgement needs a locking read to establish whether the write committed.
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { throw; }
               catch(Exception recordingFailure)
#pragma warning restore CA1031
               {
                  this.Log().Error(recordingFailure, $"Checking whether the failed try of tessage {TessageId} committed.");
                  if((await ReadFailureStateUntilKnownAsync().caf()).FailedTries != failuresSoFar.FailedTries) return FailedTryRecording.NotRecorded;
               }

               _failuresSoFar = failuresSoFar;
               _failingClockStartedAt = Stopwatch.GetTimestamp();
               _endpointFailures.Succeeded();
               _coordinator.RecordedFailedTry(this, failure);
               _administrationTevents.PublishTessageTryFailed(AsFailingTessage(), failure);
               return FailedTryRecording.Recorded;
            }

            ///<summary>Waits while the endpoint itself is failing. The wait doesn't count toward the tessage's failing time.</summary>
            async Task WaitForTheEndpointAsync()
            {
               await Task.Delay(_endpointFailures.DelayAfterAnotherFailure(), _stopping).caf();
               _failingClockStartedAt = Stopwatch.GetTimestamp();
            }

            async Task WaitBeforeTryingAgainAsync(Exception failure)
            {
               var delay = _handlerFailures.DelayAfterAnotherFailure();
               if(_retryPolicy.TimeLeftAfterFailingFor(_failuresSoFar.FailingTime) is {} timeLeft && timeLeft <= delay)
               {
                  delay = timeLeft;
                  _theNextTryIsTheLast = true;
               }

               this.Log().Warning(failure, $"Handling tessage {TessageId}, sent by endpoint {Sender}, failed. It is tried again in {delay}: {_failuresSoFar.FailedTries} tries of it have failed, for {_failuresSoFar.FailingTime}, and the endpoint's retry policy is {_retryPolicy}.");
               _coordinator.StartedWaitingToBeTriedAgain();
               try
               {
                  await Task.Delay(delay, _stopping).caf();
               }
               finally
               {
                  _coordinator.StoppedWaitingToBeTriedAgain();
               }
            }

            ///<summary>Marks the tessage failed, trying again for as long as the endpoint can't record it, and lets the endpoint go<br/>
            /// on with the tessages behind it.</summary>
            async Task MarkFailedAsync(Exception lastFailure)
            {
               while(!await TryMarkFailedAndLeaveTheLineAsync(lastFailure).caf())
               {
                  await Task.Delay(_endpointFailures.DelayAfterAnotherFailure(), _stopping).caf();
               }
            }

            ///<summary>Marks the tessage failed and releases it from the line in one turn among the changes of failed marks (see<br/>
            /// <see cref="Coordinator.MarkFailedInTurnAsync{TResult}"/>), so that no retry finds it marked failed while the line<br/>
            /// still holds it, and then publishes that it was marked failed, so that a retry it prompts is taken. False when the<br/>
            /// endpoint couldn't mark it.</summary>
            async Task<bool> TryMarkFailedAndLeaveTheLineAsync(Exception lastFailure) =>
               await _coordinator.MarkFailedInTurnAsync(async () =>
               {
                  if(await TryMarkFailedAsync().caf() is not {} markedFailedUtc) return false;

                  this.Log().Error(lastFailure, $"Marked tessage {TessageId}, sent by endpoint {Sender}, failed: {_failuresSoFar.FailedTries} tries of it failed, for {_failuresSoFar.FailingTime}, and the endpoint's retry policy is {_retryPolicy}. It isn't handled again until it is retried, and the endpoint goes on with the tessages behind it.");
                  _coordinator.Failed(this, lastFailure);
                  _administrationTevents.PublishTessageMarkedFailed(AsFailingTessage(), markedFailedUtc, lastFailure);
                  return true;
               }).caf();

            ///<summary>Marks the tessage failed, answering when, as recorded. Null when the endpoint couldn't mark it.</summary>
            async Task<DateTime?> TryMarkFailedAsync()
            {
               try
               {
                  return await _tessageStorage.MarkAsFailedAsync(TransportTessage, _stopping).caf();
               }
#pragma warning disable CA1031 //Whatever marking fails with, it is the endpoint that is failing: logged, and marking is tried again once the endpoint has waited.
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { throw; }
               catch(Exception markingFailure)
#pragma warning restore CA1031
               {
                  this.Log().Error(markingFailure, $"Checking whether the failed mark of tessage {TessageId} committed.");
                  return (await ReadFailureStateUntilKnownAsync().caf()).MarkedFailedUtc;
               }
            }

            //This execution still owns its place. Stop can bound the caller's wait, but a successor cannot
            //take over until the database has settled the write. Administrative retry also waits for a marking turn.
            async Task<(int FailedTries, DateTime? MarkedFailedUtc)> ReadFailureStateUntilKnownAsync()
            {
               while(true)
               {
                  //bug: A disconnected writer can keep its database row lock until the server reaps the connection.
                  //   The locking read, and hence endpoint handover, can wait for that connection even on a healthy server.
                  try { return await _tessageStorage.ReadFailureStateAsync(TessageId).caf(); }
#pragma warning disable CA1031 // An unavailable database delays handover. Never infer an uncommitted write from a lost reply.
                  catch(Exception unavailable)
#pragma warning restore CA1031
                  {
                     //bug: A missing row or invalid mapping is permanent. Classify transient storage failures so
                     //   programming errors can be reported as fatal while this execution still holds its place.
                     this.Log().Error(unavailable, $"Waiting to resolve the failure record for tessage {TessageId}.");
                     await Task.Delay(_endpointFailures.DelayAfterAnotherFailure()).caf();
                  }
               }
            }

            ///<summary>The tessage as an administration tevent tells of it now: a snapshot, which the tevent is made from later, off<br/>
            /// the handling's path.</summary>
            FailingTessage AsFailingTessage() =>
               new(TessageId, Sender, TransportTessage.TessageTypeId.Type, TransportTessage.DeserializedApplicationTessage, _failuresSoFar.FailedTries, _failuresSoFar.FailingTime);

            internal HandlerExecutionTask(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar, InboxHandlingChoices inboxHandling, bool sentByTheEndpointToItself, Coordinator coordinator, ITaskRunner taskRunner, ITessageStorage tessageStorage, IScopeFactory scopeFactory, TessageHandlerExecutor executor, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, CancellationToken stopping)
            {
               TessageId = transportTessage.TessageId;
               TransportTessage = transportTessage;
               Sender = sender;
               KeepsItsPlaceInTheOrder = inboxHandling.Order == HandlingOrder.AsAdmitted;
               _transactionTimeout = inboxHandling.TransactionTimeout;
               IsSentByTheEndpointToItself = sentByTheEndpointToItself;
               AwaitsItsSendersCommit = sentByTheEndpointToItself;
               _failuresSoFar = failuresSoFar;
               _coordinator = coordinator;
               _taskRunner = taskRunner;
               _tessageStorage = tessageStorage;
               _scopeFactory = scopeFactory;
               _executor = executor;
               _retryPolicy = retryPolicy;
               _administrationTevents = administrationTevents;
               _stopping = stopping;
               _tessageTask = CreateTessageTask();
            }

            //Refactor: Switching should not be necessary. See also inbox.
            Func<object, IUnitOfWorkResolver, CancellationToken, Task> CreateTessageTask() =>
               TransportTessage.TessageTypeEnum switch
               {
                  //The whole wrapped tevent travels the wire, so a received tevent arrives already wrapped; Wrapped normalizes and passes it through unchanged.
                  TransportTessageType.ExactlyOnceTevent  => (tessage, unitOfWork, cancellationToken) => _executor.ExecuteTeventHandlersAsync(PublisherTevent.Wrapped((ITevent)tessage), unitOfWork, cancellationToken),
                  TransportTessageType.ExactlyOnceTommand => (tessage, unitOfWork, cancellationToken) => _executor.ExecuteTommandHandlerAsync((IExactlyOnceTommand)tessage, unitOfWork, cancellationToken),
                  TransportTessageType.BestEffortTevent => throw new ArgumentOutOfRangeException(),
                  _                                     => throw new ArgumentOutOfRangeException()
               };
         }
      }
   }
}
