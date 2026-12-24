using System.Transactions;
using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting._private;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging._internal.SystemBX.TransactionsBX;
using Compze.Threading.Tasks;

namespace Compze.Hosting;

///<summary>
/// The <see cref="IEndpointHost"/> mechanism: a convenience owning several endpoints' lifecycles in one process. Each
/// registered endpoint-declaration is built on a fresh container builder from the factory the host was created with
/// (<see cref="IEndpointHost.RegisterEndpoint(IExactlyOnceEndpointDeclaration)"/>); starting the host starts every endpoint,
/// each driving its own phase ordering (see <see cref="IEndpoint.StartAsync"/>), and disposing it disposes them. The host
/// adds nothing an endpoint cannot do alone — endpoints are first-class — and it never knows what an endpoint can do: that
/// is decided entirely by the endpoint's declaration and environment.
///
/// Production hosts are created via <see cref="Production.Create(Func{IContainerBuilder}, IEndpointEnvironment)"/>; tests use the testing host in
/// Compze.Tessaging.Hosting.Testing, which subclasses this mechanism.
///</summary>
public class EndpointHost : IEndpointHost
{
   readonly Func<IContainerBuilder> _containerFactory;
   readonly List<Endpoint> _endpoints = [];
   public IReadOnlyList<IEndpoint> Endpoints => _endpoints;

   protected EndpointHost(Func<IContainerBuilder> containerFactory) => _containerFactory = containerFactory;

   ///<summary>The one <see cref="IEndpointEnvironment"/> every endpoint of this host runs in by default — what<br/>
   /// <see cref="RegisterEndpoint(IExactlyOnceEndpointDeclaration)"/> builds each declaration in. Public so a composition<br/>
   /// needing the shared environment plus something extra can wrap it in a decorating <see cref="IEndpointEnvironment"/><br/>
   /// and register through <see cref="RegisterEndpoint(IExactlyOnceEndpointDeclaration, IEndpointEnvironment)"/>.<br/>
   /// Reading it on a host created without one fails loud: building an endpoint-declaration takes an environment.</summary>
   public IEndpointEnvironment Environment
   {
      get
      {
         State.Assert(field is not null, () => $"This host was created without an {nameof(IEndpointEnvironment)}, and building an endpoint-declaration takes one: create the host with EndpointHost.Production.Create(containerFactory, environment).");
         return field!;
      }
      protected set;
   }

   public static class Production
   {
      public static IEndpointHost Create(Func<IContainerBuilder> containerFactory) => new EndpointHost(containerFactory);

      ///<summary>Creates a production host that builds every registered endpoint-declaration (<see cref="EndpointDeclaration{TIdentity}"/>) in <paramref name="environment"/>.</summary>
      public static IEndpointHost Create(Func<IContainerBuilder> containerFactory, IEndpointEnvironment environment) =>
         new EndpointHost(containerFactory) { Environment = environment };
   }

   TEndpoint RegisterEndpoint<TEndpoint>(Func<IContainerBuilder, TEndpoint> composeEndpoint) where TEndpoint : Endpoint
   {
      var endpoint = composeEndpoint(_containerFactory());
      _endpoints.Add(endpoint);
      return endpoint;
   }

   public ExactlyOnceEndpoint RegisterEndpoint(IExactlyOnceEndpointDeclaration declaration) => RegisterEndpoint(declaration, Environment);

   public BestEffortEndpoint RegisterEndpoint(IBestEffortEndpointDeclaration declaration) => RegisterEndpoint(declaration, Environment);

   public ExactlyOnceEndpoint RegisterEndpoint(IExactlyOnceEndpointDeclaration declaration, IEndpointEnvironment environment) =>
      RegisterEndpoint(containerBuilder => declaration.Build(containerBuilder, GetBuildEnvironment(environment)));

   public BestEffortEndpoint RegisterEndpoint(IBestEffortEndpointDeclaration declaration, IEndpointEnvironment environment) =>
      RegisterEndpoint(containerBuilder => declaration.Build(containerBuilder, GetBuildEnvironment(environment)));

   ///<summary>The host can decorate <paramref name="registeredEnvironment"/> before building an endpoint.</summary>
   internal virtual IEndpointEnvironment GetBuildEnvironment(IEndpointEnvironment registeredEnvironment) => registeredEnvironment;

   bool _isStarted;
   readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Task? _fatalStopMonitor;

   public Task Stopped
   {
      get
      {
         //review-naming: IEndpointHost.Stopped, named as IEndpoint.Stopped is. (unmappable-advertised-types, 2026-11-28)
         return _stopped.Task;
      }
   }

   public async Task StartAsync(CancellationToken cancellationToken = default)
   {
      State.Assert(Transaction.Current == null,
                   () => "The host was started inside a transaction, and starting its endpoints can't take part in one: it claims each endpoint, announces it and begins to handle tessages, none of which a rollback would undo. Nothing has started. Start it outside the transaction.");
      State.Assert(!_isStarted, Endpoints.None(endpoint => endpoint.IsRunning));
      this.Log().Info($"Starting with {Endpoints.Count} endpoint(s)");

      var starts = EndpointOperationBatch.Run("start", _endpoints, endpoint => endpoint.StartAsync(cancellationToken));
      await starts.AwaitCompletionAsync().caf();
      if(!starts.Succeeded) throw await RollBackStartupAsync(starts, cancellationToken).caf();

      _isStarted = true;
      //It outlives any TransactionScope of the caller's, such as one that suppresses the transaction.
      IReadOnlyList<Endpoint> startedEndpoints = [.._endpoints];
      _fatalStopMonitor = Task.RunOutsideTransactionScopeAsync(() => StopRemainingEndpointsOnFailureAsync(startedEndpoints));
   }

   ///<summary>Unwinds a start that failed or was cancelled, so that it leaves no endpoint running: stops each endpoint whose own start<br/>
   /// completed, gracefully unless <paramref name="cancellationToken"/> is cancelled. Each of the other endpoints left nothing of itself<br/>
   /// running as its start ended (<see cref="IEndpoint.StartAsync"/>). Returns what ended the start, for the start to throw: the failures of the<br/>
   /// endpoints' <paramref name="starts"/> and of the stops, or, when the start was cancelled and none failed, the cancellation.</summary>
   async Task<Exception> RollBackStartupAsync(EndpointOperationBatch starts, CancellationToken cancellationToken)
   {
      var wasCancelled = cancellationToken.IsCancellationRequested;
      this.Log().Info($"Stopping the endpoints that started: the host's start {(wasCancelled ? "was cancelled" : "failed")}");
      var stops = EndpointOperationBatch.Run("stop", starts.SuccessfulEndpoints, endpoint => endpoint.StopAsync(cancellationToken));
      await stops.AwaitCompletionAsync().caf();
      return wasCancelled ? CreateStartupCancellationException() : EndpointOperationFailure.CreateAggregateException([..starts.Failures, ..stops.Failures]);

      Exception CreateStartupCancellationException()
      {
         EndpointOperationFailure[] failures = [..starts.Failures.Concat(stops.Failures).Where(it => !it.WasCancelled)];
         return failures.Length > 0
                   ? EndpointOperationFailure.CreateAggregateException(failures, context: "The host's start was cancelled")
                   : new OperationCanceledException("The host's start was cancelled, and its endpoints have stopped.", cancellationToken);
      }
   }

   ///<summary>Requests a stop of the other endpoints on the first failure. A fatal failure with work still running<br/>
   /// faults the host immediately. The watcher continues through the remaining endpoints' stop outcomes.</summary>
   async Task StopRemainingEndpointsOnFailureAsync(IReadOnlyList<Endpoint> endpoints)
   {
      var pending = endpoints.ToDictionary(endpoint => endpoint.Stopped);
      Task? stoppingOthers = null;
      while(pending.Count > 0)
      {
         var stopped = await Task.WhenAny(pending.Keys).caf();
         var endpoint = pending[stopped];
         pending.Remove(stopped);
         if(!stopped.IsFaulted) continue;

         if(endpoint.HasReportedFatalFailureBeforeStopCompletion) _stopped.TrySetException(stopped.Exception!.InnerExceptions);
         if(stoppingOthers != null) continue;
         //todo:review: whether a host should stop its other endpoints when one stops on a failure is to be considered. They may
         //   well go on alone, as endpoints in processes of their own would. Accepted for now (Magnus, 2026-11-29).
         this.Log().Critical(stopped.Exception!, "An endpoint stopped on a failure: stopping the host's other endpoints.");
         stoppingOthers = Task.WhenAll(endpoints.Where(other => !other.Stopped.IsCompleted).Select(other => other.StopAsync()));
      }

      if(stoppingOthers != null) await stoppingOthers.caf(ConfigureAwaitOptions.SuppressThrowing);
      var failures = endpoints.SelectMany(endpoint => endpoint.Stopped.Exception?.InnerExceptions.AsEnumerable() ?? []).ToArray();
      if(failures.Length > 0) _stopped.TrySetException(failures);
      else _stopped.TrySetResult();
   }

   bool _disposed;
   Task? _releaseAfterTimeout;
#pragma warning disable CA2213 // No OS wait handle is requested. Repeated disposal can still enter the gate.
   readonly SemaphoreSlim _disposalGate = new(1, 1);
#pragma warning restore CA2213

   protected virtual ValueTask DisposeAsync(bool disposing) => new(DisposeEndpointsAndHostAsync());

   internal async Task DisposeEndpointsAndHostAsync(Func<Task>? beforeStopping = null)
   {
      await _disposalGate.WaitAsync().caf();
      try
      {
         if(_releaseAfterTimeout != null)
         {
            await _releaseAfterTimeout.caf();
            return;
         }
         if(_disposed) return;
         this.Log().Info("Disposing");
         _isStarted = false;

         var failures = new FailureGatherer();
         if(beforeStopping != null) await failures.RunAsync(beforeStopping).caf();
         var deferred = new Task?[_endpoints.Count];
         var attempts = Task.WhenAll(_endpoints.Select((endpoint, index) => endpoint.DisposeWithinStopTimeoutAsync(release => deferred[index] = release)));
         await failures.RunAsync(attempts.WithAggregateExceptionsAsync).caf();

         //A disposal rejected in a unit of work leaves that endpoint running. Its owner must retry outside the unit of work.
         if(_endpoints.Where((_, index) => deferred[index] == null).All(it => it.Disposal is { IsCompleted: true }))
         {
            _disposed = true;
            if(deferred.Any(it => it != null))
            {
               _releaseAfterTimeout = ReleaseAfterTimeoutAsync(deferred.OfType<Task>());
               _ = ReportFailureAsync(_releaseAfterTimeout);
            }
            else await failures.RunAsync(FinishDisposalAsync).caf();
         }
         failures.ThrowIfAny("Several failures disposing the endpoint host.");
      }
      finally { _disposalGate.Release(); }
   }

   Task ReleaseAfterTimeoutAsync(IEnumerable<Task> releases) =>
      Task.Run(() => TransactionScopeBX.SuppressAmbientAsync(() =>
         FailureGatherer.RunEachAsync("Several failures releasing the endpoint host after a stop timed out.",
                                      () => Task.WhenAll(releases).WithAggregateExceptionsAsync(),
                                      FinishDisposalAsync)));

   async Task ReportFailureAsync(Task release)
   {
      await release.caf(ConfigureAwaitOptions.SuppressThrowing);
      if(release.Exception is {} failure) this.Log().Error(failure, "Failed to release the endpoint host after a stop timed out.");
      if(release.IsCanceled) this.Log().Error(new TaskCanceledException(release), "Release of the endpoint host was cancelled.");
   }

   async Task FinishDisposalAsync()
   {
      if(_fatalStopMonitor == null) _stopped.TrySetResult();
      else await _fatalStopMonitor.caf();
      await ReleaseHostResourcesAsync().caf();
   }

   ///<summary>Releases what the host owns once every endpoint's disposal has ended, including those that timed out.</summary>
   internal virtual Task ReleaseHostResourcesAsync() => Task.CompletedTask;

   public async ValueTask DisposeAsync() => await DisposeAsync(true).WithAggregateExceptionsAsync().caf();
}
