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
- **`Tessage(tessage)`** lists an at-least-once or exactly-once tommand, or an exactly-once tevent, as an endpoint stores it: a tevent
  in the `PublisherTevent<TTevent>` that publishing wraps it in.
- **`Tessage(wrappedTevent)`** lists a tevent whose publisher wraps it in a wrapper of its own, in that wrapper.
- **A taggregate's tevent** gets its id, its version and its wrapper as the taggregate publishes it. List it with
  `Tessage<TTaggregate>(tevent)` of
  [Compze.Teventive.Tessaging.Testing](https://www.nuget.org/packages/Compze.Teventive.Tessaging.Testing), not with these.

## Installation

```shell
dotnet add package Compze.Tessaging.Testing
```

## License

Apache-2.0
