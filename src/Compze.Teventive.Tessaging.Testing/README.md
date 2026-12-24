# Compze.Teventive.Tessaging.Testing

Serialization samples of the exactly-once tevents that your taggregates publish, as an endpoint's inbox and outbox store them,
read back by every later build.

[Compze.Serialization.Testing](https://www.nuget.org/packages/Compze.Serialization.Testing) says what the samples are, and
what the check does. [Compze.Tessaging.Testing](https://www.nuget.org/packages/Compze.Tessaging.Testing), which this package brings,
declares the endpoint's inbox and outbox, and lists its other tessages.

```csharp
ISerializationSamples.FromFolder("SerializationSamples",
                                 types => types.MapTypesFromAssemblyContaining<User>(),
                                 stores => stores.Tessaging())
                     .Tessage<User>(new UserTevent.Renamed("Ada"))
                     .AssertEachReadsBack();
```

- **`Tessage<TTaggregate>(tevent)`** lists a taggregate's exactly-once tevent as the endpoint stores it: with the taggregate's id,
  version and time that publishing gives it, wrapped as that taggregate class wraps the tevents it publishes.
- **If a tevent store persists the same tevents,** list each of them for it too, with `Tevent<TTaggregate>(tevent)` of
  [Compze.Teventive.TeventStore.Testing](https://www.nuget.org/packages/Compze.Teventive.TeventStore.Testing): it writes them in a form
  of its own.

## Installation

```shell
dotnet add package Compze.Teventive.Tessaging.Testing
```

## License

Apache-2.0
