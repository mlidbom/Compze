using System.Threading.Channels;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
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

   internal SubscriptionNotificationHandlers(ILookup<EndpointId, Func<IScopeResolver, CancellationToken, Task>> registrations, IScopeFactory scopes, EndpointInstance instance)
   {
      _instance = instance;
      _publishers = registrations.ToDictionary(it => it.Key, it => new Publisher([..it.Select(handler => new Handler(scopes, handler, _stopping.Token))]));
   }

   internal bool Expects(EndpointId publisher) => _publishers.ContainsKey(publisher);
   internal bool HasConfirmationFrom(EndpointId publisher, Guid instance) => _publishers[publisher].HasConfirmationFrom(instance);

   internal SubscriptionAcknowledgement Accept(DeliveryStartedOrResumedNotice notice) =>
      new(notice.SubscriberInstance == _instance.Id && !_stopping.IsCancellationRequested
          && _publishers.TryGetValue(notice.Publisher, out var publisher) && publisher.Accept(notice));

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

      internal bool Accept(DeliveryStartedOrResumedNotice notice) => _monitor.Locked(() =>
      {
         if(_latest?.PublisherInstance == notice.PublisherInstance && _latest.Attachment == notice.Attachment && _latest.Number >= notice.Number) return true;
         _latest = notice;
         foreach(var handler in Handlers) handler.Request();
         return true;
      });
   }

   sealed class Handler
   {
      readonly Channel<bool> _pending = Channel.CreateBounded<bool>(1);
      readonly Func<IScopeResolver, CancellationToken, Task> _handler;
      readonly IScopeFactory _scopes;
      readonly CancellationToken _stopping;

      internal Handler(IScopeFactory scopes, Func<IScopeResolver, CancellationToken, Task> handler, CancellationToken stopping)
      {
         _scopes = scopes;
         _handler = handler;
         _stopping = stopping;
         Stopped = TransactionScopeCe.SuppressAmbientAsync(RunAsync);
      }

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
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { return; }
               catch(Exception failure) when(!_stopping.IsCancellationRequested)
               {
                  this.Log().Error(failure, "A best-effort subscription notification handler failed. Its invocation will be retried.");
                  Request();
                  await SubscriptionNotificationRetry.DelayAsync(failures++, _stopping).caf();
               }
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
      }
   }
}
