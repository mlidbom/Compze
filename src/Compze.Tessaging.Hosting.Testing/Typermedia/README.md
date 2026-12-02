# Connecting a pure Typermedia client in a test

A specification uses the production `TypermediaClient`. It runs in its own container and can connect to several endpoints.

```csharp
await using var client = TypermediaClient.Build(new MicrosoftContainerBuilder(), builder =>
{
   builder.ConfigureTransport(registrar => registrar.NamedPipeEndpointTransportClient());
   builder.SystemTextJsonSerializer();
   builder.DeclareRequiredTypeMappings(registrar => registrar.RequireMappedTypesFromAssemblyContaining<MyTuery>());
});
await client.ConnectAsync(endpoint.Address!);
var answer = await client.Navigator.GetAsync(new MyTuery());
```

For HTTP, reference `Compze.Tessaging.Transport.AspNetCore` and call `AspNetCoreEndpointTransportClient()`. The client runs no transport server.
