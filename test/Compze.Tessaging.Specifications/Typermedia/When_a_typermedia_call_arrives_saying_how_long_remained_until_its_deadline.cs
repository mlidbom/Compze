using System.Text.Json;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>A typermedia call carries how many milliseconds remained until its deadline when its caller sent it, never<br/>
/// the instant of the deadline. The endpoint that receives it counts them from when the call arrives, by its own<br/>
/// clock, so the clocks of the two machines need not agree.</summary>
///<remarks>The caller is played by hand, on the wire of the current test's transport: what it says of the time<br/>
/// remaining is all the endpoint knows of the deadline.</remarks>
public abstract class When_a_typermedia_call_arrives_saying_how_long_remained_until_its_deadline : UniversalTestBase
{
   const byte Success = 1;
   const byte ExpiredBeforeExecution = 4;

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(15));
   readonly TaskCompletionSource<RemoteCallDeadline> _handlerDeadline = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly long _remainingMilliseconds;
   BestEffortEndpoint _endpoint = null!;
   long _sentAt;
   long _responseTime;
   byte _outcome;

   protected When_a_typermedia_call_arrives_saying_how_long_remained_until_its_deadline(long remainingMilliseconds) =>
      _remainingMilliseconds = remainingMilliseconds;

   protected override async Task InitializeAsyncInternal()
   {
      _endpoint = _host.RegisterEndpoint(new Receiver(_handlerDeadline));
      await _host.StartAsync();
      var typeId = _endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(GreetingTuery)).CanonicalString;
      var tuery = JsonSerializer.Serialize(new GreetingTuery { Name = "anyone" });

      _sentAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
      _outcome = await SendFramedTueryAndReadOutcomeAsync(typeId, tuery);
      _responseTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      _timeout.Dispose();
   }

   async Task<byte> SendFramedTueryAndReadOutcomeAsync(string typeId, string tuery)
   {
      await using var connection = await TestClientConnection.OpenAsync(_endpoint.Address!, _timeout.Token);
      await connection.IntroduceAndAwaitAcceptanceAsync(Guid.NewGuid(), connectionNumber: 1, _timeout.Token);
      await connection.Stream.WriteAsync(FramedConnectionWire.EncodeTueryFrame(exchangeId: 1, typeId, nameof(GreetingTuery), tuery, _remainingMilliseconds), _timeout.Token);
      return (await connection.ReadOutcomeAsync(_timeout.Token)).Outcome;
   }

   ///<summary>How long after the call was sent the deadline its handler saw is, and how long after the caller received the response:<br/>
   /// the call arrived between the two.</summary>
   async Task<(long MillisecondsAfterSend, long MillisecondsAfterResponse)> GetHandlerDeadlineOffsetsAsync()
   {
      var deadline = (await _handlerDeadline.Task).Instant.ToUnixTimeMilliseconds();
      return (deadline - _sentAt, deadline - _responseTime);
   }

   public class saying_that_two_minutes_remained() : When_a_typermedia_call_arrives_saying_how_long_remained_until_its_deadline(remainingMilliseconds: 120_000)
   {
      [PCT] public void the_endpoint_responds_to_it() => _outcome.Must().Be(Success);

      [PCT] public async Task its_handler_sees_a_deadline_two_minutes_after_the_call_arrived_by_the_endpoints_clock() =>
         (await GetHandlerDeadlineOffsetsAsync()).Must().Satisfy(it => it.MillisecondsAfterSend >= 120_000 && it.MillisecondsAfterResponse <= 120_000);
   }

   public class saying_that_no_time_remained() : When_a_typermedia_call_arrives_saying_how_long_remained_until_its_deadline(remainingMilliseconds: 0)
   {
      [PCT] public void the_endpoint_rejects_it_as_expired_before_execution() => _outcome.Must().Be(ExpiredBeforeExecution);
      [PCT] public void its_handler_does_not_run() => _handlerDeadline.Task.IsCompleted.Must().BeFalse();
   }

   sealed class Receiver(TaskCompletionSource<RemoteCallDeadline> handlerDeadline) : BestEffortEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => nameof(Receiver);
      public static EndpointId Id { get; } = new(Guid.Parse("c7a1e0d4-6b3f-4f0e-8d52-1a9b7c3e5f60"));

      readonly TaskCompletionSource<RemoteCallDeadline> _handlerDeadline = handlerDeadline;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<GreetingTuery, Greeting>((tuery, scope) =>
         {
            _handlerDeadline.TrySetResult(scope.Resolve<IRemoteTypermediaCall>().Deadline);
            return Task.FromResult(new Greeting { Message = tuery.Name });
         });
   }
}
