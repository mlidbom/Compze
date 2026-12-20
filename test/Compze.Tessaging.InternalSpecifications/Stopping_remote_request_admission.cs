using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.InternalSpecifications;

public class Stopping_remote_request_admission
{
   sealed class Receiver : BestEffortEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => nameof(Receiver);
      public static EndpointId Id { get; } = new(Guid.Parse("53de091a-0b2a-4518-95b3-d7dac01af633"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }

   [PCT] public Task stop_waits_for_execution_but_a_pending_reply_does_not_hold_it() => StopWithPendingReplyAsync(CancellationToken.None);
   [PCT] public Task a_forced_stop_finishes_while_the_transport_reply_delegate_is_still_pending() => StopWithPendingReplyAsync(new CancellationToken(canceled: true));

   static async Task StopWithPendingReplyAsync(CancellationToken stop)
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var receiver = host.RegisterEndpoint(new Receiver());
      await host.StartAsync(CancellationToken.None);
      var handlers = receiver.ServiceLocator.Resolve<TransportRequestHandlerMap>();
      var query = new EndpointInformationQuery();
      var request = new TransportRequest(TransportRequestKind.EndpointDiscoveryQuery, TessageId.New(),
         receiver.ServiceLocator.Resolve<ITypeMap>().GetId(query.GetType()), EndpointInformationQuerySerializer.SerializeQuery(query));
      var startedWriting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var finishWriting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var exchange = handlers.DispatchRemoteAsync(request, response =>
      {
         response.Outcome.Must().Be(TransportOutcome.Success);
         startedWriting.SetResult();
         return finishWriting.Task;
      }, CancellationToken.None);
      try
      {
         await startedWriting.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
         await receiver.StopAsync(stop).WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
         exchange.IsCompleted.Must().BeFalse();
      }
      finally { finishWriting.TrySetResult(); }
      await exchange;
   }

   [PCT] public async Task a_mapped_tuery_with_no_registered_handler_is_rejected_before_execution()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var receiver = host.RegisterEndpoint(new Receiver());
      await host.StartAsync();
      var request = new TransportRequest(TransportRequestKind.TypermediaTuery, TessageId.New(),
         receiver.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(DisconnectedPeerTuery)), "{}", budget: new RemoteCallBudget(Typermedia.RemoteCallDeadline.Minutes(1), TimeProvider.System));
      var response = await DispatchAsync(receiver, request);
      response.Outcome.Must().Be(TransportOutcome.RejectedBeforeExecution);
      response.FailureType.Must().Be(typeof(Engine.Exceptions.NoHandlerException).FullName!);
   }

   [PCT] public async Task an_unknown_payload_type_or_an_unreadable_body_is_rejected_before_handler_lookup()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var receiver = host.RegisterEndpoint(new Receiver());
      await host.StartAsync();
      var mappedType = receiver.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(DisconnectedPeerTuery)).CanonicalString;
      foreach(var (typeId, body) in new[] { (Guid.NewGuid().ToString(), "{}"), (mappedType, "incomplete JSON") })
      {
         var request = new TransportRequest(TransportRequestKind.TypermediaTuery, TessageId.New(), typeId, nameof(DisconnectedPeerTuery),
                                            body, budget: new RemoteCallBudget(Typermedia.RemoteCallDeadline.Minutes(1), TimeProvider.System));
         var response = await DispatchAsync(receiver, request);
         response.Outcome.Must().Be(TransportOutcome.RejectedBeforeExecution);
         response.FailureType.Must().NotBe(typeof(Engine.Exceptions.NoHandlerException).FullName!);
      }
   }

   static async Task<TransportResponse> DispatchAsync(BestEffortEndpoint receiver, TransportRequest request)
   {
      TransportResponse? response = null;
      await receiver.ServiceLocator.Resolve<TransportRequestHandlerMap>().DispatchRemoteAsync(request, reply =>
      {
         response = reply;
         return Task.CompletedTask;
      }, CancellationToken.None);
      return response!;
   }
}
