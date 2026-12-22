using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary><see cref="IRemotableTuery{TResult}"/> and <see cref="IRemotableTypermediaTommand{TResult}"/> are covariant, so a tuery that<br/>
/// declares a <see cref="TaxiResource"/> as its result can be navigated as one that returns a <see cref="CarResource"/>. The result is<br/>
/// the whole <see cref="TaxiResource"/> all the same.</summary>
public abstract class Given_a_tuery_and_a_tommand_whose_declared_result_type_has_base_types : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly BestEffortEndpoint _endpoint;
   IRemotableTypermediaNavigator _navigator = null!;

   protected Given_a_tuery_and_a_tommand_whose_declared_result_type_has_base_types() => _endpoint = _host.RegisterEndpoint(new TaxiCompanyEndpointDeclaration());

   protected abstract Task<IRemotableTypermediaNavigator> CreateNavigatorAsync();

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      _navigator = await CreateNavigatorAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   async Task AssertBothReturnTheTaxiAsync<TResult>(IRemotableTuery<TResult> tuery, IRemotableTypermediaTommand<TResult> tommand) where TResult : class
   {
      AssertIsTheTaxi(await _navigator.GetAsync(tuery));
      AssertIsTheTaxi(await _navigator.PostAsync(tommand));
   }

   async Task AssertTheListHoldsTheTaxiAsync<TVehicle>(IRemotableTuery<IReadOnlyList<TVehicle>> tuery) where TVehicle : class =>
      AssertIsTheTaxi((await _navigator.GetAsync(tuery)).Single());

   void AssertSynchronousCallsThroughEachBaseTypeReturnTheTaxi()
   {
      AssertBothReturnTheTaxi<CarResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      AssertBothReturnTheTaxi<VehicleResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      AssertBothReturnTheTaxi<IVehicleResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      AssertBothReturnTheTaxi<object>(new GetTaxiTuery(), new OrderTaxiTommand());

      void AssertBothReturnTheTaxi<TResult>(IRemotableTuery<TResult> tuery, IRemotableTypermediaTommand<TResult> tommand) where TResult : class
      {
         AssertIsTheTaxi(_navigator.Get(tuery));
         AssertIsTheTaxi(_navigator.Post(tommand));
      }
   }

   static void AssertIsTheTaxi(object result) => result.Must().Satisfy(it => it is IVehicleResource { RegistrationNumber: "ABC 123" } and CarResource { Doors: 4 } and TaxiResource { Driver: "Ada" });

   public class navigated_by_a_pure_client : Given_a_tuery_and_a_tommand_whose_declared_result_type_has_base_types
   {
      readonly TypermediaClient _client = MatrixTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings());

      protected override async Task<IRemotableTypermediaNavigator> CreateNavigatorAsync()
      {
         await _client.ConnectAsync(_endpoint.Address!);
         return _client.Navigator;
      }

      protected override async Task DisposeAsyncInternal()
      {
         await _client.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      [PCT] public async Task through_a_base_class_with_instances_of_its_own_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<CarResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public async Task through_an_abstract_base_class_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<VehicleResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public async Task through_an_interface_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<IVehicleResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public async Task through_object_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<object>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public void so_do_both_sent_synchronously_through_each_of_those_types() => AssertSynchronousCallsThroughEachBaseTypeReturnTheTaxi();
      [PCT] public async Task a_list_navigated_through_a_list_of_a_base_class_with_instances_of_its_own_holds_the_declared_class() => await AssertTheListHoldsTheTaxiAsync<CarResource>(new ListTaxisTuery());
      [PCT] public async Task a_list_navigated_through_a_list_of_an_abstract_base_class_holds_the_declared_class() => await AssertTheListHoldsTheTaxiAsync<VehicleResource>(new ListTaxisTuery());
   }

   public class navigated_by_the_endpoint_that_serves_them : Given_a_tuery_and_a_tommand_whose_declared_result_type_has_base_types
   {
      protected override Task<IRemotableTypermediaNavigator> CreateNavigatorAsync() => Task.FromResult(_endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>());

      [PCT] public async Task through_a_base_class_with_instances_of_its_own_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<CarResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public async Task through_an_abstract_base_class_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<VehicleResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public async Task through_an_interface_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<IVehicleResource>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public async Task through_object_both_return_the_declared_result() => await AssertBothReturnTheTaxiAsync<object>(new GetTaxiTuery(), new OrderTaxiTommand());
      [PCT] public void so_do_both_sent_synchronously_through_each_of_those_types() => AssertSynchronousCallsThroughEachBaseTypeReturnTheTaxi();
      [PCT] public async Task a_list_navigated_through_a_list_of_a_base_class_with_instances_of_its_own_holds_the_declared_class() => await AssertTheListHoldsTheTaxiAsync<CarResource>(new ListTaxisTuery());
      [PCT] public async Task a_list_navigated_through_a_list_of_an_abstract_base_class_holds_the_declared_class() => await AssertTheListHoldsTheTaxiAsync<VehicleResource>(new ListTaxisTuery());
   }

   class TaxiCompanyEndpointDeclaration : BestEffortEndpointDeclaration<TaxiCompanyEndpointDeclaration>, IEndpointIdentity
   {
      static readonly TaxiResource Taxi = new("ABC 123", doors: 4, driver: "Ada");

      public static string Name => "TaxiCompany";
      public static EndpointId Id => new(Guid.Parse("8D1F4C27-5B3E-4E0A-9C62-7A41D8E6B395"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((GetTaxiTuery _) => Taxi)
         .ForTuery(IReadOnlyList<TaxiResource> (ListTaxisTuery _) => [Taxi]);

      protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((OrderTaxiTommand _) => Taxi);
   }
}
