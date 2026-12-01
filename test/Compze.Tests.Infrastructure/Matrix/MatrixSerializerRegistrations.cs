using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Registers the selected serializers once in a suite root, or just the Typermedia serializer in a pure client.</summary>
public static class MatrixSerializerRegistrations
{
   //review-naming: MatrixSerializerRegistrations in the suite's matrix composition.
   sealed class SuiteSerializers;

   public static IComponentRegistrar CurrentTestsSerializersIfNotClonedContainer(this IComponentRegistrar registrar) =>
      TestEnv.Serializer.RegisterSerializers(registrar);

   internal static void ConfigureClient(this Serializer serializer, TypermediaClientBuilder builder)
   {
      switch(serializer)
      {
         case Serializer.Newtonsoft: builder.NewtonsoftSerializer(); break;
         case Serializer.SystemTextJson: builder.SystemTextJsonSerializer(); break;
         default: throw new ArgumentOutOfRangeException(nameof(serializer));
      }
   }

   internal static IComponentRegistrar RegisterSerializers(this Serializer serializer, IComponentRegistrar registrar)
   {
      if(registrar.IsClone || registrar.IsRegistered<SuiteSerializers>()) return registrar;
      registrar.Register(Singleton.For<SuiteSerializers>().Instance(new SuiteSerializers()));
      switch(serializer)
      {
         case Serializer.Newtonsoft:
            //The testing host may host endpoints speaking anything, so it registers every feature's serializer; each feature resolves only its own.
            return registrar.NewtonsoftTessagingSerializer()
                        .NewtonsoftTypermediaSerializer()
                        .NewtonsoftDocumentDbSerializer()
                        .NewtonsoftTeventStoreSerializer()
                        .NewtonsoftTaggregateSnapshotSerializer();
         case Serializer.SystemTextJson:
            return registrar.SystemTextJsonTessagingSerializer()
                        .SystemTextJsonTypermediaSerializer()
                        .SystemTextJsonDocumentDbSerializer()
                        .SystemTextJsonTeventStoreSerializer()
                        .SystemTextJsonTaggregateSnapshotSerializer();
         default:
            throw new ArgumentOutOfRangeException();
      }
   }
}
