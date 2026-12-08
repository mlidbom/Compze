using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>Many exactly-once endpoints in one process, each with its own database, each taking chains of nontransactional steps that each send<br/>
/// it the next, while code outside its handlers sends it tommands, are all stopped at once with a cancelled token, as a host of many<br/>
/// endpoints, such as a run of many specifications, stops them.</summary>
public class When_many_busy_exactly_once_endpoints_are_stopped_at_once : UniversalTestBase
{
   const int ManyEndpoints = 24;
   const int ChainsOfEachEndpoint = 4;
   const int Rounds = 10;
   static readonly TimeSpan BusyFor = TimeSpan.FromSeconds(1);
   readonly ConcurrentBag<TestingEndpointHost> _hosts = [];

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var host in _hosts) await host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
   }

   [PCT] public async Task each_stop_ends_well_within_the_time_a_forced_stop_allows()
   {
      var stops = new List<StopOfAnEndpoint>();
      foreach(var _ in 1.Through(Rounds)) stops.AddRange(await StartThemKeepThemBusyAndStopThemAllAtOnceAsync());
      stops.Must().Satisfy(it => it.All(stop => stop.Failure == null && stop.Took < TimeSpan.FromSeconds(1)));
   }

   async Task<StopOfAnEndpoint[]> StartThemKeepThemBusyAndStopThemAllAtOnceAsync()
   {
      var endpoints = await Task.WhenAll(1.Through(ManyEndpoints).Select(_ => StartABusyWorkerAsync()));
      using var stopsBegan = new CancellationTokenSource();
      var sendingFromOutsideTheHandlers = endpoints.Select(it => KeepSendingItTommandsAsync(it, stopsBegan.Token)).ToArray();
      foreach(var endpoint in endpoints)
         foreach(var chain in 1.Through(ChainsOfEachEndpoint))
            await endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new StepOfAChain(chain, 1));
      await Task.Delay(BusyFor);
      await stopsBegan.CancelAsync();
      var stops = await Task.WhenAll(endpoints.Select(StopAtOnceAsync));
      await Task.WhenAll(sendingFromOutsideTheHandlers);
      return stops;
   }

   async Task<ExactlyOnceEndpoint> StartABusyWorkerAsync()
   {
      var host = CurrentTestsEndpointHost.Create();
      _hosts.Add(host);
      var endpoint = host.RegisterEndpoint(new BusyWorker());
      await host.StartAsync();
      return endpoint;
   }

   ///<summary>Sends <paramref name="endpoint"/> tommands, from outside its handlers, until it refuses one once <paramref name="stopsBegan"/><br/>
   /// is cancelled: through its stop, as code outside its handlers that doesn't know of the stop does.</summary>
   static async Task KeepSendingItTommandsAsync(ExactlyOnceEndpoint endpoint, CancellationToken stopsBegan)
   {
      var sender = endpoint.ServiceLocator.Resolve<IIndependentTommandSender>();
      while(!endpoint.Stopped.IsCompleted)
      {
         try { await sender.SendAsync(new Ping(), CancellationToken.None); }
#pragma warning disable CA1031 // Whatever the stopping endpoint refuses a send with ends the sending: what the stop does is what is specified.
         catch(Exception) when(stopsBegan.IsCancellationRequested) { return; }
#pragma warning restore CA1031
      }
   }

   static async Task<StopOfAnEndpoint> StopAtOnceAsync(ExactlyOnceEndpoint endpoint)
   {
      var stopwatch = Stopwatch.StartNew();
      try
      {
         await endpoint.StopAsync(new CancellationToken(canceled: true));
         return new StopOfAnEndpoint(stopwatch.Elapsed, null);
      }
#pragma warning disable CA1031 // Each stop's failure is collected, so that the assertion shows every one.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         return new StopOfAnEndpoint(stopwatch.Elapsed, failure.ToString());
      }
   }

   public sealed class StopOfAnEndpoint(TimeSpan took, string? failure)
   {
      public TimeSpan Took { get; } = took;
      public string? Failure { get; } = failure;
   }

   public sealed class StepOfAChain(int chain, int number) : IAtLeastOnceTommand
   {
      public int Chain { get; } = chain;
      public int Number { get; } = number;
      public TessageId Id { get; } = TessageId.New();
   }

   public sealed class Ping : IAtLeastOnceTommand
   {
      public TessageId Id { get; } = TessageId.New();
   }

   sealed class BusyWorker : ExactlyOnceEndpointDeclaration<BusyWorker>, IEndpointIdentity
   {
      public static string Name => "BusyWorker";

      ///<summary>New in each test process, so that what a run of this specification in another process leaves is never this one's.</summary>
      public static EndpointId Id { get; } = new(Guid.NewGuid());

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<StepOfAChain, ITommandAttempt>(TakeTheStepAsync, new TommandExecutionPolicy<StepOfAChain>
                  {
                     CancelTryAfter = TimeSpan.FromMinutes(1), MaximumConcurrentTries = ChainsOfEachEndpoint, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
                  })
                  .ForTommand<Ping, ITommandAttempt>((_, _) => Task.FromResult(new TommandHandlerResult()), new TommandExecutionPolicy<Ping>
                  {
                     CancelTryAfter = TimeSpan.FromMinutes(1), MaximumConcurrentTries = 2, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
                  });

      static async Task<TommandHandlerResult> TakeTheStepAsync(StepOfAChain step, ITommandAttempt attempt)
      {
         await Task.Delay(TimeSpan.FromMilliseconds(step.Number * 7 % 20), attempt.CancellationToken);
         return new TommandHandlerResult(new StepOfAChain(step.Chain, step.Number + 1));
      }
   }
}
