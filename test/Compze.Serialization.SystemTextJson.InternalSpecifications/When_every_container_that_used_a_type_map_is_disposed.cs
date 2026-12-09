using System.Runtime.CompilerServices;
using Compze.Abstractions.Serialization._internal;
using Compze.DependencyInjection;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TeventStore.Abstractions._internal;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>What the serializers build for a container's type map, such as their System.Text.Json options, is kept no longer than the type<br/>
/// map is used: once every container that used it is disposed, the type map is collected, and lets go of the types it maps, so that an<br/>
/// assembly loaded to be unloaded again, such as a plugin's, can be.</summary>
[Collection(nameof(SpecificationsOfWhatTheGarbageCollectorCollects))]
public class When_every_container_that_used_a_type_map_is_disposed
{
   readonly WeakReference _typeMap;

   public When_every_container_that_used_a_type_map_is_disposed()
   {
      _typeMap = TheTypeMapOfADisposedContainerThatWroteWithEachKindOfSerializer();
      GC.Collect();
      GC.WaitForPendingFinalizers();
      GC.Collect();
   }

   [XF] public void the_type_map_is_collected() => _typeMap.IsAlive.Must().BeFalse();

   ///<summary>A method of its own, so that nothing of it is left on the stack of the caller, which checks what was collected. It writes a<br/>
   /// value with a serializer that has rules of its own, the tevent store's, and with one that has none, the document db's.</summary>
   [MethodImpl(MethodImplOptions.NoInlining)]
   static WeakReference TheTypeMapOfADisposedContainerThatWroteWithEachKindOfSerializer()
   {
      using var container = DIContainer.Microsoft
                                       .CreateTestingContainerBuilder()
                                       ._mutate(it => SerializerTest.RegisterSerializers(it.Registrar).RequireMappedTypesFromAssemblyContaining<SerializerTest>())
                                       .Build();
      var resolver = container.RootResolver;
      resolver.Resolve<IDocumentDbSerializer>().Serialize(new When_two_containers_declare_type_mappings.HoldsAValue(new When_two_containers_declare_type_mappings.Parcel("books")));
      resolver.Resolve<ITeventStoreSerializer>().Serialize(new TaggregateTevent<TeventStoreTeventSerializerTests.TestTevent>(new TeventStoreTeventSerializerTests.TestTevent("Test1", "Test2")));
      return new WeakReference(resolver.Resolve<ITypeMap>());
   }
}
