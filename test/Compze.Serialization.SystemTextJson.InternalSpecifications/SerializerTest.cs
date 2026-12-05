using Compze.Abstractions.Serialization._internal;
using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.TeventStore.Abstractions._internal;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

public class SerializerTest : UniversalTestBase
{
   internal ITeventStoreSerializer TeventSerializer => _container.RootResolver.Resolve<ITeventStoreSerializer>();
   internal IDocumentDbSerializer DocumentSerializer => _container.RootResolver.Resolve<IDocumentDbSerializer>();

   readonly IDependencyInjectionContainer _container;

   protected SerializerTest()
   {
#pragma warning disable CA2000 // We are disposing this disposable in DisposeInternal
      _container = DIContainer.Microsoft
                             .CreateTestingContainerBuilder()
                             ._mutate(it => RegisterSerializers(it.Registrar)
                                              .RequireMappedTypesFromAssemblyContaining<SerializerTest>())
                             .Build();
#pragma warning restore CA2000
   }

   internal static IComponentRegistrar RegisterSerializers(IComponentRegistrar register) =>
      register.SystemTextJsonTessagingSerializer()
              .SystemTextJsonTypermediaSerializer()
              .SystemTextJsonDocumentDbSerializer()
              .SystemTextJsonTeventStoreSerializer();

   protected override void DisposeInternal() => _container.Dispose();
}
