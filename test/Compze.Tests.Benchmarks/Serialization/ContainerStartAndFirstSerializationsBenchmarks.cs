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
   static readonly Type SnapshotSerializer = InternalSerializers.SnapshotSerializer;
   static readonly Type DocumentDbSerializer = InternalSerializers.DocumentDbSerializer;
   static readonly Type TypermediaSerializer = InternalSerializers.TypermediaSerializer;
   static readonly Type[] SerializerTypes = [SnapshotSerializer, DocumentDbSerializer, TypermediaSerializer, InternalSerializers.TessagingSerializer, InternalSerializers.TeventStoreSerializer];

   static readonly MethodInfo SerializeSnapshot = InternalSerializers.GetMethod(SnapshotSerializer, "Serialize", typeof(object), typeof(Type));
   static readonly MethodInfo DeserializeSnapshot = InternalSerializers.GetMethod(SnapshotSerializer, "Deserialize", typeof(Type), typeof(string));
   static readonly MethodInfo SerializeDocument = InternalSerializers.GetMethod(DocumentDbSerializer, "Serialize", typeof(object));
   static readonly MethodInfo DeserializeDocument = InternalSerializers.GetMethod(DocumentDbSerializer, "Deserialize", typeof(Type), typeof(string));
   static readonly MethodInfo SerializeResult = InternalSerializers.GetMethod(TypermediaSerializer, "SerializeResult", typeof(object), typeof(Type));
   static readonly MethodInfo DeserializeResult = InternalSerializers.GetMethod(TypermediaSerializer, "DeserializeResult", typeof(Type), typeof(string));

   readonly NoteSnapshot _snapshot = new(EntityId.New(), NoteContents.CreateJAStudioStyleContent(noteIndex: 1, conditions: 3));
   PrivateMemberNotes.NoteSnapshot _privateMemberSnapshot = null!;

   int _containers;
   TimeSpan _initialProcessorTime;
   long _initialCompiledMethodCount;
   TimeSpan _initialCompilationTime;

   [GlobalSetup] public void StartCounting()
   {
      CompzeLogger.LogLevel = LogLevel.Warning;
      _privateMemberSnapshot = PrivateMemberNotes.CreateSnapshot(_snapshot);

      _containers = 0;
      _initialProcessorTime = Process.GetCurrentProcess().TotalProcessorTime;
      _initialCompiledMethodCount = JitInfo.GetCompiledMethodCount();
      _initialCompilationTime = JitInfo.GetCompilationTime();
   }

   [GlobalCleanup] public void ReportProcessorAndJitCostsPerContainer()
   {
      var processorTime = Process.GetCurrentProcess().TotalProcessorTime - _initialProcessorTime;
      var methodsCompiled = JitInfo.GetCompiledMethodCount() - _initialCompiledMethodCount;
      var compilationTime = JitInfo.GetCompilationTime() - _initialCompilationTime;
      Console.WriteLine($"// Over {_containers} containers, per container: processor time {processorTime.TotalMicroseconds / _containers:F0} µs, "
                      + $"methods compiled {(double)methodsCompiled / _containers:F1}, compilation time {compilationTime.TotalMicroseconds / _containers:F0} µs.");
   }

   ///<summary>Composes a container with every serializer and resolves each, serializing nothing.</summary>
   [Benchmark] public object[] StartContainer()
   {
      using var container = BuildContainerWithAllSerializers();
      var resolver = container.RootResolver;
      return [..SerializerTypes.Select(resolver.Resolve)];
   }

   ///<summary>Composes a container with every serializer, resolves each, and writes and reads a note: its snapshot, in each of the two shapes<br/>
   /// <see cref="SnapshotSerializerAloneBenchmarks"/> measures, through the snapshot serializer, and its content as a document and as a<br/>
   /// Typermedia query's result.</summary>
   [Benchmark] public int StartContainerAndRoundTripFirstNote()
   {
      using var container = BuildContainerWithAllSerializers();
      var resolver = container.RootResolver;
      foreach(var serializer in SerializerTypes) resolver.Resolve(serializer);

      var snapshots = resolver.Resolve(SnapshotSerializer);
      var characters = 0;
      foreach(var (snapshot, type) in new (object, Type)[] { (_snapshot, typeof(NoteSnapshot)), (_privateMemberSnapshot, typeof(PrivateMemberNotes.NoteSnapshot)) })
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
      DeserializeResult.Invoke(typermedia, [typeof(NoteContent), result]);

      return characters + document.Length + result.Length;
   }

   IDependencyInjectionContainer BuildContainerWithAllSerializers()
   {
      _containers++;
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>();
      foreach(var serializer in SerializerTypes) InternalSerializers.Register(serializer, builder.Registrar);
      return builder.Build();
   }
}
