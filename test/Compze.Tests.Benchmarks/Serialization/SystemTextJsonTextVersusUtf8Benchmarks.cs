using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using BenchmarkDotNet.Attributes;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

using static Compze.Contracts.Contract;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What Compze's System.Text.Json serializer would save if Compze's serializer seams passed UTF-8 bytes, where the medium is bytes, such as<br/>
/// the memory image state store's files: today a snapshot goes from System.Text.Json's UTF-8 to a .NET string and back to UTF-8 for its file, and<br/>
/// the other way when read. 5,000 notes shaped like JAStudio's, with Compze's own options:<br/>
/// <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *TextVersusUtf8*</c>.</summary>
///<remarks>Compze's options are internal to Compze.Serialization.SystemTextJson, so they are composed through reflection, as the serializer of<br/>
/// snapshots composes them. Reading text from a file goes through a <see cref="StreamReader"/> in the store, which costs more than the<br/>
/// <see cref="Encoding.GetString(byte[])"/> measured here: what the text path costs is a lower bound.</remarks>
[MemoryDiagnoser]
public class SystemTextJsonTextVersusUtf8Benchmarks
{
   const int Notes = 5_000;
   static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);

   ///<summary>How many of each note's conditions, values declared as an interface, it holds: none, as JAStudio's notes, or three.</summary>
   [Params(0, 3)] public int ConditionsPerNote { get; set; }

   IDependencyInjectionContainer _container = null!;
   JsonSerializerOptions _options = null!;
   NoteSnapshot[] _snapshots = [];
   byte[][] _files = [];

   [GlobalSetup]
   public void ComposeTheOptionsAndWriteTheFiles()
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>().SystemTextJsonTaggregateSnapshotSerializer();
      _container = builder.Build();
      _options = CompzesOptionsFor(_container.RootResolver.Resolve<ITypeMap>());

      _snapshots = [..Enumerable.Range(0, Notes).Select(index => new NoteSnapshot(TaggregateId.New(), NoteContents.ShapedLikeJAStudios(index, ConditionsPerNote)))];
      _files = [.._snapshots.Select(snapshot => JsonSerializer.SerializeToUtf8Bytes(snapshot, _options))];
      for(var index = 0; index < Notes; index++)
         State.Assert(Utf8WithoutByteOrderMark.GetBytes(JsonSerializer.Serialize(_snapshots[index], _options)).AsSpan().SequenceEqual(_files[index]),
                      () => "Writing a note as text and then as UTF-8 doesn't give the bytes writing it as UTF-8 does.");
   }

   [GlobalCleanup] public void DisposeTheContainer() => _container.Dispose();

   ///<summary>As the store writes a file today: the serializer's text, then encoded as UTF-8.</summary>
   [Benchmark]
   public int WriteEveryNoteAsTextThenUtf8()
   {
      var bytes = 0;
      foreach(var snapshot in _snapshots) bytes += Utf8WithoutByteOrderMark.GetBytes(JsonSerializer.Serialize(snapshot, _options)).Length;
      return bytes;
   }

   [Benchmark]
   public int WriteEveryNoteAsUtf8()
   {
      var bytes = 0;
      foreach(var snapshot in _snapshots) bytes += JsonSerializer.SerializeToUtf8Bytes(snapshot, _options).Length;
      return bytes;
   }

   ///<summary>As the store reads a file today: decoded to text, which the serializer reads.</summary>
   [Benchmark]
   public int ReadEveryNoteFromUtf8ThroughText()
   {
      var read = 0;
      foreach(var file in _files)
         if(JsonSerializer.Deserialize<NoteSnapshot>(Utf8WithoutByteOrderMark.GetString(file), _options) != null) read++;
      return read;
   }

   [Benchmark]
   public int ReadEveryNoteFromUtf8()
   {
      var read = 0;
      foreach(var file in _files)
         if(JsonSerializer.Deserialize<NoteSnapshot>(file, _options) != null) read++;
      return read;
   }

   static JsonSerializerOptions CompzesOptionsFor(ITypeMap typeMap) =>
      (JsonSerializerOptions)typeof(SystemTextJsonSerializerRegistrar).Assembly
                                                                      .GetType("Compze.Serialization.SystemTextJson._private.CompzesJsonSerializerOptions", throwOnError: true)!
                                                                      .GetMethod("For", BindingFlags.Static | BindingFlags.NonPublic)!
                                                                      .Invoke(null, [typeMap, Array.Empty<Action<JsonTypeInfo>>()])!;
}
