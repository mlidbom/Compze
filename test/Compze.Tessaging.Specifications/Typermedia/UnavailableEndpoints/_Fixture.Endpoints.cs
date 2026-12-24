using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The endpoint that the Caller calls. Each <see cref="ServerInstance"/> is one process's instance of it.</summary>
sealed class ServerDeclaration : BestEffortEndpointDeclaration<ServerDeclaration>, IEndpointIdentity
{
   public static string Name => "Server";
   public static EndpointId Id { get; } = new(Guid.Parse("2f1c7b0e-6d94-4a3b-8e57-c0a9d1f4e628"));

   readonly ConcurrentQueue<string> _executed = new();

   ///<summary>The types of the tueries and tommands that this instance has executed, in order.</summary>
   internal IReadOnlyList<string> Executed => [.._executed];

   ///<summary>Completes when the handler of <see cref="GreetingTuery"/>, which runs until <see cref="GreetingRelease"/>, has begun.</summary>
   internal TaskCompletionSource GreetingBegun { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
   internal TaskCompletionSource GreetingRelease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
      .ForTuery((NumberTuery _) => Record(nameof(NumberTuery), new NumberResource { Value = 1 }))
      .ForTuery((GetDocumentTuery tuery) => Record(nameof(GetDocumentTuery), new DocumentResource(Id, Name, tuery.Path)))
      .ForTuery(async (GreetingTuery tuery) =>
       {
          GreetingBegun.TrySetResult();
          await GreetingRelease.Task;
          return new Greeting { Message = tuery.Name };
       });

   protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((RecordNumberTommand tommand) => Record(nameof(RecordNumberTommand), new NumberResource { Value = tommand.Number }))
      .ForTommand((RecordNumberVoidTommand _) => { Record(nameof(RecordNumberVoidTommand), new NumberResource()); });

   TResult Record<TResult>(string tessageType, TResult result)
   {
      _executed.Enqueue(tessageType);
      return result;
   }
}

///<summary>Another endpoint that handles some of the types that the Server does, and one that the Server doesn't.</summary>
sealed class OtherServerDeclaration : BestEffortEndpointDeclaration<OtherServerDeclaration>, IEndpointIdentity
{
   public static string Name => "OtherServer";
   public static EndpointId Id { get; } = new(Guid.Parse("b85e2d43-07fa-4c16-9b3d-51e6c7a08f92"));

   int _executed;
   internal int Executed => Volatile.Read(ref _executed);

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
      .ForTuery((SecondEndpointOnlyTuery _) => new TueryResult())
      .ForTuery((NumberTuery _) =>
       {
          Interlocked.Increment(ref _executed);
          return new NumberResource { Value = 2 };
       })
      .ForTuery((GetDocumentTuery tuery) =>
       {
          Interlocked.Increment(ref _executed);
          return new DocumentResource(Id, Name, tuery.Path);
       });
}

///<summary>The Server as one process runs it. A new process runs a new instance, at an address of its own.</summary>
sealed class ServerInstance : IAsyncDisposable
{
   static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

   readonly ServerDeclaration _declaration = new();
   ExternalCall? _admittedCall;
   Task _stopping = Task.CompletedTask;

   ServerInstance() => Endpoint = _declaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment());

   internal BestEffortEndpoint Endpoint { get; }
   internal IReadOnlyList<string> Executed => _declaration.Executed;

   internal static async Task<ServerInstance> StartAsync()
   {
      var instance = new ServerInstance();
      await instance.Endpoint.StartAsync();
      return instance;
   }

   ///<summary>Begins the instance's stop, which goes on until <see cref="CompleteStopAsync"/>, since it waits for a call that the instance has<br/>
   /// already admitted. The instance rejects every other call from when this returns.</summary>
   internal async Task BeginStopAsync()
   {
      _admittedCall = await ExternalCall.StartAsync(Endpoint, navigator => navigator.GetAsync(new GreetingTuery { Name = "admitted before the stop" }));
      await _declaration.GreetingBegun.Task.WaitAsync(WaitTimeout);
      _stopping = Endpoint.StopAsync();
   }

   internal async Task CompleteStopAsync()
   {
      _declaration.GreetingRelease.TrySetResult();
      if(_admittedCall != null) await _admittedCall.Outcome.WaitAsync(WaitTimeout);
      await _stopping.WaitAsync(WaitTimeout);
   }

   public async ValueTask DisposeAsync()
   {
      _declaration.GreetingRelease.TrySetResult();
      if(_admittedCall != null) await _admittedCall.DisposeAsync();
      await Endpoint.DisposeAsync();
   }
}

///<summary>The endpoint that calls the Server, from outside its handlers or from its handler of <see cref="AddTuery"/>.</summary>
sealed class CallerDeclaration(TimeProvider clock) : BestEffortEndpointDeclaration<CallerDeclaration>, IEndpointIdentity
{
   internal static readonly TimeSpan HandlerTimeout = TimeSpan.FromMinutes(1);

   public static string Name => "Caller";
   public static EndpointId Id { get; } = new(Guid.Parse("9e40d7a5-13cb-4f68-b2e1-7a5c08d6f3b4"));

   readonly TimeProvider _clock = clock;

   ///<summary>Completes when the handler of <see cref="AddTuery"/>, which calls the Server once <see cref="ServerCallAllowed"/> has completed, has begun.</summary>
   internal TaskCompletionSource HandlerBegun { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
   internal TaskCompletionSource ServerCallAllowed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

   ///<summary>Completes when the handler's call to the Server has been sent, or waits.</summary>
   internal TaskCompletionSource ServerCallStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

   protected override TimeSpan? HandlerAvailabilityTimeout => HandlerTimeout;

   protected override void RegisterComponents(IComponentRegistrar registrar)
   {
      registrar.RequireTessagingSpecificationTypeMappings();
      registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
   }

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
      handle.ForTuery(async (AddTuery _, IScopeResolver scope) =>
      {
         HandlerBegun.TrySetResult();
         await ServerCallAllowed.Task;
         var serverCall = scope.Resolve<IRemotableTypermediaNavigator>().GetAsync(new NumberTuery());
         ServerCallStarted.TrySetResult();
         return await serverCall;
      });
}
