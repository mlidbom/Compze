using Compze.Serialization.SystemTextJson._internal;
using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure;
using Compze.Teventive.TeventStore._internal;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

public class SerializerTest : UniversalTestBase
{
   internal TeventStoreSerializer TeventSerializer => _container.RootResolver.Resolve<TeventStoreSerializer>();
   internal CompzesSystemTextJsonSerializer DocumentSerializer => _container.RootResolver.Resolve<CompzesSystemTextJsonSerializer>();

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

   ///<summary>Registers the tevent store's serializer, and Compze's serializer with no rules of its own, as the document db's is.</summary>
   internal static IComponentRegistrar RegisterSerializers(IComponentRegistrar register) =>
      TeventStoreSerializer.RegisterWith(register)
                           .Register(Singleton.For<CompzesSystemTextJsonSerializer>()
                                              .CreatedBy((ITypeMap typeMap) => new CompzesSystemTextJsonSerializer(typeMap)));

   protected override void DisposeInternal() => _container.Dispose();
}
