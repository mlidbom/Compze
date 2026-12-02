using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;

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
   readonly List<IEndpoint> _endpoints = [];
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

   TEndpoint RegisterEndpoint<TEndpoint>(Func<IContainerBuilder, TEndpoint> composeEndpoint) where TEndpoint : IEndpoint
   {
      var endpoint = composeEndpoint(_containerFactory());
      _endpoints.Add(endpoint);
      return endpoint;
   }

   public ExactlyOnceEndpoint RegisterEndpoint(IExactlyOnceEndpointDeclaration declaration) => RegisterEndpoint(declaration, Environment);

   public BestEffortEndpoint RegisterEndpoint(IBestEffortEndpointDeclaration declaration) => RegisterEndpoint(declaration, Environment);

   public ExactlyOnceEndpoint RegisterEndpoint(IExactlyOnceEndpointDeclaration declaration, IEndpointEnvironment environment) =>
      RegisterEndpoint(containerBuilder => declaration.Build(containerBuilder, environment));

   public BestEffortEndpoint RegisterEndpoint(IBestEffortEndpointDeclaration declaration, IEndpointEnvironment environment) =>
      RegisterEndpoint(containerBuilder => declaration.Build(containerBuilder, environment));

   bool _isStarted;
   readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Task? _stoppingTheOtherEndpointsOnAFatalFailure;

   public Task Stopped
   {
      get
      {
         //review-naming: IEndpointHost.Stopped, named as IEndpoint.Stopped is. (unmappable-advertised-types, 2026-11-28)
         return _stopped.Task;
      }
   }

   public async Task StartAsync()
   {
      State.Assert(!_isStarted, Endpoints.None(endpoint => endpoint.IsRunning));
      this.Log().Info($"Starting with {Endpoints.Count} endpoint(s)");

      await Task.WhenAll(Endpoints.Select(endpointToStart => endpointToStart.StartAsync())).WithAggregateExceptionsAsync().caf();
      _isStarted = true;
      _stoppingTheOtherEndpointsOnAFatalFailure = StopTheOtherEndpointsWhenOneFailsAsync([..Endpoints]);
   }

   ///<summary>When one of <paramref name="endpoints"/> stops on a failure, its <see cref="IEndpoint.Stopped"/> faulting, stops<br/>
   /// the others; once all have stopped, completes <see cref="Stopped"/>, faulted with what each endpoint that failed failed<br/>
   /// with.</summary>
   async Task StopTheOtherEndpointsWhenOneFailsAsync(IReadOnlyList<IEndpoint> endpoints)
   {
      var stillRunning = endpoints.Select(endpoint => endpoint.Stopped).ToList();
      while(stillRunning.Count > 0)
      {
         var stopped = await Task.WhenAny(stillRunning).caf();
         stillRunning.Remove(stopped);
         if(!stopped.IsFaulted) continue;

         //todo:review: whether a host should stop its other endpoints when one stops on a failure is to be considered. They may
         //   well go on alone, as endpoints in processes of their own would. Accepted for now (Magnus, 2026-11-29).
         this.Log().Critical("An endpoint stopped on a failure: stopping the host's other endpoints.");
         //What a stop throws is what the endpoint's Stopped faults with, which Stopped below surfaces.
         await Task.WhenAll(endpoints.Select(endpoint => endpoint.Stopped.IsCompleted ? Task.CompletedTask : endpoint.StopAsync()))
                   .ContinueWith(static _ => {}, TaskScheduler.Default).caf();
         break;
      }

      var allStopped = Task.WhenAll(endpoints.Select(endpoint => endpoint.Stopped));
      await allStopped.ContinueWith(static _ => {}, TaskScheduler.Default).caf();
      if(allStopped.Exception is { } failures) _stopped.SetException(failures.InnerExceptions);
      else _stopped.SetResult();
   }

   public void Start()
   {
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      StartAsync().WaitUnwrappingException();
   }

   bool _disposed;
   internal bool DisposalDeferred { get; private set; }
#pragma warning disable CA2213 // No OS wait handle is requested. Repeated disposal can still enter the gate.
   readonly SemaphoreSlim _disposalGate = new(1, 1);
#pragma warning restore CA2213

   protected virtual async ValueTask DisposeAsync(bool disposing)
   {
      await _disposalGate.WaitAsync().caf();
      try
      {
         if(_disposed) return;
         this.Log().Info("Disposing");
         _isStarted = false;
         var deferred = 0;
         try { await Task.WhenAll(Endpoints.Select(DisposeEndpointAsync)).WithAggregateExceptionsAsync().caf(); }
         finally
         {
            DisposalDeferred = deferred != 0;
            if(!DisposalDeferred)
            {
               _disposed = true;
               if(_stoppingTheOtherEndpointsOnAFatalFailure == null) _stopped.TrySetResult();
               else await _stoppingTheOtherEndpointsOnAFatalFailure.caf();
            }
         }

         async Task DisposeEndpointAsync(IEndpoint endpoint)
         {
            var stop = endpoint.StopAsync();
            await stop.caf(ConfigureAwaitOptions.SuppressThrowing);
            if(!endpoint.Stopped.IsCompleted)
            {
               //This endpoint still owns its resources. Dispose the other endpoints and let the caller retry.
               Interlocked.Exchange(ref deferred, 1);
               await stop.caf();
            }
            await endpoint.DisposeAsync().caf();
         }
      }
      finally { _disposalGate.Release(); }
   }

   public async ValueTask DisposeAsync() => await DisposeAsync(true).WithAggregateExceptionsAsync().caf();
}
