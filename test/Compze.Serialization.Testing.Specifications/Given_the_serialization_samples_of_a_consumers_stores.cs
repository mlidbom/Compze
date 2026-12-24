using System.Text.Json;
using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Serialization.Testing.Specifications;

///<summary>A consumer's serialization samples, in a folder of their own, of a value of each class its stores store: a <see cref="Cat"/>'s<br/>
/// snapshot, the tevents a cat publishes, an exactly-once and an at-least-once tommand, which an endpoint stores until they are<br/>
/// handled, and a document.</summary>
public class Given_the_serialization_samples_of_a_consumers_stores : IDisposable
{
   private protected static readonly EntityId Tom = new(Guid.Parse("6b0c1d39-31cf-4d6f-9b5e-2c8a51c7e0a4"));
   readonly TemporaryDirectory _folder = new();

   ///<summary>The folder the samples are stored in.</summary>
   protected DirectoryInfo SamplesFolder => _folder.Directory;

   ///<summary>The samples in the folder, of the types of the consumer's domain.</summary>
   protected ISerializationSamples CreateSamples() => CreateSamplesOf(stores => stores.MemoryImageStateStore().TeventStore().Tessaging().DocumentDb());

   ///<summary>The samples in the folder, of the types of the consumer's domain, for the stores <paramref name="declareStores"/> declares.</summary>
   private protected ISerializationSamples CreateSamplesOf(Action<ISampledStoresBuilder> declareStores) =>
      ISerializationSamples.FromFolder(SamplesFolder.FullName, types => types.MapTypesFromAssemblyContaining<FeedTheCat>(), declareStores);

   ///<summary>A snapshot of Tom, with a value in every member.</summary>
   private protected static CatSnapshot TomsSnapshot { get; } = new(Tom, "Tom", nickname: "Tommy", collar: "red", toys: [new Toy("ball", squeak: "eek")], favourite: new Toy("mouse", squeak: "squeak"), livesLeft: 9);

   ///<summary>Tom fed fish, with a value in every member.</summary>
   private protected static FeedTheCat FeedingTomFish { get; } = new(Tom, "fish");

   ///<summary>The consumer's specification: lists a value of each class its stores store, <paramref name="cat"/>, or by default<br/>
   /// <see cref="TomsSnapshot"/>, stored as <paramref name="catsStoredAs"/>, or known by <see cref="Cat"/>'s TypeId where that is null,<br/>
   /// <paramref name="feeding"/>, or by default <see cref="FeedingTomFish"/>, with what <paramref name="listMore"/> lists, and checks the samples.</summary>
   private protected void CheckSamples(string? catsStoredAs = "cat", Func<ISerializationSamples, ISerializationSamples>? listMore = null, CatSnapshot? cat = null, FeedTheCat? feeding = null) =>
      (listMore ?? (it => it))(AddCatSnapshot(CreateSamples(), catsStoredAs, cat ?? TomsSnapshot)
                                           .Tevent<Cat>(new AnimalTevent.Born(Tom))
                                           .Tevent<Cat>(new AnimalTevent.Named("Tom"))
                                           .Tessage(feeding ?? FeedingTomFish)
                                           .Tessage(new TakeTheCatToTheVet(Tom, "a sore paw"))
                                           .Document(new CatPhoto("Tom asleep")))
        .AssertEachReadsBack();

   ///<summary><paramref name="samples"/> listing <paramref name="cat"/>, stored as <paramref name="storedAs"/>, or known by its class's TypeId<br/>
   /// where that is null.</summary>
   static ISerializationSamples AddCatSnapshot(ISerializationSamples samples, string? storedAs, CatSnapshot cat) =>
      storedAs is null ? samples.Snapshot<Cat, CatSnapshot>(cat) : samples.Snapshot<Cat, CatSnapshot>(storedAs, cat);

   ///<summary>What the check fails with.</summary>
   private protected string GetCheckFailureMessage(string? catsStoredAs = "cat", Func<ISerializationSamples, ISerializationSamples>? listMore = null, CatSnapshot? cat = null, FeedTheCat? feeding = null) =>
      Invoking(() => CheckSamples(catsStoredAs, listMore, cat, feeding)).Must().Throw<Exception>().Which.Message;

   ///<summary>Each sample's file, by its path in the folder, without the hash of its shape: <c>Snapshots/cat</c>.</summary>
   protected IReadOnlyList<string> GetStoredSampleNames() =>
      [.._folder.Directory.EnumerateFiles("*.json", SearchOption.AllDirectories)
                .Select(it => $"{it.Directory!.Name}/{Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(it.Name))}")
                .Order(StringComparer.Ordinal)];

   ///<summary>The content of the one sample stored as <paramref name="sample"/>, named as <see cref="GetStoredSampleNames"/> names it.</summary>
   protected JsonObject ReadSample(string sample) => JsonNode.Parse(File.ReadAllText(GetSampleFile(sample).FullName))!.AsObject();

   ///<summary>Changes the sample stored as <paramref name="sample"/>, as an earlier build would have written it otherwise.</summary>
   protected void UpdateSample(string sample, Action<JsonObject> change)
   {
      var content = ReadSample(sample);
      change(content);
      File.WriteAllText(GetSampleFile(sample).FullName, content.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
   }

   FileInfo GetSampleFile(string sample) =>
      _folder.Directory.EnumerateFiles("*.json", SearchOption.AllDirectories).Single(it => $"{it.Directory!.Name}/{it.Name}".StartsWith($"{sample}.", StringComparison.Ordinal));

   public void Dispose()
   {
      _folder.Dispose();
      GC.SuppressFinalize(this);
   }
}
