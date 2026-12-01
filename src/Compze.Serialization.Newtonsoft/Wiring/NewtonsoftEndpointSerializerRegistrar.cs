using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Serialization.Newtonsoft.Wiring;

///<summary>Declares Newtonsoft.Json as the serializer of an endpoint.</summary>
///<remarks>Compze honours System.Text.Json's string-enum converter. A member or type that chooses another format needs a converter<br/>
/// Newtonsoft can honour, or writing it fails. A consumer's converter owns the JSON it handles directly, including type identification<br/>
/// across renames and checks for unknown members. Nested values delegated to the supplied serializer use Compze's rules.</remarks>
public static class NewtonsoftEndpointSerializerRegistrar
{
   extension(EndpointBuilder @this)
   {
      ///<summary>Declares the endpoint's serializer: Newtonsoft.Json — filling the one serializer parameter every endpoint<br/>
      /// takes (<see cref="EndpointBuilder.Serializer"/>), covering everything the endpoint sends and receives, of every<br/>
      /// tessage kind.</summary>
      public EndpointBuilder NewtonsoftSerializer() => @this.Serializer(registrar => registrar.NewtonsoftTessagingSerializer()
                                                                                              .NewtonsoftTypermediaSerializer());
   }
}

public static class NewtonsoftTypermediaClientSerializerRegistrar
{
   extension(TypermediaClientBuilder @this)
   {
      ///<summary>Declares the pure client's serializer: Newtonsoft.Json — filling the one serializer parameter the client<br/>
      /// takes (<see cref="TypermediaClientBuilder.ConfigureSerializer"/>). A pure client converses only in typermedia, so its<br/>
      /// serializer is the typermedia one.</summary>
      public void NewtonsoftSerializer() => @this.ConfigureSerializer(registrar => registrar.NewtonsoftTypermediaSerializer());
   }
}
