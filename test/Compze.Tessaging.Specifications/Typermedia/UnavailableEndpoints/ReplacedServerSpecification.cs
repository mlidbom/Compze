using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Caller has discovered the Server, through a registry that lists only what the specification announces there, so the Caller learns<br/>
/// nothing of the Server from the registry when the Server's process goes. The Caller's clock stands still unless a fact advances it, so no<br/>
/// wait of the Caller's ends by itself.</summary>
public abstract class ReplacedServerSpecification : UniversalTestBase
{
   private protected static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

   ///<summary>The Caller's handler-availability timeout.</summary>
   private protected static TimeSpan HandlerTimeout => CallerDeclaration.HandlerTimeout;

   readonly FakeTimeProvider _registryClock = new();
   readonly CallerDeclaration _callerDeclaration;

   private protected ReplacedServerSpecification()
   {
      Discovery = new ControlledEndpointDiscovery(_registryClock);
      _callerDeclaration = new CallerDeclaration(Clock);
      Caller = _callerDeclaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment(Discovery));
   }

   ///<summary>What the specification disposes, in order, once it has disposed the Caller.</summary>
   private protected List<IAsyncDisposable> Disposables { get; } = [];
   private protected FakeTimeProvider Clock { get; } = new();
   private protected ControlledEndpointDiscovery Discovery { get; }
   private protected BestEffortEndpoint Caller { get; }
   private protected IRemotableTypermediaNavigator Navigator => Caller.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();

   ///<summary>The process of the Server that the Caller has discovered.</summary>
   private protected ServerInstance Server { get; private set; } = null!;

   ///<summary>Where the Caller discovers <paramref name="server"/>.</summary>
   protected virtual Task<EndpointAddress> GetDiscoveredAddressAsync(BestEffortEndpoint server) => Task.FromResult(server.Address!);

   protected override async Task InitializeAsyncInternal()
   {
      await Caller.StartAsync();
      Server = await StartServerInstanceAsync();
      await DiscoverAsync(new ControlledEndpointDiscovery.Peer(Server.Endpoint, typeof(NumberTuery), await GetDiscoveredAddressAsync(Server.Endpoint)));
   }

   protected override async Task DisposeAsyncInternal()
   {
      AllowCallersHandlerToCallTheServer();
      Clock.Advance(TimeSpan.FromDays(1)); //Disposing the Caller would wait for a call that a failed fact left waiting for the clock.
      await Caller.DisposeAsync();
      foreach(var disposable in Disposables) await disposable.DisposeAsync();
      Discovery.Dispose();
   }

   private protected async Task<ServerInstance> StartServerInstanceAsync(TimeProvider? clock = null)
   {
      var instance = await ServerInstance.StartAsync(clock);
      Disposables.Add(instance);
      return instance;
   }

   private protected Task DiscoverAsync(params ControlledEndpointDiscovery.Peer[] peers) => ReconcileUntilCompletedAsync(Discovery.DiscoverAsync(Caller, peers));

   ///<summary>Has the Caller discover <paramref name="next"/>, the Server's next process.</summary>
   private protected Task DiscoverNextProcessAsync(ServerInstance next) => DiscoverAsync(new ControlledEndpointDiscovery.Peer(next.Endpoint, typeof(NumberTuery)));

   ///<summary>Starts a process of the Server that measures time on <paramref name="clock"/>, and has the Caller discover it in place of the process<br/>
   /// it had discovered, to which no call goes any more once this has returned.</summary>
   private protected async Task<ServerInstance> ReplaceDiscoveredServerAsync(TimeProvider clock)
   {
      var replacement = await StartServerInstanceAsync(clock);
      await DiscoverAsync();
      await DiscoverNextProcessAsync(replacement);
      return replacement;
   }

   ///<summary>Has the Caller reconcile its connections with its registry, as it does every second, until <paramref name="task"/> has completed.</summary>
   private protected async Task ReconcileUntilCompletedAsync(Task task)
   {
      await ReconcileUntilAsync(() => task.IsCompleted);
      await task;
   }

   private protected async Task ReconcileUntilAsync(Func<bool> condition)
   {
      using var timeout = new CancellationTokenSource(WaitTimeout);
      while(!condition())
      {
         _registryClock.Advance(TimeSpan.FromSeconds(1));
         await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
      }
   }

   ///<summary>Starts a call to the Caller's own handler, which calls the Server once <see cref="AllowCallersHandlerToCallTheServer"/> lets it.</summary>
   private protected async Task<Task> StartCallToCallersHandlerAsync()
   {
      var call = await ExternalCall.StartAsync(Caller, navigator => navigator.GetAsync(new AddTuery()));
      Disposables.Add(call);
      await _callerDeclaration.HandlerBegun.Task.WaitAsync(WaitTimeout);
      return call.Outcome;
   }

   private protected void AllowCallersHandlerToCallTheServer() => _callerDeclaration.ServerCallAllowed.TrySetResult();

   ///<summary>Starts <paramref name="call"/>, waits until it has been sent to the Server in vain, and asserts that it goes on. No route leads to the<br/>
   /// Server any more then.</summary>
   private protected virtual async Task<Task<TResult>> StartWaitingCallAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var outcome = call(Navigator);
      await AwaitRouteClosedAsync(outcome);
      AssertStillWaiting(outcome);
      return outcome;
   }

   ///<summary>Waits until no route leads to the Server any more, or <paramref name="call"/> has ended.</summary>
   private protected async Task AwaitRouteClosedAsync(Task call)
   {
      using var timeout = new CancellationTokenSource(WaitTimeout);
      while(!call.IsCompleted && await ControlledEndpointDiscovery.HasRouteAsync(Caller, typeof(RecordNumberTommand), timeout.Token)) await Task.Yield();
   }

   private protected static void AssertStillWaiting(Task call) => (call.IsCompleted ? $"The call ended: {call.Exception?.InnerException}" : "waiting").Must().Be("waiting");

   private protected static Task<TResult> CallSynchronously<TResult>(Func<TResult> call) => Task.Run(call);

   private protected static async Task<TException> GetFailureAsync<TException>(Task call) where TException : Exception =>
      (await InvokingAsync(() => call.WaitAsync(WaitTimeout)).Must().ThrowAsync<TException>()).Which;
}
