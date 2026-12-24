using System.Threading.Channels;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging._internal.SystemBX.TransactionsBX;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>The notification handlers declared by one subscriber instance. The control response acknowledges pending invocations.
/// The application can complete each invocation independently of the publisher.</summary>
sealed class SubscriptionNotificationHandlers : IDisposable
{
   readonly CancellationTokenSource _stopping = new();
   readonly Dictionary<EndpointId, Publisher> _publishers;
   readonly EndpointInstance _instance;
   internal IReadOnlyCollection<EndpointId> Publishers => _publishers.Keys;

   internal SubscriptionNotificationHandlers(ILookup<EndpointId, Func<IScopeResolver, CancellationToken, Task>> registrations, IScopeFactory scopes, EndpointInstance instance, SubscriptionNotificationRetry retry)
   {
      _instance = instance;
      _publishers = registrations.ToDictionary(it => it.Key, it => new Publisher([..it.Select(handler => new Handler(scopes, handler, retry, _stopping.Token))]));
   }

   internal bool HasHandlersFor(EndpointId publisher) => _publishers.ContainsKey(publisher);
   internal bool HasConfirmationFrom(EndpointId publisher, Guid instance) => _publishers[publisher].HasConfirmationFrom(instance);

   ///<summary>Whether <paramref name="notice"/> is for this endpoint instance, from a publisher a handler is registered for, and<br/>
   /// arrives before the handlers stopped.</summary>
   internal bool CanAccept(DeliveryStartedOrResumedNotice notice) =>
      notice.SubscriberInstance == _instance.Id && !_stopping.IsCancellationRequested && _publishers.ContainsKey(notice.Publisher);

   ///<summary>Requests the handlers of the notice's publisher, unless they were requested for this notice, or a later one of the<br/>
   /// same attachment, already. Called once <see cref="DeliveringPublisherInstances"/> has let the notice through.</summary>
   internal void Accept(DeliveryStartedOrResumedNotice notice)
   {
      if(!_stopping.IsCancellationRequested) _publishers[notice.Publisher].Accept(notice);
   }

   ///<summary>Requests the handlers of <paramref name="publisher"/>, if any are registered for it: delivery from it started<br/>
   /// again with no start notice, as when an earlier instance of it took the place of a newer one that is gone.</summary>
   internal void RequestHandlersFor(EndpointId publisher)
   {
      if(!_stopping.IsCancellationRequested && _publishers.TryGetValue(publisher, out var publisherHandlers)) publisherHandlers.RequestAllHandlers();
   }

   internal async Task StopAsync()
   {
      await _stopping.CancelAsync().caf();
      await Task.WhenAll(_publishers.Values.SelectMany(it => it.Handlers).Select(it => it.Stopped)).caf();
   }

   public void Dispose() => _stopping.Dispose();

   sealed class Publisher(Handler[] handlers)
   {
      readonly IMonitor _monitor = IMonitor.New();
      internal Handler[] Handlers { get; } = handlers;
      DeliveryStartedOrResumedNotice? _latest;

      internal bool HasConfirmationFrom(Guid instance) => _monitor.Locked(() => _latest?.PublisherInstance == instance);

      internal void Accept(DeliveryStartedOrResumedNotice notice) => _monitor.Locked(() =>
      {
         if(_latest?.PublisherInstance == notice.PublisherInstance && _latest.Attachment == notice.Attachment && _latest.Number >= notice.Number) return;
         _latest = notice;
         RequestAllHandlers();
      });

      internal void RequestAllHandlers()
      {
         foreach(var handler in Handlers) handler.Request();
      }
   }

   sealed class Handler
   {
      readonly Channel<bool> _pending = Channel.CreateBounded<bool>(1);
      readonly Func<IScopeResolver, CancellationToken, Task> _handler;
      readonly IScopeFactory _scopes;
      readonly SubscriptionNotificationRetry _retry;
      readonly CancellationToken _stopping;
      ///<summary>Reports the handler's failed invocations to the log once per run of them, rather than at every retry.</summary>
      readonly IDeduplicatingFailureReporter _invocationFailures;

      internal Handler(IScopeFactory scopes, Func<IScopeResolver, CancellationToken, Task> handler, SubscriptionNotificationRetry retry, CancellationToken stopping)
      {
         _scopes = scopes;
         _retry = retry;
         _handler = handler;
         _stopping = stopping;
         _invocationFailures = IDeduplicatingFailureReporter.New(
            onFailure: failure => this.Log().Error(failure, "A best-effort subscription notification handler failed. Its invocation will be retried, and the log reports again only a failure that differs, and the invocation that succeeds."),
            onRecovery: () => this.Log().Info("A best-effort subscription notification handler that failed succeeds again."));
         Stopped = Task.RunOutsideTransactionScopeAsync(RunAsync);
      }

      ///<summary>Completes once the handler runs no more. The handler, and whatever it starts and leaves running, is inside no<br/>
      /// <see cref="System.Transactions.TransactionScope"/>, also when the endpoint was built inside one.</summary>
      internal Task Stopped { get; }
      internal void Request() => _pending.Writer.TryWrite(true);

      async Task RunAsync()
      {
         try
         {
            var failures = 0;
            while(await _pending.Reader.WaitToReadAsync(_stopping).caf())
            {
               _stopping.ThrowIfCancellationRequested();
               _pending.Reader.TryRead(out _);
               try
               {
                  await _scopes.ExecuteInIsolatedScopeAsync(scope => _handler(scope, _stopping)).caf();
                  failures = 0;
                  _invocationFailures.ReportSuccess();
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { return; }
               catch(Exception failure) when(!_stopping.IsCancellationRequested)
               {
                  _invocationFailures.Report(failure);
                  Request();
                  await _retry.DelayAsync(failures++, _stopping).caf();
               }
               //The stop cancelled the handler, which ended with a failure of its own: as when its call to another endpoint no longer waits.
               //The endpoint's next start runs the handler again.
               catch(Exception failure) when(_stopping.IsCancellationRequested)
               {
                  _invocationFailures.Report(failure);
                  return;
               }
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
      }
   }
}
