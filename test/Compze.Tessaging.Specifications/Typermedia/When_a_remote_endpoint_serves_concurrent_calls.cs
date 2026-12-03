using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Compze.Internals.Testing;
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

   [PCT] public async Task a_graceful_stop_hands_each_admitted_call_its_own_final_answer()
   {
      var names = Enumerable.Range(1, 12).Select(index => $"admitted-{index}").ToArray();
      var calls = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
      try
      {
         await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(Patience);
         var address = _endpoint.Address!;
         var stopping = _endpoint.StopAsync();
         using var patience = new CancellationTokenSource(Patience);
         while(_announcements.ServerEndpointAddresses.Contains(address))
            await Task.Delay(TimeSpan.FromMilliseconds(10), patience.Token);
         _server.ReleaseAll();
         var results = await Task.WhenAll(calls).WaitAsync(patience.Token);
         results.Select(result => result.Message).Must().SequenceEqual(names);
         await stopping.WaitAsync(patience.Token);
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

   [PCT] public async Task a_handler_that_itself_reports_a_missing_handler_ran_once_and_reports_a_handler_failure()
   {
      _server.PostFailure = new Compze.Tessaging.Engine.Exceptions.NoHandlerException(typeof(GreetingTuery));
      await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("nested lookup")))
           .Must().ThrowAsync<TessageHandlerFailedException>();
      _server.Posts.Must().Be(1);
   }

   [PCT] public async Task a_result_that_cannot_be_encoded_rolls_back_the_tommand_without_running_it_again()
   {
      Xunit.Assert.SkipWhen(TestEnv.Serializer != Serializer.Newtonsoft, "Newtonsoft preserves the incomplete character in the serialized result.");
      _server.PostResultName = IncompleteCharacter;
      var failure = (await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("first post")))
                           .Must().ThrowAsync<TessageHandlerFailedException>()).Which;
      failure.Message.Must().Contain(nameof(EncoderFallbackException));
      _server.Posts.Must().Be(1);
      _server.CommittedPosts.Must().Be(0);

      _server.PostResultName = null;
      (await _client.Navigator.PostAsync(RegisterGreeterTommand.Create("second post"))).Name.Must().Be("second post");
      _server.CommittedPosts.Must().Be(1);
   }

   static string IncompleteCharacter => char.ConvertFromUtf32(0x1F642)[..1];

   [PCT] public async Task a_shared_framed_connection_preserves_other_calls_and_reuses_all_slots_after_an_unencodable_request_and_reply()
   {
      Xunit.Assert.SkipUnless(TheTransportIsAFramedConnectionTransport && TestEnv.Serializer == Serializer.Newtonsoft,
                             "Exercises the shared framed connection with a serializer that preserves an incomplete character.");

      var held = _client.Navigator.GetAsync(new GreetingTuery { Name = "held" });
      try
      {
         await _server.Call("held").Entered.Task.WaitAsync(Patience);
         var refused = (await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create(IncompleteCharacter)).WaitAsync(Patience))
                              .Must().ThrowAsync<TessageNotExecutedException>()).Which;
         (refused.InnerException is EncoderFallbackException).Must().BeTrue();
         _server.Posts.Must().Be(0);

         //The handler's failure detail reaches the reply's frame encoder even when result preparation already validated UTF-8.
         _server.PostFailure = new InvalidOperationException(IncompleteCharacter);
         var failure = (await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("failure detail")).WaitAsync(Patience))
                              .Must().ThrowAsync<TessageHandlerFailedException>()).Which;
         failure.Message.Must().Contain(nameof(EncoderFallbackException));

         //The held call owns one slot. Every other slot must still admit a healthy call at the same time.
         var names = Enumerable.Range(1, 63).Select(index => $"healthy-{index}").ToArray();
         var healthy = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
         try { await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(Patience); }
         finally { _server.ReleaseAll(); }
         (await Task.WhenAll(healthy).WaitAsync(Patience)).Select(reply => reply.Message).Must().SequenceEqual(names);
         (await held.WaitAsync(Patience)).Message.Must().Be("held");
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
      internal int CommittedPosts;
      internal string? PostResultName { get; set; }
      internal Exception? PostFailure { get; set; }
      internal TaskCompletionSource<RemoteCallDeadline> ResultPostDeadline { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource<RemoteCallDeadline> VoidPostDeadline { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal HeldCall Call(string name) => _calls.GetOrAdd(name, _ => new HeldCall());
      internal void ReleaseAll() { foreach(var call in _calls.Values) call.Release.TrySetResult(); }
      protected override void Declare(BestEffortEndpointBuilder endpoint)
      {
         if(_announcements != null) endpoint.AnnounceAddressTo(_announcements);
      }
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<GreetingTuery, Greeting>(async (tuery, scope, cancellationToken) =>
         {
            var call = Call(tuery.Name);
            using var observer = cancellationToken.Register(() => call.CancellationObserved.TrySetResult());
            call.Entered.TrySetResult(scope.Resolve<IRemoteTypermediaCall>().Deadline);
            //The specifications release each call themselves, after observing whether its token was cancelled.
            await call.Release.Task.WaitAsync(Patience, CancellationToken.None);
            return new Greeting { Message = tuery.Name };
         });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) =>
         handle.ForTommand<RegisterGreeterTommand, GreeterRegistered>((tommand, unitOfWork) =>
         {
            ResultPostDeadline.TrySetResult(unitOfWork.Resolve<IRemoteTypermediaCall>().Deadline);
            Interlocked.Increment(ref Posts);
            if(PostFailure != null) throw PostFailure;
            unitOfWork.OnCommittedSuccessfully(() => Interlocked.Increment(ref CommittedPosts));
            return Task.FromResult(new GreeterRegistered { Name = PostResultName ?? tommand.Name });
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
