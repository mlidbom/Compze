using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.TypeIdentifiers;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>The Receiver's inbox acknowledges a tessage at its admission, and the Sender marks it as received once the<br/>
/// acknowledgment arrives. A Sender whose process ends between the two, as when it stops while the acknowledgment travels,<br/>
/// still owes the tessage in its outbox, though the Receiver admitted it and may have handled it: the Sender's next process<br/>
/// delivers it again, and the Receiver acknowledges that redelivery as a duplicate and handles nothing. The endpoints'<br/>
/// earlier processes are scripted through their sql layers: the Sender remembers the Receiver, and owes it the tommand,<br/>
/// first in their delivery stream; the Receiver admitted the tommand, and handled it.</summary>
public class Given_a_tommand_its_receiver_handled_that_its_sender_has_not_marked_as_received : UniversalTestBase
{
   static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(15);

   readonly IDependencyInjectionContainer _rootContainer;
   readonly IThreadGate _tommandHandlerThreadGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "TommandHandlerThreadGate");
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint _sender = null!;
   ExactlyOnceEndpoint _receiver = null!;

   //One root container for every host the specification builds, so that each endpoint keeps its pooled database across them.
   public Given_a_tommand_its_receiver_handled_that_its_sender_has_not_marked_as_received() =>
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                              .Build();

   protected override async Task InitializeAsyncInternal()
   {
      BuildTheHost();
      var tommand = new MyExactlyOnceTommandItsSenderHasNotMarkedAsReceived();
      var serializedTommand = _sender.ServiceLocator.Resolve<ITessagingSerializer>().SerializeTessage(tommand);
      var tommandTypeId = _sender.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType());

      var sendersPeerRegistry = _sender.ServiceLocator.Resolve<ITessagingSqlLayer.IPeerRegistrySqlLayer>();
      await sendersPeerRegistry.InitAsync();
      await TransactionScopeBX.ExecuteAsync(() => sendersPeerRegistry.SaveAdvertisementAsync(ReceiverDeclaration.Id, new HashSet<string> { tommandTypeId.CanonicalString }, CancellationToken.None));

      var sendersOutbox = _sender.ServiceLocator.Resolve<ITessagingSqlLayer.IOutboxSqlLayer>();
      await sendersOutbox.InitAsync();
      await TransactionScopeBX.ExecuteAsync(() => sendersOutbox.SaveTessageAsync(new ITessagingSqlLayer.OutboxTessageWithReceivers(serializedTommand, tommandTypeId, tommand.Id, [ReceiverDeclaration.Id]), CancellationToken.None));
      var whatTheOutboxNumbered = await _sender.ServiceLocator.Resolve<Outbox.ITessageStorage>().NumberTheCommittedAsync(most: 10, CancellationToken.None);
      whatTheOutboxNumbered.Single().Tessage.DeliveryStreamSequenceNumber.Must().Be(1L);

      var receiversInbox = _receiver.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await receiversInbox.InitAsync();
      (await receiversInbox.SaveTessageAsync(tommand.Id, tommandTypeId, serializedTommand,
                                             new DeliveryStreamPosition(SenderDeclaration.Id, sequenceNumber: 1, predecessorSequenceNumber: 0)))
        .Must().Be(ITessagingSqlLayer.SaveTessageResult.NewTessage);
      (await receiversInbox.MarkAsSucceededAsync(tommand.Id, CancellationToken.None)).Must().Be(1);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_host != null) await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   void BuildTheHost()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _sender = _host.RegisterEndpoint(new SenderDeclaration());
      _receiver = _host.RegisterEndpoint(new ReceiverDeclaration(this));
   }

   public class when_the_endpoints_start_again : Given_a_tommand_its_receiver_handled_that_its_sender_has_not_marked_as_received
   {
      AggregateException? _hostDisposalException;
      IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage> _whatTheSenderStillOwesTheReceiverOnceTheHostIsDisposed = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _host!.StartAsync();
         await AwaitTheSendersConnectionToTheReceiverAsync();
         _hostDisposalException = await WhatDisposingTheHostThrewAsync();
         _whatTheSenderStillOwesTheReceiverOnceTheHostIsDisposed = await WhatTheSenderOwesTheReceiverAsync();
      }

      ///<summary>The connection's delivery stream takes in what the Sender owes the Receiver as the connection is made, so the<br/>
      /// redelivery is under way once the connection is.</summary>
      async Task AwaitTheSendersConnectionToTheReceiverAsync()
      {
         var sendersRouter = _sender.ServiceLocator.Resolve<ITessagingRouter>();
         var deadline = DateTime.UtcNow + ConnectionTimeout;
         while(!sendersRouter.HasLiveConnectionTo(ReceiverDeclaration.Id))
         {
            if(DateTime.UtcNow > deadline) throw new TimeoutException($"The Sender had no connection to the Receiver {ConnectionTimeout} after the host started.");
            await Task.Delay(TimeSpan.FromMilliseconds(10));
         }
      }

      async Task<AggregateException?> WhatDisposingTheHostThrewAsync()
      {
         var host = _host!;
         _host = null;
         try
         {
            await host.DisposeAsync();
            return null;
         }
         catch(AggregateException exception)
         {
            return exception;
         }
      }

      ///<summary>Read through a host built over the same databases, and disposed unstarted.</summary>
      async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> WhatTheSenderOwesTheReceiverAsync()
      {
         BuildTheHost();
         var sendersOutbox = _sender.ServiceLocator.Resolve<ITessagingSqlLayer.IOutboxSqlLayer>();
         await sendersOutbox.InitAsync();
         return await sendersOutbox.GetUndeliveredTessagesForEndpointAsync(ReceiverDeclaration.Id, CancellationToken.None);
      }

      [PCT] public void the_receiver_does_not_handle_the_tommand_again() => _tommandHandlerThreadGate.Passed.Must().Be(0);
      [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();
      [PCT] public void the_sender_has_marked_the_tommand_as_received_once_the_host_is_disposed() => _whatTheSenderStillOwesTheReceiverOnceTheHostIsDisposed.Must().BeEmpty();
   }

   class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "Sender";
      public static EndpointId Id => new(Guid.Parse("B3F139F9-479E-474D-B57F-43F4DBCEF1F7"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }

   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id => new(Guid.Parse("DC379043-7D6D-4CF2-AB0A-B7C85AC234D0"));

      readonly Given_a_tommand_its_receiver_handled_that_its_sender_has_not_marked_as_received _specification;
      internal ReceiverDeclaration(Given_a_tommand_its_receiver_handled_that_its_sender_has_not_marked_as_received specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((MyExactlyOnceTommandItsSenderHasNotMarkedAsReceived _) => _specification._tommandHandlerThreadGate.AwaitPassThroughAsync());
   }
}

public class MyExactlyOnceTommandItsSenderHasNotMarkedAsReceived : Remotable.ExactlyOnce.Tommand;
