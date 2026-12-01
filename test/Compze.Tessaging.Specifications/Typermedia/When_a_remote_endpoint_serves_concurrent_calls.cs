using System.Collections.Concurrent;
using System.Globalization;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly InterprocessEndpointRegistry _announcements = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Guid.NewGuid().ToString(),
      Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry")));
   Server _server = null!;
   BestEffortEndpoint _endpoint = null!;
   TypermediaClient _client = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _server = new Server(_announcements);
      _endpoint = _host.RegisterEndpoint(_server);
      await _host.StartAsync();
      _client = await CurrentTestsTypermediaClient.ConnectToAsync(_endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings());
   }

   protected override async Task DisposeAsyncInternal()
   {
      _server.ReleaseAll();
      await _client.DisposeAsync();
      await _host.DisposeAsync();
      _announcements.Dispose();
   }

   [PCT] public async Task twelve_handlers_can_run_at_once_and_each_caller_receives_its_own_answer_in_reverse_completion_order()
   {
      var names = Enumerable.Range(1, 12).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToArray();
      var calls = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
      try
      {
         await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(Patience);
         for(var index = names.Length - 1; index >= 0; index--)
         {
            _server.Call(names[index]).Release.TrySetResult();
            (await calls[index].WaitAsync(Patience)).Message.Must().Be(names[index]);
         }
      }
      finally { _server.ReleaseAll(); }
   }

   [PCT] public async Task a_post_refused_by_the_stopping_endpoint_can_execute_once_on_its_successor()
   {
      var running = _client.Navigator.GetAsync(new GreetingTuery { Name = "admitted" });
      await _server.Call("admitted").Entered.Task.WaitAsync(Patience);
      var address = _endpoint.Address!;
      _announcements.ServerEndpointAddresses.Contains(address).Must().BeTrue();
      var stopping = _endpoint.StopAsync();
      try
      {
         using var patience = new CancellationTokenSource(Patience);
         while(_announcements.ServerEndpointAddresses.Contains(address))
         {
            patience.Token.ThrowIfCancellationRequested();
            _announcements.AwaitPossibleMembershipChange(TimeSpan.FromMilliseconds(100), patience.Token);
         }
         var post = RegisterGreeterTommand.Create("Greta");
         await InvokingAsync(() => _client.Navigator.PostAsync(post)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
         _server.Posts.Must().Be(0);
         _server.ReleaseAll();
         (await running.WaitAsync(Patience)).Message.Must().Be("admitted");
         await stopping.WaitAsync(Patience);

         await using var successorHost = CurrentTestsEndpointHost.Create();
         var successor = new Server();
         var serving = successorHost.RegisterEndpoint(successor);
         await successorHost.StartAsync();
         await _client.ConnectAsync(serving.Address!);
         (await _client.Navigator.PostAsync(post)).Name.Must().Be("Greta");
         successor.Posts.Must().Be(1);
      }
      finally { _server.ReleaseAll(); }
   }

   [PCT] public async Task connecting_to_the_retired_instance_fails_before_sending_without_waiting_out_the_connect_timeout()
   {
      var address = _endpoint.Address!;
      await _endpoint.StopAsync();
      await InvokingAsync(ConnectToRetiredEndpointAsync).Must().ThrowAsync<TessageNotExecutedException>();

      async Task ConnectToRetiredEndpointAsync()
      {
         await using var fresh = await CurrentTestsTypermediaClient.ConnectToAsync(address, registrar => registrar.RequireTessagingSpecificationTypeMappings()).WaitAsync(TimeSpan.FromSeconds(5));
      }
   }

   sealed class Server(InterprocessEndpointRegistry? announcements = null) : BestEffortEndpointDeclaration<Server>, IEndpointIdentity
   {
      public static string Name => nameof(Server);
      public static EndpointId Id { get; } = new(Guid.Parse("16aebfec-be4a-4da9-add1-aaac62fd5031"));
      readonly ConcurrentDictionary<string, HeldCall> _calls = new();
      readonly InterprocessEndpointRegistry? _announcements = announcements;
      internal int Posts;
      internal HeldCall Call(string name) => _calls.GetOrAdd(name, _ => new HeldCall());
      internal void ReleaseAll() { foreach(var call in _calls.Values) call.Release.TrySetResult(); }
      protected override void Declare(BestEffortEndpointBuilder endpoint)
      {
         if(_announcements != null) endpoint.AnnounceAddressTo(_announcements);
      }
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<GreetingTuery, Greeting>(async (tuery, _) =>
         {
            var call = Call(tuery.Name);
            call.Entered.TrySetResult();
            await call.Release.Task.WaitAsync(Patience);
            return new Greeting { Message = tuery.Name };
         });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) =>
         handle.ForTommand((RegisterGreeterTommand tommand) =>
         {
            Interlocked.Increment(ref Posts);
            return new GreeterRegistered { Name = tommand.Name };
         });
   }

   sealed class HeldCall
   {
      internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
   }
}
