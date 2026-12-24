using Compze.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.PerformanceSpecifications.Typermedia;

public abstract class PerformanceTestBase : UniversalTestBase
{
   TestingEndpointHost Host { get; }
   protected BestEffortEndpoint ServerEndpoint { get; }
   TypermediaClient Client { get; set; } = null!;
   protected IRemotableTypermediaNavigator Navigator => Client.Navigator;

   protected PerformanceTestBase()
   {
      Host = MatrixEndpointHost.Create(durability: PerformanceTestDatabases.CommitDurability);
      ServerEndpoint = Host.RegisterEndpoint(new BackendEndpointDeclaration());
   }

   class BackendEndpointDeclaration : BestEffortEndpointDeclaration<BackendEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Backend";
      public static EndpointId Id => new(Guid.Parse("DDD0A67C-D2A2-4197-9AF8-38B6AEDF8FA7"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((MyRemoteTuery _) => new MyTueryResult())
         .ForTuery((MyLocalStrictlyLocalTuery _) => new MyTueryResult());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await Host.StartAsync().caf();
      Client = await MatrixTypermediaClient.ConnectToAsync(ServerEndpoint.Address!, registrar => registrar.RequirePerformanceSpecificationTypeMappings()).caf();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await Client.DisposeAsync().caf();
      await Host.DisposeAsync().caf();
   }

   protected internal class MyRemoteTuery : Remotable.NonTransactional.Tueries.Tuery<MyTueryResult>;
   protected internal class MyLocalStrictlyLocalTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<MyLocalStrictlyLocalTuery, MyTueryResult>;
   protected internal class MyTueryResult;
}
