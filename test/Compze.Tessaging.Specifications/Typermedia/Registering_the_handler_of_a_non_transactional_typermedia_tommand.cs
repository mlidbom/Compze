using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>The handler of an <see cref="INonTransactionalTypermediaTommand"/> runs outside any unit of work, so only<br/>
/// <see cref="ITypermediaHandlerRegistrar.NonTransactionalTommands"/> registers it, and it registers nothing that must be handled<br/>
/// transactionally. Each refusal fails the endpoint's registration, naming why.</summary>
public class Registering_the_handler_of_a_non_transactional_typermedia_tommand : UniversalTestBase
{
   [PCT] public async Task with_the_handlers_that_run_in_a_unit_of_work_fails_naming_NonTransactionalTommands()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      Invoking(() => host.RegisterEndpoint(new EndpointRegisteringItWithTheHandlersThatRunInAUnitOfWork()))
        .Must().Throw<Exception>().Which.Message.Must().Contain(nameof(ITypermediaHandlerRegistrar.NonTransactionalTommands));
   }

   [PCT] public async Task for_a_tommand_that_is_also_an_at_most_once_typermedia_tommand_fails_naming_IMustBeHandledTransactionally()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      Invoking(() => host.RegisterEndpoint(new EndpointRegisteringATommandDeclaringBothKinds()))
        .Must().Throw<Exception>().Which.Message.Must().Contain(nameof(IMustBeHandledTransactionally));
   }

   sealed class EndpointRegisteringItWithTheHandlersThatRunInAUnitOfWork : BestEffortEndpointDeclaration<EndpointRegisteringItWithTheHandlersThatRunInAUnitOfWork>, IEndpointIdentity
   {
      public static string Name => nameof(EndpointRegisteringItWithTheHandlersThatRunInAUnitOfWork);
      public static EndpointId Id { get; } = new(Guid.Parse("9c07e27d-9927-4931-bdf2-cceba9333c6e"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
        .ForTommand((ActOutsideTheDatabaseWithoutAnswering _) => {});
   }

   sealed class EndpointRegisteringATommandDeclaringBothKinds : BestEffortEndpointDeclaration<EndpointRegisteringATommandDeclaringBothKinds>, IEndpointIdentity
   {
      public static string Name => nameof(EndpointRegisteringATommandDeclaringBothKinds);
      public static EndpointId Id { get; } = new(Guid.Parse("9d833d8a-9c8b-4de2-b039-a713c68ba8b2"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
        .ForTommand((TommandDeclaringBothKinds _) => {});
   }
}
