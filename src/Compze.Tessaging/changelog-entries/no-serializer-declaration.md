- **Breaking: an endpoint and a pure Typermedia client no longer declare a serializer.** They write and read what they
  send and keep with Compze's serializer, with nothing declared. Delete `SystemTextJsonSerializer()` from your endpoints'
  environments and from your pure clients' builds. `EndpointBuilder.Serializer(...)` and
  `TypermediaClientBuilder.ConfigureSerializer(...)` are gone, and so is the reference to Compze.Serialization.SystemTextJson
  that the declaration needed.
