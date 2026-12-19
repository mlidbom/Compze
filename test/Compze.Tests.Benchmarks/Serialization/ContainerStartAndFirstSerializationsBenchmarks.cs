using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using BenchmarkDotNet.Attributes;
using Compze.Abstractions;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Internals.Logging;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What a container's start and its first serializations cost, as in a test that composes a container of its own: each of the five<br/>
/// serializers Compze's components build on Compze's serializer resolved, and a note written and read through three of them:<br/>
/// <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *ContainerStartAndFirstSerializations*</c>.</summary>
///<remarks>System.Text.Json builds a type's contract, and Compze's serializer compiles the setters of a type's private members, once in each<br/>
/// <see cref="System.Text.Json.JsonSerializerOptions"/> instance. The options are shared by every container that declares the same type<br/>
/// mappings, for as long as one uses them: what that saved is in dev_docs/Misc-Exploration/serializer-options-shared-across-containers.md.</remarks>
///<remarks>BenchmarkDotNet measures the time of the thread that runs the benchmark. What the rest of the process spends meanwhile, such as the<br/>
/// garbage collector and the JIT, is in the processor time each benchmark prints when it ends, per container, with the methods compiled and<br/>
/// the time the JIT took.</remarks>
[MemoryDiagnoser]
[ProcessorTimeDiagnoser]
public class ContainerStartAndFirstSerializationsBenchmarks
{
   static readonly Type SnapshotSerializer = InternalSerializers.OfSnapshots;
   static readonly Type DocumentDbSerializer = InternalSerializers.OfDocuments;
   static readonly Type TypermediaSerializer = InternalSerializers.OfTypermedia;
   static readonly Type[] EverySerializer = [SnapshotSerializer, DocumentDbSerializer, TypermediaSerializer, InternalSerializers.OfTessages, InternalSerializers.OfTevents];

   static readonly MethodInfo SerializeSnapshot = InternalSerializers.Method(SnapshotSerializer, "Serialize", typeof(object), typeof(Type));
   static readonly MethodInfo DeserializeSnapshot = InternalSerializers.Method(SnapshotSerializer, "Deserialize", typeof(Type), typeof(string));
   static readonly MethodInfo SerializeDocument = InternalSerializers.Method(DocumentDbSerializer, "Serialize", typeof(object));
   static readonly MethodInfo DeserializeDocument = InternalSerializers.Method(DocumentDbSerializer, "Deserialize", typeof(Type), typeof(string));
   static readonly MethodInfo SerializeResult = InternalSerializers.Method(TypermediaSerializer, "SerializeResult", typeof(object), typeof(Type));
   static readonly MethodInfo DeserializeResult = InternalSerializers.GenericMethod(TypermediaSerializer, "DeserializeResult").MakeGenericMethod(typeof(NoteContent));

   readonly NoteSnapshot _snapshot = new(EntityId.New(), NoteContents.ShapedLikeJAStudios(noteIndex: 1, conditions: 3));
   KeptInPrivateMembers.NoteSnapshot _snapshotKeptInPrivateMembers = null!;

   int _containers;
   TimeSpan _processorTimeAtTheStart;
   long _methodsCompiledAtTheStart;
   TimeSpan _compilationTimeAtTheStart;

   [GlobalSetup] public void StartCounting()
   {
      CompzeLogger.LogLevel = LogLevel.Warning;
      _snapshotKeptInPrivateMembers = KeptInPrivateMembers.SnapshotOf(_snapshot);

      _containers = 0;
      _processorTimeAtTheStart = Process.GetCurrentProcess().TotalProcessorTime;
      _methodsCompiledAtTheStart = JitInfo.GetCompiledMethodCount();
      _compilationTimeAtTheStart = JitInfo.GetCompilationTime();
   }

   [GlobalCleanup] public void ReportWhatEachContainerCostTheProcess()
   {
      var processorTime = Process.GetCurrentProcess().TotalProcessorTime - _processorTimeAtTheStart;
      var methodsCompiled = JitInfo.GetCompiledMethodCount() - _methodsCompiledAtTheStart;
      var compilationTime = JitInfo.GetCompilationTime() - _compilationTimeAtTheStart;
      Console.WriteLine($"// Over {_containers} containers, per container: processor time {processorTime.TotalMicroseconds / _containers:F0} µs, "
                      + $"methods compiled {(double)methodsCompiled / _containers:F1}, compilation time {compilationTime.TotalMicroseconds / _containers:F0} µs.");
   }

   ///<summary>Composes a container with every serializer and resolves each, serializing nothing.</summary>
   [Benchmark] public object[] StartAContainer()
   {
      using var container = AContainerWithEverySerializer();
      var resolver = container.RootResolver;
      return [..EverySerializer.Select(resolver.Resolve)];
   }

   ///<summary>Composes a container with every serializer, resolves each, and writes and reads a note: its snapshot, in each of the two shapes<br/>
   /// <see cref="SnapshotSerializerAloneBenchmarks"/> measures, through the snapshot serializer, and its content as a document and as a<br/>
   /// Typermedia query's result.</summary>
   [Benchmark] public int StartAContainerAndSerializeAFirstTime()
   {
      using var container = AContainerWithEverySerializer();
      var resolver = container.RootResolver;
      foreach(var serializer in EverySerializer) resolver.Resolve(serializer);

      var snapshots = resolver.Resolve(SnapshotSerializer);
      var characters = 0;
      foreach(var (snapshot, type) in new (object, Type)[] { (_snapshot, typeof(NoteSnapshot)), (_snapshotKeptInPrivateMembers, typeof(KeptInPrivateMembers.NoteSnapshot)) })
      {
         var text = (string)SerializeSnapshot.Invoke(snapshots, [snapshot, type])!;
         DeserializeSnapshot.Invoke(snapshots, [type, text]);
         characters += text.Length;
      }

      var documents = resolver.Resolve(DocumentDbSerializer);
      var document = (string)SerializeDocument.Invoke(documents, [_snapshot.Content])!;
      DeserializeDocument.Invoke(documents, [typeof(NoteContent), document]);

      var typermedia = resolver.Resolve(TypermediaSerializer);
      var result = (string)SerializeResult.Invoke(typermedia, [_snapshot.Content, typeof(NoteContent)])!;
      DeserializeResult.Invoke(typermedia, [result]);

      return characters + document.Length + result.Length;
   }

   IDependencyInjectionContainer AContainerWithEverySerializer()
   {
      _containers++;
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>();
      foreach(var serializer in EverySerializer) InternalSerializers.Register(serializer, builder.Registrar);
      return builder.Build();
   }
}
