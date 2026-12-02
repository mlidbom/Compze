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

   extension(IComponentRegistrar @this)
   {
      ///<summary>Installs the five selected feature serializers once on the current root.</summary>
      public IComponentRegistrar CurrentTestsSerializersIfNotClonedContainer() =>
         TestEnv.Serializer.RegisterSerializers(@this);
   }

   extension(Serializer @this)
   {
      internal void ConfigureClient(TypermediaClientBuilder builder)
      {
         switch(@this)
         {
            case Serializer.Newtonsoft: builder.NewtonsoftSerializer(); break;
            case Serializer.SystemTextJson: builder.SystemTextJsonSerializer(); break;
            default: throw new ArgumentOutOfRangeException(nameof(@this));
         }
      }

      internal IComponentRegistrar RegisterSerializers(IComponentRegistrar registrar)
      {
         if(registrar.IsClone || registrar.IsRegistered<SuiteSerializers>()) return registrar;
         registrar.Register(Singleton.For<SuiteSerializers>().Instance(new SuiteSerializers()));
         switch(@this)
         {
            case Serializer.Newtonsoft:
               //The testing host may host endpoints speaking anything, so it registers every feature's serializer. Each feature resolves its own.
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
}
