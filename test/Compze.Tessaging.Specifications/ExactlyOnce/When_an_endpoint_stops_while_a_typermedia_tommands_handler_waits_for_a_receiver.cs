using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The handler of a typermedia tommand that a client posts sends an <see cref="UnhandledTommand"/>, which no endpoint handles, so the send<br/>
/// waits for a receiver to be discovered, for an hour. The stop of the handler's endpoint waits for the handler.</summary>
public class When_an_endpoint_stops_while_a_typermedia_tommands_handler_waits_for_a_receiver : UniversalTestBase
{
   static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly WorkerDeclaration _workerDeclaration = new();
   readonly ExactlyOnceEndpoint _worker;

   public When_an_endpoint_stops_while_a_typermedia_tommands_handler_waits_for_a_receiver() => _worker = _host.RegisterEndpoint(_workerDeclaration);

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();
   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   async Task AssertSendFailsAtOnceAsync(IRemotableTypermediaTommand tommand)
   {
      await using var post = await ExternalCall.StartAsync(_worker, navigator => navigator.PostAsync(tommand));
      await _workerDeclaration.SendStarted.Task.WaitAsync(WaitTimeout);

      await _worker.StopAsync().WaitAsync(WaitTimeout);
      (await InvokingAsync(() => post.Outcome.WaitAsync(WaitTimeout)).Must().ThrowAsync<TessageHandlerFailedException>())
         .Which.Message.Must().Contain(typeof(NoHandlerForTessageTypeException).FullName!)
         .Contain("the endpoint was stopping");
   }

   [PCT] public Task an_asynchronous_send_fails_at_once_saying_that_the_endpoint_was_stopping() => AssertSendFailsAtOnceAsync(RecordNumberVoidTommand.Create(1));

   [PCT] public Task a_synchronous_send_fails_at_once_saying_that_the_endpoint_was_stopping() => AssertSendFailsAtOnceAsync(new RecordCallDeadlineTommand());

   sealed class WorkerDeclaration : ExactlyOnceEndpointDeclaration<WorkerDeclaration>, IEndpointIdentity
   {
      public static string Name => "WaitingWorker";
      public static EndpointId Id { get; } = new(Guid.Parse("6a83f0d2-59c7-4e1b-a4d6-3c70b9e8f215"));

      ///<summary>Completes when a handler sends its tommand.</summary>
      internal TaskCompletionSource SendStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

      protected override TimeSpan? HandlerAvailabilityTimeout => TimeSpan.FromHours(1);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand(async (RecordNumberVoidTommand _, IUnitOfWorkResolver unitOfWork) =>
          {
             var send = unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new UnhandledTommand());
             SendStarted.TrySetResult();
             await send;
          })
         .ForTommand((RecordCallDeadlineTommand _, IUnitOfWorkResolver unitOfWork) =>
          {
             SendStarted.TrySetResult();
             unitOfWork.Resolve<IUnitOfWorkTommandSender>().Send(new UnhandledTommand());
          });
   }
}
