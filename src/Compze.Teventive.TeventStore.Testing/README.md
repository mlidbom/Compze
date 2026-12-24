# Compze.Teventive.TeventStore.Testing

Serialization samples of the tevents that the tevent store persists, read back by every later build.

[Compze.Serialization.Testing](https://www.nuget.org/packages/Compze.Serialization.Testing) says what the samples are, and
what the check does.

```csharp
ISerializationSamples.FromFolder("SerializationSamples",
                                 types => types.MapTypesFromAssemblyContaining<VocabNote>(),
                                 stores => stores.TeventStore())
                     .Tevent<User>(new UserTevent.Registered(userId, "someone@example.com"))
                     .AssertEachReadsBack();
```

- **`TeventStore()`** declares the tevent store. It persists the `ITaggregateTeventWithIdentity`s, so the check requires a value
  listed of each such class.
- **`Tevent<TTaggregate>(tevent)`** lists a tevent, wrapped as that taggregate class wraps the tevents it publishes.

## Installation

```shell
dotnet add package Compze.Teventive.TeventStore.Testing
```

## License

Apache-2.0
