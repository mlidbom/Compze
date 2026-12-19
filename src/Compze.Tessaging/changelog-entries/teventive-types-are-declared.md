- **Breaking: an endpoint or a pure Typermedia client no longer maps Compze.Teventive's types by itself.** Its serializer's
  registration did, which no longer exists. A taggregate store maps them, so an endpoint with one needs nothing more. One
  without, or a pure client, that receives values holding them, such as a resource holding a taggregate's tevents, declares
  them: `RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>()`. Otherwise reading such a value fails with
  "No type mapping found", naming the type id.
