using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging._internal.Transport;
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

   [PCT] public async Task stop_waits_for_execution_but_a_pending_reply_does_not_hold_it()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var receiver = host.RegisterEndpoint(new Receiver());
      await host.StartAsync();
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
         await startedWriting.Task.WaitAsync(TimeSpan.FromSeconds(5));
         await receiver.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
         exchange.IsCompleted.Must().BeFalse();
      }
      finally { finishWriting.TrySetResult(); }
      await exchange;
   }

   [PCT] public async Task a_mapped_tuery_with_no_registered_handler_is_refused_before_execution()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var receiver = host.RegisterEndpoint(new Receiver());
      await host.StartAsync();
      var request = new TransportRequest(TransportRequestKind.TypermediaTuery, TessageId.New(),
         receiver.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(TueryOnlyADownPeerServes)), "{}", deadline: Typermedia.RemoteCallDeadline.Minutes(1));
      TransportResponse? answer = null;
      await receiver.ServiceLocator.Resolve<TransportRequestHandlerMap>().DispatchRemoteAsync(request, reply =>
      {
         answer = reply;
         return Task.CompletedTask;
      }, CancellationToken.None);
      answer!.Outcome.Must().Be(TransportOutcome.RefusedBeforeExecution);
      answer.FailureType.Must().Be(typeof(Engine.Exceptions.NoHandlerException).FullName!);
   }
}
