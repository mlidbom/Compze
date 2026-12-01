using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Serialization.SystemTextJson.Wiring;

///<summary>Declares System.Text.Json as the serializer of an endpoint or of a pure Typermedia client.</summary>
public static class SystemTextJsonEndpointSerializerRegistrar
{
   extension(EndpointBuilder @this)
   {
      ///<summary>Declares the endpoint's serializer: System.Text.Json, filling the one serializer parameter every endpoint takes<br/>
      /// (<see cref="EndpointBuilder.Serializer"/>), covering everything the endpoint sends and receives, of every tessage kind.</summary>
      public EndpointBuilder SystemTextJsonSerializer() => @this.Serializer(registrar => registrar.SystemTextJsonTessagingSerializer()
                                                                                                  .SystemTextJsonTypermediaSerializer());
   }

   extension(TypermediaClientBuilder @this)
   {
      ///<summary>Declares the pure client's serializer: System.Text.Json, filling the one serializer parameter the client takes<br/>
      /// (<see cref="TypermediaClientBuilder.ConfigureSerializer"/>).</summary>
      public void SystemTextJsonSerializer() => @this.ConfigureSerializer(registrar => registrar.SystemTextJsonTypermediaSerializer());
   }
}
