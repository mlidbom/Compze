using System.Linq.Expressions;
using BenchmarkDotNet.Attributes;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Teventive.Taggregates;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What Compze's two serializers of taggregate snapshots cost alone, warm: writing and reading 5,000 notes shaped like JAStudio's, in<br/>
/// a process whose serializer has already built its contracts:<br/>
/// <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *SerializerAlone*</c>.</summary>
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

   IDependencyInjectionContainer _container = null!;
   Func<object, Type, string> _serialize = null!;
   Func<Type, string, object?> _deserialize = null!;
   NoteSnapshot[] _snapshots = [];
   string[] _texts = [];

   [GlobalSetup]
   public void ComposeTheSerializerAndWarmIt()
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>().TaggregateSnapshotSerializerOf(Serializer);
      _container = builder.Build();
      (_serialize, _deserialize) = TheSnapshotSerializerOf(_container);

      _snapshots = [..Enumerable.Range(0, Notes).Select(index => new NoteSnapshot(TaggregateId.New(), NoteContents.ShapedLikeJAStudios(index, ConditionsPerNote)))];
      _texts = [.._snapshots.Select(snapshot => _serialize(snapshot, typeof(NoteSnapshot)))];
      foreach(var text in _texts) _deserialize(typeof(NoteSnapshot), text);
   }

   [GlobalCleanup] public void DisposeTheContainer() => _container.Dispose();

   [Benchmark]
   public int WriteEveryNote()
   {
      var characters = 0;
      foreach(var snapshot in _snapshots) characters += _serialize(snapshot, typeof(NoteSnapshot)).Length;
      return characters;
   }

   [Benchmark]
   public int ReadEveryNote()
   {
      var read = 0;
      foreach(var text in _texts)
         if(_deserialize(typeof(NoteSnapshot), text) != null) read++;
      return read;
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
