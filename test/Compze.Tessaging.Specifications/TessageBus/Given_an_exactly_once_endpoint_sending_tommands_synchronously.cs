using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint alone, which handles <see cref="TommandHandledInline"/> itself, not deferred, and meets no endpoint<br/>
/// that handles <see cref="TommandNoEndpointHandles"/>, waiting at most a tenth of a second for one. It sends with the synchronous<br/>
/// <see cref="IUnitOfWorkTommandSender.Send"/>, which runs an inline handler only if it was registered in its synchronous form.</summary>
public abstract class Given_an_exactly_once_endpoint_sending_tommands_synchronously : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly List<UnitOfWorkId> _unitsOfWorkTheHandlerRanIn = [];

   protected Given_an_exactly_once_endpoint_sending_tommands_synchronously() => _endpoint = _host.RegisterEndpoint(new SendingEndpoint(this));

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   ///<summary>Registers the handler of <see cref="TommandHandledInline"/>, which records <see cref="HandlerRan"/> in the unit of work it runs in.</summary>
   protected abstract void RegisterTheHandler(IExactlyOnceTommandHandlerRegistrar handle);

   protected void HandlerRan(IUnitOfWorkResolver unitOfWork) => _unitsOfWorkTheHandlerRanIn.Add(unitOfWork.Id);

   protected IReadOnlyList<UnitOfWorkId> UnitsOfWorkTheHandlerRanIn => _unitsOfWorkTheHandlerRanIn;

   ///<summary>Sends <paramref name="tommand"/> with the synchronous <see cref="IUnitOfWorkTommandSender.Send"/>, in a unit of work that<br/>
   /// then commits, and answers that unit of work.</summary>
   protected UnitOfWorkId SendInAUnitOfWork(IExactlyOnceTommand tommand) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.Resolve<IUnitOfWorkTommandSender>().Send(tommand);
         return unitOfWork.Id;
      });

   protected async Task SendAsynchronouslyInAUnitOfWorkAsync(IExactlyOnceTommand tommand) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork => await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand));

   public class whose_handler_of_the_tommand_it_handles_is_registered_in_its_synchronous_form : Given_an_exactly_once_endpoint_sending_tommands_synchronously
   {
      protected override void RegisterTheHandler(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((TommandHandledInline _, IUnitOfWorkResolver unitOfWork) => HandlerRan(unitOfWork));

      public class after_a_unit_of_work_sends_the_tommand : whose_handler_of_the_tommand_it_handles_is_registered_in_its_synchronous_form
      {
         UnitOfWorkId _sendingUnitOfWork = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _sendingUnitOfWork = SendInAUnitOfWork(new TommandHandledInline());
         }

         [PCT] public void the_handler_has_run_once_inline_in_the_senders_unit_of_work() => UnitsOfWorkTheHandlerRanIn.Must().SequenceEqual([_sendingUnitOfWork]);
      }

      [PCT] public void a_synchronous_send_of_a_tommand_no_endpoint_handles_fails_once_the_patience_runs_out_as_an_asynchronous_one_does() =>
         Invoking(() => SendInAUnitOfWork(new TommandNoEndpointHandles())).Must().Throw<NoHandlerForTessageTypeException>();

      [PCT] public async Task an_asynchronous_send_of_a_tommand_no_endpoint_handles_fails_once_the_patience_runs_out() =>
         await InvokingAsync(async () => await SendAsynchronouslyInAUnitOfWorkAsync(new TommandNoEndpointHandles())).Must().ThrowAsync<NoHandlerForTessageTypeException>();
   }

   public class whose_handler_of_the_tommand_it_handles_is_registered_in_its_asynchronous_form : Given_an_exactly_once_endpoint_sending_tommands_synchronously
   {
      protected override void RegisterTheHandler(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand(async (TommandHandledInline _, IUnitOfWorkResolver unitOfWork) =>
         {
            HandlerRan(unitOfWork);
            await Task.Yield();
         });

      [PCT] public void a_synchronous_send_of_the_tommand_fails_saying_to_call_SendAsync() =>
         Invoking(() => SendInAUnitOfWork(new TommandHandledInline())).Must().Throw<InvalidOperationException>().Which.Message
                                                                      .Must().Satisfy(it => it.Contains(nameof(TommandHandledInline), StringComparison.Ordinal)
                                                                                         && it.Contains(nameof(IUnitOfWorkTommandSender.SendAsync), StringComparison.Ordinal));

      public class after_a_synchronous_send_of_the_tommand_fails : whose_handler_of_the_tommand_it_handles_is_registered_in_its_asynchronous_form
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            Invoking(() => SendInAUnitOfWork(new TommandHandledInline())).Must().Throw<InvalidOperationException>();
         }

         [PCT] public void the_handler_has_not_run() => UnitsOfWorkTheHandlerRanIn.Must().BeEmpty();
      }
   }

   sealed class SendingEndpoint : ExactlyOnceEndpointDeclaration<SendingEndpoint>, IEndpointIdentity
   {
      readonly Given_an_exactly_once_endpoint_sending_tommands_synchronously _specification;
      internal SendingEndpoint(Given_an_exactly_once_endpoint_sending_tommands_synchronously specification) => _specification = specification;

      public static string Name => "SynchronousSender";
      public static EndpointId Id { get; } = new(Guid.Parse("4E7A1C3B-92D5-4F08-B6E1-0A3C5D7F9B24"));

      protected override TimeSpan? HandlerAvailabilityPatience => TimeSpan.FromMilliseconds(100);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => _specification.RegisterTheHandler(handle);
   }
}
