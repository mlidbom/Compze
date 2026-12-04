using System.Threading.Channels;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.Endpoints;
using Compze.Threading;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>The baseline reads declared by one subscriber instance. The control response acknowledges a pending read.
/// The application can take as long as it needs to complete that read.</summary>
sealed class BaselineReads : IDisposable
{
   readonly CancellationTokenSource _stopping = new();
   readonly Dictionary<EndpointId, Publisher> _publishers;
   internal Guid InstanceId { get; } = Guid.NewGuid();
   internal IReadOnlyCollection<EndpointId> Publishers => _publishers.Keys;

   internal BaselineReads(ILookup<EndpointId, Func<IScopeResolver, CancellationToken, Task>> registrations, IScopeFactory scopes) =>
      _publishers = registrations.ToDictionary(it => it.Key, it => new Publisher([..it.Select(read => new Read(scopes, read, _stopping.Token))]));

   internal bool Expects(EndpointId publisher) => _publishers.ContainsKey(publisher);
   internal bool HasConfirmationFrom(EndpointId publisher, Guid instance) => _publishers[publisher].HasConfirmationFrom(instance);

   internal BaselineAcknowledgement Accept(BaselineNotice notice) =>
      new(notice.SubscriberInstance == InstanceId && !_stopping.IsCancellationRequested
          && _publishers.TryGetValue(notice.Publisher, out var publisher) && publisher.Accept(notice));

   internal async Task StopAsync()
   {
      await _stopping.CancelAsync().caf();
      await Task.WhenAll(_publishers.Values.SelectMany(it => it.Reads).Select(it => it.Stopped)).caf();
   }

   public void Dispose() => _stopping.Dispose();

   sealed class Publisher(Read[] reads)
   {
      readonly IMonitor _monitor = IMonitor.New();
      internal Read[] Reads { get; } = reads;
      BaselineNotice? _latest;

      internal bool HasConfirmationFrom(Guid instance) => _monitor.Locked(() => _latest?.PublisherInstance == instance);

      internal bool Accept(BaselineNotice notice) => _monitor.Locked(() =>
      {
         if(_latest?.PublisherInstance == notice.PublisherInstance && _latest.Attachment == notice.Attachment && _latest.Number >= notice.Number) return true;
         _latest = notice;
         foreach(var read in Reads) read.Request();
         return true;
      });
   }

   sealed class Read
   {
      readonly Channel<bool> _pending = Channel.CreateBounded<bool>(1);
      readonly Func<IScopeResolver, CancellationToken, Task> _read;
      readonly IScopeFactory _scopes;
      readonly CancellationToken _stopping;

      internal Read(IScopeFactory scopes, Func<IScopeResolver, CancellationToken, Task> read, CancellationToken stopping)
      {
         _scopes = scopes;
         _read = read;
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
                  await _scopes.ExecuteInIsolatedScopeAsync(scope => _read(scope, _stopping)).caf();
                  failures = 0;
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { return; }
               catch(Exception failure) when(!_stopping.IsCancellationRequested)
               {
                  this.Log().Error(failure, "A subscriber baseline read failed. Its registration will read again.");
                  Request();
                  await BaselineRetry.DelayAsync(failures++, _stopping).caf();
               }
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
      }
   }
}
