# Compze.Tessaging.Testing

Serialization samples of the tessages that an exactly-once endpoint's inbox and outbox store, read back by every later build.

[Compze.Serialization.Testing](https://www.nuget.org/packages/Compze.Serialization.Testing) says what the samples are, and
what the check does.

```csharp
ISerializationSamples.FromFolder("SerializationSamples",
                                 types => types.MapTypesFromAssemblyContaining<VocabNote>(),
                                 stores => stores.Tessaging())
                     .Tessage(new RenameVocab(vocabId, "to eat"))
                     .AssertEachReadsBack();
```

- **`Tessaging()`** declares the inbox and the outbox. They store the `IAtLeastOnceTessage`s, which every `IExactlyOnceTessage`
  is too, so the check requires a value listed of each such class.
- **`Tessage(tessage)`** lists an exactly-once tessage or an at-least-once tommand, as an endpoint stores it.

## Installation

```shell
dotnet add package Compze.Tessaging.Testing
```

## License

Apache-2.0
