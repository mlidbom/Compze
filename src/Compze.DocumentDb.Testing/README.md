# Compze.DocumentDb.Testing

Serialization samples of the documents that the document db stores, read back by every later build.

[Compze.Serialization.Testing](https://www.nuget.org/packages/Compze.Serialization.Testing) says what the samples are, and
what the check does.

```csharp
ISerializationSamples.FromFolder("SerializationSamples",
                                 types => types.MapTypesFromAssemblyContaining<VocabNote>(),
                                 stores => stores.DocumentDb())
                     .Document(new ReadingSettings(fontSize: 14))
                     .AssertEachReadsBack();
```

- **`DocumentDb()`** declares the document db. No class says that its instances are documents, so the check can't require a
  value of any: list one of each class you store.
- **`Document(document)`** lists a document, as the document db stores it.

## Installation

```shell
dotnet add package Compze.DocumentDb.Testing
```

## License

Apache-2.0
