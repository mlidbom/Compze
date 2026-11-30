using System.Linq.Expressions;
using BenchmarkDotNet.Attributes;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Teventive.Taggregates;
using Compze.TypeIdentifiers.DependencyInjection;

using static Compze.Contracts.Contract;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What Compze's two serializers of taggregate snapshots cost alone: writing and reading 5,000 notes shaped like JAStudio's, warm, in<br/>
/// a process whose serializer has already built its contracts, and reading them once in a freshly composed container, as a cold load of<br/>
/// the memory image state store does: <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *SerializerAlone*</c>.</summary>
///<remarks>The serializer is Compze's internal <c>ITaggregateSnapshotSerializer</c>, which a test project may reach only if its name says<br/>
/// Internals (the code policy TestProjectInternalsVisibleToPolicy). So it is resolved from the container by its type, and called through<br/>
/// delegates compiled once, which cost what a direct call costs.</remarks>
[MemoryDiagnoser]
public class SnapshotSerializerAloneBenchmarks
{
   const int Notes = 5_000;

   [Params(CompzeSerializer.Newtonsoft, CompzeSerializer.SystemTextJson)] public CompzeSerializer Serializer { get; set; }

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
   Func<Type, string, object?> _freshlyComposedDeserialize = null!;

   [GlobalSetup]
   public void ComposeTheSerializerAndWarmIt()
   {
      _container = AContainerWithTheSerializer();
      (_serialize, _deserialize) = TheSnapshotSerializerOf(_container);

      var snapshots = Enumerable.Range(0, Notes).Select(index => new NoteSnapshot(TaggregateId.New(), NoteContents.ShapedLikeJAStudios(index, ConditionsPerNote)));
      (_snapshotType, _snapshots) = InTheShapeBenchmarked(snapshots);
      _texts = [.._snapshots.Select(snapshot => _serialize(snapshot, _snapshotType))];
      foreach(var text in _texts)
         State.Assert(_serialize(_deserialize(_snapshotType, text)!, _snapshotType) == text, () => $"A {Shape} note read back by {Serializer} doesn't write the text it was read from:{Environment.NewLine}{text}");
   }

   (Type SnapshotType, object[] Snapshots) InTheShapeBenchmarked(IEnumerable<NoteSnapshot> snapshots) => Shape switch
   {
      SnapshotShape.ConstructorParameters => (typeof(NoteSnapshot), [..snapshots]),
      SnapshotShape.PrivateMembers => (typeof(KeptInPrivateMembers.NoteSnapshot), [..snapshots.Select(KeptInPrivateMembers.SnapshotOf)]),
      _ => throw new ArgumentOutOfRangeException(nameof(Shape), Shape, null)
   };

   [GlobalCleanup] public void DisposeTheContainer() => _container.Dispose();

   [IterationSetup(Target = nameof(ReadEveryNoteOnceInAFreshContainer))]
   public void ComposeAFreshContainer()
   {
      _freshContainer = AContainerWithTheSerializer();
      (_, _freshlyComposedDeserialize) = TheSnapshotSerializerOf(_freshContainer);
   }

   [IterationCleanup(Target = nameof(ReadEveryNoteOnceInAFreshContainer))] public void DisposeTheFreshContainer() => _freshContainer.Dispose();

   [Benchmark]
   public int WriteEveryNote()
   {
      var characters = 0;
      foreach(var snapshot in _snapshots) characters += _serialize(snapshot, _snapshotType).Length;
      return characters;
   }

   [Benchmark] public int ReadEveryNote() => ReadEveryNoteWith(_deserialize);

   ///<summary>Reads every note once with a serializer composed for this iteration, which builds whatever it builds for its first read, as a<br/>
   /// serializer in a freshly composed memory image state store does in a cold load: <c>LoadEveryNoteCold</c> in<br/>
   /// <see cref="SnapshotSerializationThroughTheStoreBenchmarks"/>.</summary>
   [Benchmark] public int ReadEveryNoteOnceInAFreshContainer() => ReadEveryNoteWith(_freshlyComposedDeserialize);

   int ReadEveryNoteWith(Func<Type, string, object?> deserialize)
   {
      var read = 0;
      foreach(var text in _texts)
         if(deserialize(_snapshotType, text) != null) read++;
      return read;
   }

   IDependencyInjectionContainer AContainerWithTheSerializer()
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>().TaggregateSnapshotSerializerOf(Serializer);
      return builder.Build();
   }

   ///<summary>Delegates calling the <c>ITaggregateSnapshotSerializer</c> registered in <paramref name="container"/>.</summary>
   static (Func<object, Type, string> Serialize, Func<Type, string, object?> Deserialize) TheSnapshotSerializerOf(IDependencyInjectionContainer container)
   {
      var serializerInterface = typeof(ISnapshotable<,>).Assembly.GetType("Compze.Teventive.Taggregates._internal.ITaggregateSnapshotSerializer", throwOnError: true)!;
      var serializer = Expression.Constant(container.RootResolver.Resolve(serializerInterface), serializerInterface);

      var snapshot = Expression.Parameter(typeof(object), "snapshot");
      var snapshotType = Expression.Parameter(typeof(Type), "snapshotType");
      var text = Expression.Parameter(typeof(string), "text");

      var serialize = Expression.Lambda<Func<object, Type, string>>(Expression.Call(serializer, serializerInterface.GetMethod("Serialize")!, snapshot, snapshotType), snapshot, snapshotType);
      var deserialize = Expression.Lambda<Func<Type, string, object?>>(Expression.Call(serializer, serializerInterface.GetMethod("Deserialize")!, snapshotType, text), snapshotType, text);
      return (serialize.Compile(), deserialize.Compile());
   }
}
