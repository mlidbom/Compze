using System.Linq.Expressions;
using BenchmarkDotNet.Attributes;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Teventive.Taggregates;
using Compze.TypeIdentifiers.DependencyInjection;

using static Compze.Internals.Contracts.Contract;
using System.Diagnostics;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What Compze's serializer of taggregate snapshots costs alone: writing and reading 5,000 notes shaped like JAStudio's, warm, in<br/>
/// a process whose serializer has already built its contracts, and reading them once in a freshly composed container, as a cold load of<br/>
/// the memory image state store does: <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *SerializerAlone*</c>.</summary>
///<remarks>The serializer is the memory image state store's internal <c>TaggregateSnapshotSerializer</c>, which test code may be granted only<br/>
/// if its name says that it tests internals (<c>CompzeCodePolicies0004</c>, of Compze.CodePolicies.Analyzers). So it is resolved from the<br/>
/// container by its type, and called through delegates compiled once, which cost what a direct call costs.</remarks>
[MemoryDiagnoser]
public class SnapshotSerializerAloneBenchmarks
{
   const int Notes = 5_000;

   ///<summary>How many of each note's conditions, values declared as an interface, it holds: none, as JAStudio's notes, or three.</summary>
   [Params(0, 3)] public int ConditionsPerNote { get; set; }

   ///<summary>Where each note's classes take their values from when read: their constructors' parameters, or their private members.</summary>
   [Params(SnapshotShape.ConstructorParameters, SnapshotShape.PrivateMembers)] public SnapshotShape Shape { get; set; }

   IDependencyInjectionContainer _container = null!;
   Func<object, Type, string> _serialize = null!;
   Func<Type, string, object?> _deserialize = null!;
   Type _snapshotType = null!;
   object[] _snapshots = [];
   string[] _texts = [];
   IDependencyInjectionContainer _freshContainer = null!;
   Func<Type, string, object?> _coldDeserialize = null!;

   [GlobalSetup]
   public void ComposeAndWarmSerializer()
   {
      _container = BuildSerializerContainer();
      (_serialize, _deserialize) = CompileSnapshotSerializerDelegates(_container);

      var snapshots = Enumerable.Range(0, Notes).Select(index => new NoteSnapshot(EntityId.New(), NoteContents.CreateJAStudioStyleContent(index, ConditionsPerNote)));
      (_snapshotType, _snapshots) = ConvertToBenchmarkShape(snapshots);
      _texts = [.._snapshots.Select(snapshot => _serialize(snapshot, _snapshotType))];
      foreach(var text in _texts)
         State.Assert(_serialize(_deserialize(_snapshotType, text)!, _snapshotType) == text, () => $"A {Shape} note read back doesn't write the text it was read from:{Environment.NewLine}{text}");
   }

   (Type SnapshotType, object[] Snapshots) ConvertToBenchmarkShape(IEnumerable<NoteSnapshot> snapshots) => Shape switch
   {
      SnapshotShape.ConstructorParameters => (typeof(NoteSnapshot), [..snapshots]),
      SnapshotShape.PrivateMembers => (typeof(PrivateMemberNotes.NoteSnapshot), [..snapshots.Select(PrivateMemberNotes.CreateSnapshot)]),
      _ => throw new UnreachableException($"{Shape} is not a {nameof(SnapshotShape)}.")
   };

   [GlobalCleanup] public void DisposeContainer() => _container.Dispose();

   [IterationSetup(Target = nameof(ReadAllNotesInFreshContainer))]
   public void ComposeFreshContainer()
   {
      _freshContainer = BuildSerializerContainer();
      (_, _coldDeserialize) = CompileSnapshotSerializerDelegates(_freshContainer);
   }

   [IterationCleanup(Target = nameof(ReadAllNotesInFreshContainer))] public void DisposeFreshContainer() => _freshContainer.Dispose();

   [Benchmark]
   public int WriteAllNotes()
   {
      var characters = 0;
      foreach(var snapshot in _snapshots) characters += _serialize(snapshot, _snapshotType).Length;
      return characters;
   }

   [Benchmark] public int ReadAllNotes() => DeserializeAllNotes(_deserialize);

   ///<summary>Reads every note once with a serializer composed for this iteration, which builds whatever it builds for its first read, as a<br/>
   /// serializer in a freshly composed memory image state store does in a cold load: <see cref="MemoryImageStateStoreSnapshotSerializationBenchmarks.ColdLoadAllNotes"/> in<br/>
   /// <see cref="MemoryImageStateStoreSnapshotSerializationBenchmarks"/>.</summary>
   [Benchmark] public int ReadAllNotesInFreshContainer() => DeserializeAllNotes(_coldDeserialize);

   int DeserializeAllNotes(Func<Type, string, object?> deserialize)
   {
      var read = 0;
      foreach(var text in _texts)
         if(deserialize(_snapshotType, text) != null) read++;
      return read;
   }

   IDependencyInjectionContainer BuildSerializerContainer()
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>();
      InternalSerializers.Register(InternalSerializers.SnapshotSerializer, builder.Registrar);
      return builder.Build();
   }

   ///<summary>Delegates calling the <c>TaggregateSnapshotSerializer</c> registered in <paramref name="container"/>.</summary>
   static (Func<object, Type, string> Serialize, Func<Type, string, object?> Deserialize) CompileSnapshotSerializerDelegates(IDependencyInjectionContainer container)
   {
      var serializerType = InternalSerializers.SnapshotSerializer;
      var serializer = Expression.Constant(container.RootResolver.Resolve(serializerType), serializerType);

      var snapshot = Expression.Parameter(typeof(object), "snapshot");
      var snapshotType = Expression.Parameter(typeof(Type), "snapshotType");
      var text = Expression.Parameter(typeof(string), "text");

      var serialize = Expression.Lambda<Func<object, Type, string>>(Expression.Call(serializer, InternalSerializers.GetMethod(serializerType, "Serialize", typeof(object), typeof(Type)), snapshot, snapshotType), snapshot, snapshotType);
      var deserialize = Expression.Lambda<Func<Type, string, object?>>(Expression.Call(serializer, InternalSerializers.GetMethod(serializerType, "Deserialize", typeof(Type), typeof(string)), snapshotType, text), snapshotType, text);
      return (serialize.Compile(), deserialize.Compile());
   }
}
