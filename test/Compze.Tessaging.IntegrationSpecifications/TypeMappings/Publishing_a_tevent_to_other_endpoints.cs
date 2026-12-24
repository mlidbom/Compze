using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.TypeMappings;

///<summary>An endpoint routes a tevent it publishes by the subscriptions it can resolve, so it publishes a tevent to other<br/>
/// endpoints only when it maps every type a subscription matching the tevent can be built from: the tevent's type-closure.<br/>
/// A subscription it couldn't resolve would otherwise silently miss the tevent.</summary>
public class Publishing_a_tevent_to_other_endpoints : UniversalTestBase
{
#pragma warning disable CA2213 // Disposed in DisposeAsyncInternal through the base lifecycle, which the analyzer cannot see
   readonly TestingEndpointHost _host;
#pragma warning restore CA2213
   readonly BestEffortEndpoint _endpoint;

   public Publishing_a_tevent_to_other_endpoints()
   {
      _host = MatrixEndpointHost.Create();
      _endpoint = _host.RegisterEndpoint(new PublishingEndpoint());
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   void Publish(ITevent tevent) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(tevent));

   [PCT] public void succeeds_for_a_tevent_whose_type_closure_the_endpoint_maps() => Publish(new MyBestEffortTevent());

   [PCT] public void throws_for_a_tevent_with_a_supertype_the_endpoint_does_not_map_naming_that_supertype_and_its_assembly() =>
      Invoking(() => Publish(new TeventWithUnmappedSupertype())).Must().Throw<InvalidOperationException>()
                                                                          .Which.Message.Must().Contain($"no type mapping for {typeof(IUnmappedTevent).FullName}, from the assembly Compze.Tessaging.IntegrationSpecifications");

   [PCT] public void throws_for_a_tevent_whose_type_closure_has_a_contravariant_type_parameter() =>
      Invoking(() => Publish(new ContravariantTevent())).Must().Throw<InvalidOperationException>()
                                                         .Which.Message.Must().Contain("is contravariant");

   class PublishingEndpoint : BestEffortEndpointDeclaration<PublishingEndpoint>, IEndpointIdentity
   {
      public static string Name => "PublishingEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("0C6B5E28-7F14-4A93-B2D8-6E41F09A3C75"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }
}
