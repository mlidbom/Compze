using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.SystemTextJson.Wiring;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Registers Compze's serializers once in a suite root.</summary>
public static class MatrixSerializerRegistrations
{
   //review-naming: MatrixSerializerRegistrations in the suite's matrix composition.
   sealed class SuiteSerializers;

   extension(IComponentRegistrar @this)
   {
      ///<summary>Installs the five feature serializers once on the current root.</summary>
      public IComponentRegistrar CurrentTestsSerializersIfNotClonedContainer()
      {
         if(@this.IsClone || @this.IsRegistered<SuiteSerializers>()) return @this;
         @this.Register(Singleton.For<SuiteSerializers>().Instance(new SuiteSerializers()));
         //The testing host may host endpoints speaking anything, so it registers every feature's serializer. Each feature resolves its own.
         return @this.SystemTextJsonTessagingSerializer()
                     .SystemTextJsonTypermediaSerializer()
                     .SystemTextJsonDocumentDbSerializer()
                     .SystemTextJsonTeventStoreSerializer()
                     .SystemTextJsonTaggregateSnapshotSerializer();
      }
   }
}
