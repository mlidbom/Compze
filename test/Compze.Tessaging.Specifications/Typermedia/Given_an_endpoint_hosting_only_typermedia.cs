using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia.Client;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;
///<summary>The end-to-end proof that a typermedia-only composition works: a best-effort endpoint whose roster holds only typermedia handlers serves a remote client.</summary>
public class Given_an_endpoint_hosting_only_typermedia : UniversalTestBase
{
   readonly TestingEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;
   readonly TypermediaClient _client;

   public Given_an_endpoint_hosting_only_typermedia()
   {
      _host = CurrentTestsEndpointHost.Create();
      _endpoint = _host.RegisterEndpoint(new TypermediaOnlyEndpointDeclaration());
      _client = TypermediaClient.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), builder =>
      {
         builder.ConfigureTransport(registrar => registrar.CurrentTestsEndpointTransportClient())
                .ConfigureSerializer(TestEnv.Serializer switch
                 {
                    Serializer.Newtonsoft     => registrar => registrar.NewtonsoftTypermediaSerializer(),
                    Serializer.SystemTextJson => registrar => registrar.SystemTextJsonTypermediaSerializer(),
                    _                         => throw new ArgumentOutOfRangeException()
                 })
                .DeclareRequiredTypeMappings(registrar => registrar.RequireTessagingSpecificationTypeMappings());
      });
   }

   sealed class LocalLookupTuery(bool exists) : StrictlyLocal.Tueries.StrictlyLocalTuery<LocalLookupTuery, Lookup>
   {
      internal bool Exists { get; } = exists;
   }

   sealed class LocalLookupTommand(bool exists) : StrictlyLocal.Tommands.StrictlyLocalTommand<Lookup>
   {
      internal bool Exists { get; } = exists;
   }

   class TypermediaOnlyEndpointDeclaration : BestEffortEndpointDeclaration<TypermediaOnlyEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "TypermediaOnly";
      public static EndpointId Id => new(Guid.Parse("4A0EFCC3-49B6-4B8F-8F90-2E12B4B3A1D2"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery(Option<Greeting> (OptionalGreetingTuery tuery) => tuery.Exists ? new Greeting { Message = "Hello Ada!" } : Option.None)
         .ForTuery((LocalLookupTuery tuery) => Lookup.Answer(tuery.Exists))
         .ForTuery((LookupTuery tuery) => Lookup.Answer(tuery.Exists))
         .ForTuery((GreetingTuery tuery) => new Greeting { Message = $"Hello {tuery.Name}!" });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((LocalLookupTommand tommand) => Lookup.Answer(tommand.Exists))
         .ForTommand((LookupTommand tommand) => Lookup.Answer(tommand.Exists))
         .ForTommand((RegisterGreeterTommand tommand) => new GreeterRegistered { Name = tommand.Name });
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync().caf();
      await _client.ConnectAsync(_endpoint.Address!).caf();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync().caf();
      await _host.DisposeAsync().caf();
   }

   [PCT] public void a_pure_client_declaring_only_its_own_type_mappings_can_connect_and_get_the_tuery_handlers_result() =>
      _client.Navigator.Get(new GreetingTuery { Name = "World" }).Message.Must().Be("Hello World!");

   [PCT] public void a_remote_client_posting_a_tommand_receives_the_handlers_result() =>
      _client.Navigator.Post(RegisterGreeterTommand.Create("Greta")).Name.Must().Be("Greta");

   [PCT] public void a_remote_tuery_answering_an_option_restores_Some_with_its_value_and_None()
   {
      _client.Navigator.Get(new OptionalGreetingTuery { Exists = true }).Must().Satisfy(it => it is Option<Greeting>.Some { Value.Message: "Hello Ada!" });
      _client.Navigator.Get(new OptionalGreetingTuery { Exists = false }).Must().Satisfy(it => it is Option<Greeting>.None);
   }

   [PCT] public void a_remote_client_receives_each_concrete_case_of_a_tuerys_or_tommands_declared_result_type() =>
      AssertLookupCases(_client.Navigator);

   [PCT] public void the_endpoint_receives_each_concrete_case_when_navigating_its_own_tuery_or_tommand() =>
      AssertLookupCases(_endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>());

   [PCT] public void strictly_local_tueries_and_tommands_return_each_concrete_case_of_their_declared_result_type()
   {
      var navigator = _endpoint.ServiceLocator.Resolve<IIndependentLocalTypermediaNavigator>();
      navigator.Execute(new LocalLookupTuery(true)).Must().Satisfy(it => it is Lookup.Found { Label: "Ada" });
      navigator.Execute(new LocalLookupTuery(false)).Must().Satisfy(it => it is Lookup.Missing);
      navigator.Execute(new LocalLookupTommand(true)).Must().Satisfy(it => it is Lookup.Found { Label: "Ada" });
      navigator.Execute(new LocalLookupTommand(false)).Must().Satisfy(it => it is Lookup.Missing);
   }

   static void AssertLookupCases(IRemotableTypermediaNavigator navigator)
   {
      navigator.Get(new LookupTuery { Exists = true }).Must().Satisfy(it => it is Lookup.Found { Label: "Ada" });
      navigator.Get(new LookupTuery { Exists = false }).Must().Satisfy(it => it is Lookup.Missing);
      navigator.Post(new LookupTommand { Exists = true }).Must().Satisfy(it => it is Lookup.Found { Label: "Ada" });
      navigator.Post(new LookupTommand { Exists = false }).Must().Satisfy(it => it is Lookup.Missing);
   }

   [PCT] public void a_remote_client_can_navigate_a_chain_of_steps() =>
      _client.Navigator.Navigate(NavigationSpecification.Get(new GreetingTuery { Name = "World" })
                                                        .Select(greeting => greeting.Message))
             .Must().Be("Hello World!");
}
