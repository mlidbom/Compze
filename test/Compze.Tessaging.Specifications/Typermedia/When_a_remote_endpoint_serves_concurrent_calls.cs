using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection;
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
using Compze.Tests.Infrastructure.Hosting;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls : UniversalTestBase
{
   static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(15);
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly EndpointRegistryInATemporaryDirectory _announcements = new();
   Server _server = null!;
   BestEffortEndpoint _endpoint = null!;
   TypermediaClient _client = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _server = new Server(_announcements.Registry);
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

   [PCT] public async Task twelve_handlers_can_run_at_once_and_each_caller_receives_its_own_result_in_reverse_completion_order()
   {
      var names = Enumerable.Range(1, 12).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToArray();
      var calls = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
      try
      {
         await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(CallTimeout);
         for(var index = names.Length - 1; index >= 0; index--)
         {
            _server.Call(names[index]).Release.TrySetResult();
            (await calls[index].WaitAsync(CallTimeout)).Message.Must().Be(names[index]);
         }
      }
      finally { _server.ReleaseAll(); }
   }

   [PCT] public async Task a_graceful_stop_returns_each_admitted_calls_final_result()
   {
      var names = Enumerable.Range(1, 12).Select(index => $"admitted-{index}").ToArray();
      var calls = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
      try
      {
         await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(CallTimeout);
         var address = _endpoint.Address!;
         var stopping = _endpoint.StopAsync();
         using var timeout = new CancellationTokenSource(CallTimeout);
         while(_announcements.Registry.ServerEndpointAddresses.Contains(address))
            await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
         _server.ReleaseAll();
         var results = await Task.WhenAll(calls).WaitAsync(timeout.Token);
         results.Select(result => result.Message).Must().SequenceEqual(names);
         await stopping.WaitAsync(timeout.Token);
      }
      finally { _server.ReleaseAll(); }
   }

   [PCT] public async Task a_post_rejected_by_the_stopping_endpoint_can_execute_once_on_its_successor()
   {
      var running = _client.Navigator.GetAsync(new GreetingTuery { Name = "admitted" });
      await _server.Call("admitted").Entered.Task.WaitAsync(CallTimeout);
      var address = _endpoint.Address!;
      _announcements.Registry.ServerEndpointAddresses.Contains(address).Must().BeTrue();
      var stopping = _endpoint.StopAsync();
      try
      {
         using var timeout = new CancellationTokenSource(CallTimeout);
         while(_announcements.Registry.ServerEndpointAddresses.Contains(address))
         {
            timeout.Token.ThrowIfCancellationRequested();
            _announcements.Registry.AwaitPossibleMembershipChange(TimeSpan.FromMilliseconds(100), timeout.Token);
         }
         var post = RegisterGreeterTommand.Create("Greta");
         await InvokingAsync(() => _client.Navigator.PostAsync(post)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
         _server.Posts.Must().Be(0);
         _server.ReleaseAll();
         (await running.WaitAsync(CallTimeout)).Message.Must().Be("admitted");
         await stopping.WaitAsync(CallTimeout);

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

   [PCT] public async Task a_handler_that_itself_reports_a_missing_handler_ran_once_and_reports_a_handler_failure()
   {
      _server.PostFailure = new Compze.Tessaging.Engine.Exceptions.NoHandlerException(typeof(GreetingTuery));
      await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("nested lookup")))
           .Must().ThrowAsync<TessageHandlerFailedException>();
      _server.Posts.Must().Be(1);
   }

   static string IncompleteCharacter => char.ConvertFromUtf32(0x1F642)[..1];

   [PCT] public async Task a_shared_framed_connection_preserves_other_calls_and_reuses_all_slots_after_an_unencodable_reply()
   {
      var held = _client.Navigator.GetAsync(new GreetingTuery { Name = "held" });
      try
      {
         await _server.Call("held").Entered.Task.WaitAsync(CallTimeout);

         //The handler's failure detail, which no serializer writes, reaches the reply's frame encoder.
         _server.PostFailure = new InvalidOperationException(IncompleteCharacter);
         var failure = (await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("failure detail")).WaitAsync(CallTimeout))
                              .Must().ThrowAsync<TessageHandlerFailedException>()).Which;
         failure.Message.Must().Contain(nameof(EncoderFallbackException));

         //The held call owns one slot. Every other slot must still admit a healthy call at the same time.
         var names = Enumerable.Range(1, 63).Select(index => $"healthy-{index}").ToArray();
         var healthy = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
         try { await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(CallTimeout); }
         finally { _server.ReleaseAll(); }
         (await Task.WhenAll(healthy).WaitAsync(CallTimeout)).Select(reply => reply.Message).Must().SequenceEqual(names);
         (await held.WaitAsync(CallTimeout)).Message.Must().Be("held");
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

   sealed class Server(InterprocessEndpointRegistry? announcements = null, TimeProvider? clock = null) : BestEffortEndpointDeclaration<Server>, IEndpointIdentity
   {
      public static string Name => nameof(Server);
      public static EndpointId Id { get; } = new(Guid.Parse("16aebfec-be4a-4da9-add1-aaac62fd5031"));
      readonly ConcurrentDictionary<string, HeldCall> _calls = new();
      readonly InterprocessEndpointRegistry? _announcements = announcements;
      readonly TimeProvider? _clock = clock;
      internal int Posts;
      internal int CommittedPosts;
      internal Exception? PostFailure { get; set; }
      internal TaskCompletionSource<RemoteCallDeadline> ResultPostDeadline { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource<RemoteCallDeadline> VoidPostDeadline { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal HeldCall Call(string name) => _calls.GetOrAdd(name, _ => new HeldCall());
      internal void ReleaseAll() { foreach(var call in _calls.Values) call.Release.TrySetResult(); }
      protected override void Declare(BestEffortEndpointBuilder endpoint)
      {
         if(_announcements != null) endpoint.AnnounceAddressTo(_announcements);
      }
      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireTessagingSpecificationTypeMappings();
         if(_clock != null) registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      }

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<GreetingTuery, Greeting>(async (tuery, scope, cancellationToken) =>
         {
            var call = Call(tuery.Name);
            using var observer = cancellationToken.Register(() => call.CancellationObserved.TrySetResult());
            call.Entered.TrySetResult(scope.Resolve<IRemoteTypermediaCall>().Deadline);
            //The specifications release each call themselves, after observing whether its token was cancelled.
            await call.Release.Task.WaitAsync(CallTimeout, CancellationToken.None);
            return new Greeting { Message = tuery.Name };
         });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) =>
         handle.ForTommand<RegisterGreeterTommand, GreeterRegistered>((tommand, unitOfWork) =>
         {
            ResultPostDeadline.TrySetResult(unitOfWork.Resolve<IRemoteTypermediaCall>().Deadline);
            Interlocked.Increment(ref Posts);
            if(PostFailure != null) throw PostFailure;
            unitOfWork.OnCommittedSuccessfully(() => Interlocked.Increment(ref CommittedPosts));
            return Task.FromResult(new GreeterRegistered { Name = tommand.Name });
         }).ForTommand<RecordCallDeadlineTommand>((_, unitOfWork) =>
         {
            VoidPostDeadline.TrySetResult(unitOfWork.Resolve<IRemoteTypermediaCall>().Deadline);
            return Task.CompletedTask;
         });
   }

   sealed class HeldCall
   {
      internal TaskCompletionSource<RemoteCallDeadline> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource CancellationObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
   }
}
