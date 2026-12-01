using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
using Compze.Internals.Testing;

namespace Compze.Hosting.Testing.Wiring;

public static class TestingComponentRegistrarSerializer
{
   ///<summary>Registers the serializers selected by the current test's pluggable-component configuration, unless this is a cloned container<br/>
   /// (clones inherit them from the root container), or they are registered already: a container whose test database pool registered them,<br/>
   /// as it does, may also hold a component that asks for them itself, such as a memory image state store.</summary>
   public static IComponentRegistrar CurrentTestsSerializersIfNotClonedContainer(this IComponentRegistrar register) =>
      register.CastTo<TestingComponentRegistrar>().CurrentTestsSerializersIfNotClonedContainer();

   public static IComponentRegistrar CurrentTestsSerializersIfNotClonedContainer(this TestingComponentRegistrar @this)
   {
      if(@this.IsClone || @this.HasTheCurrentTestsSerializers)
         return @this;

      @this.HasTheCurrentTestsSerializers = true;

      switch(TestEnv.Serializer)
      {
         case Serializer.Newtonsoft:
            //The testing host may host endpoints speaking anything, so it registers every feature's serializer; each feature resolves only its own.
            return @this.NewtonsoftTessagingSerializer()
                        .NewtonsoftTypermediaSerializer()
                        .NewtonsoftDocumentDbSerializer()
                        .NewtonsoftTeventStoreSerializer()
                        .NewtonsoftTaggregateSnapshotSerializer();
         case Serializer.SystemTextJson:
            return @this.SystemTextJsonTessagingSerializer()
                        .SystemTextJsonTypermediaSerializer()
                        .SystemTextJsonDocumentDbSerializer()
                        .SystemTextJsonTeventStoreSerializer()
                        .SystemTextJsonTaggregateSnapshotSerializer();
         default:
            throw new ArgumentOutOfRangeException();
      }
   }
}
