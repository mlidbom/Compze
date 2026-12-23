using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Must;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>An exactly-once endpoint stores the tessage types each of its peers handles in its domain database, replacing them<br/>
/// whenever the peer advertises others, however many there are.</summary>
///<remarks>An internal specification because through the public API it would take a peer that declares thousands of tessage types.</remarks>
public class When_an_endpoint_stores_the_tessage_types_a_peer_handles : UniversalTestBase
{
   static readonly EndpointId PeerId = new(Guid.Parse("7B0C4C2E-52D5-4C0E-8E0B-0C5B1B8F3D61"));

   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _endpoint;

   public When_an_endpoint_stores_the_tessage_types_a_peer_handles()
   {
      _host = MatrixEndpointHost.Create();
      _endpoint = _host.RegisterEndpoint(new StoringEndpointDeclaration());
   }

   class StoringEndpointDeclaration : ExactlyOnceEndpointDeclaration<StoringEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "StoringEndpoint";
      public static EndpointId Id => new(Guid.Parse("E2A9F0B7-3C1D-4B53-9B0E-6F6D0E5B7C24"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();
   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task more_types_than_the_2100_parameters_a_SQL_Server_command_can_have_are_all_stored()
   {
      var types = TypeIdStrings(2200);

      await StoreAsync(types);

      (await StoredTypesAsync()).SetEquals(types).Must().BeTrue();
   }

   [PCT] public async Task the_types_of_a_later_advertisement_replace_those_of_the_earlier()
   {
      await StoreAsync(TypeIdStrings(3));
      var laterTypes = TypeIdStrings(2);

      await StoreAsync(laterTypes);

      (await StoredTypesAsync()).SetEquals(laterTypes).Must().BeTrue();
   }

   [PCT] public async Task a_peer_that_handles_no_types_any_longer_is_stored_with_none()
   {
      await StoreAsync(TypeIdStrings(3));

      await StoreAsync(TypeIdStrings(0));

      (await StoredTypesAsync()).Count.Must().Be(0);
   }

   ITessagingSqlLayer.IPeerRegistrySqlLayer SqlLayer => _endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IPeerRegistrySqlLayer>();

   async Task StoreAsync(IReadOnlySet<string> types) =>
      await TransactionScopeBX.ExecuteAsync(() => SqlLayer.SaveAdvertisementAsync(PeerId, types, CancellationToken.None));

   async Task<IReadOnlySet<string>> StoredTypesAsync() =>
      (await SqlLayer.GetPeersAsync(CancellationToken.None)).Single(it => it.Id == PeerId).HandledTessageTypes;

   static HashSet<string> TypeIdStrings(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid().ToString()).ToHashSet();
}
