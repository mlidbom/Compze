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
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public class Given_handlers_that_return_null : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly BestEffortEndpoint _endpoint;
   TypermediaClient _client = null!;

   public Given_handlers_that_return_null() => _endpoint = _host.RegisterEndpoint(new Declaration());

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      _client = await CurrentTestsTypermediaClient.ConnectToAsync(_endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings());
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await _host.DisposeAsync();
   }

   sealed class LocalTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<LocalTuery, Lookup>;
   sealed class LocalTommand : StrictlyLocal.Tommands.StrictlyLocalTommand<Lookup>;
   sealed class SelfCreatingTuery : IRemotableCreateMyOwnResultTuery<Lookup>
   {
      public Lookup CreateResult() => null!;
   }

   class Declaration : BestEffortEndpointDeclaration<Declaration>, IEndpointIdentity
   {
      public static string Name => "NullResults";
      public static EndpointId Id => new(Guid.Parse("7d91ca2b-dfd7-40f3-b375-8fe1a85d36be"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((LocalTuery _) => (Lookup)null!)
         .ForTuery((LookupTuery _) => (Lookup)null!);

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((LocalTommand _) => (Lookup)null!)
         .ForTommand((LookupTommand _) => (Lookup)null!);
   }

   [PCT] public void a_remote_tuery_fails_with_the_tuery_and_declared_result_types() =>
      AssertNullResult<LookupTuery>(Invoking(() => _client.Navigator.Get(new LookupTuery())).Must().Throw<TessageHandlerFailedException>().Which);

   [PCT] public void a_remote_tommand_fails_with_the_tommand_and_declared_result_types() =>
      AssertNullResult<LookupTommand>(Invoking(() => _client.Navigator.Post(new LookupTommand())).Must().Throw<TessageHandlerFailedException>().Which);

   [PCT] public void a_strictly_local_tuery_fails_with_the_tuery_and_declared_result_types() =>
      AssertNullResult<LocalTuery>(Invoking(() => Local.Execute(new LocalTuery())).Must().Throw<InvalidOperationException>().Which);

   [PCT] public void a_strictly_local_tommand_fails_with_the_tommand_and_declared_result_types() =>
      AssertNullResult<LocalTommand>(Invoking(() => Local.Execute(new LocalTommand())).Must().Throw<InvalidOperationException>().Which);

   [PCT] public void a_tuery_creating_its_own_null_result_fails_with_the_tuery_and_declared_result_types() =>
      AssertNullResult<SelfCreatingTuery>(Invoking(() => _client.Navigator.Get(new SelfCreatingTuery())).Must().Throw<InvalidOperationException>().Which);

   static void AssertNullResult<TTessage>(Exception failure)
   {
      failure.Message.Must().Contain(typeof(TTessage).FullName!);
      failure.Message.Must().Contain("returned null");
      failure.Message.Must().Contain(typeof(Lookup).FullName!);
   }

   IIndependentLocalTypermediaNavigator Local => _endpoint.ServiceLocator.Resolve<IIndependentLocalTypermediaNavigator>();

   [PCT] public void remote_navigation_rejects_null_tueries_and_tommands_before_sending()
   {
      Invoking(() => _client.Navigator.Get<Lookup>(null!)).Must().Throw<ArgumentNullException>();
      Invoking(() => _client.Navigator.Post<Lookup>(null!)).Must().Throw<ArgumentNullException>();
      Invoking(() => _client.Navigator.Post(null!)).Must().Throw<ArgumentNullException>();
   }

   [PCT] public void strictly_local_navigation_rejects_null_tueries_and_tommands_before_dispatch()
   {
      Invoking(() => Local.Execute<LocalTuery, Lookup>(null!)).Must().Throw<ArgumentNullException>();
      Invoking(() => Local.Execute<Lookup>(null!)).Must().Throw<ArgumentNullException>();
      Invoking(() => Local.Execute(null!)).Must().Throw<ArgumentNullException>();
   }
}
