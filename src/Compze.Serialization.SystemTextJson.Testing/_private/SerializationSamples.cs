using Compze.Contracts;
using System.Text.Json;
using System.Reflection;
using Compze.Abstractions;
using Compze.Serialization.SystemTextJson._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson.Testing._private;

sealed class SerializationSamples : ISerializationSamples
{
   readonly DirectoryInfo _folder;
   readonly ITypeMap _typeMap;
   readonly IReadOnlyCollection<Assembly> _assembliesOfTheStoredClasses;
   readonly StoredValues _storedValues;
   readonly List<ListedValue> _listed = [];
   readonly Dictionary<string, Type> _snapshotTypesByStoredName = [];

   internal SerializationSamples(DirectoryInfo folder, IReadOnlyCollection<Assembly> assembliesOfTheStoredClasses, Func<TypeMapBuilder, TypeMapBuilder> declareTypes)
   {
      _folder = folder;
      _assembliesOfTheStoredClasses = assembliesOfTheStoredClasses;
      _typeMap = StoredValues.RequireWhatTheStoresRequire(declareTypes(new TypeMapBuilder())).Build();
      _storedValues = new StoredValues(_typeMap);
   }

   public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull
   {
      Argument.Assert(!_snapshotTypesByStoredName.TryGetValue(storedAs, out var listedAlready) || listedAlready == typeof(TSnapshot),
                      $"Snapshots of two snapshot types are listed as stored as {storedAs}: {listedAlready?.FullName} and {typeof(TSnapshot).FullName}.");
      _snapshotTypesByStoredName[storedAs] = typeof(TSnapshot);
      return Listing(typeof(TTaggregate), Sample.Of(StoredValueKind.Snapshot, storedAs, ReadableNameOf(typeof(TSnapshot)), _storedValues.OfSnapshot(snapshot, typeof(TSnapshot))), fileName: storedAs);
   }

   public ISerializationSamples Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent) where TTaggregate : ITaggregate
   {
      var wrapped = StoredValues.TeventAsPublishedBy(typeof(TTaggregate), tevent);
      return Listing(tevent.GetType(), SampleOf(StoredValueKind.Tevent, wrapped.GetType(), _storedValues.OfTevent(wrapped)), FileNameOf(tevent.GetType()));
   }

   public ISerializationSamples Tessage(IExactlyOnceTessage tessage) =>
      Listing(tessage.GetType(), SampleOf(StoredValueKind.Tessage, tessage.GetType(), _storedValues.OfTessage(tessage)), FileNameOf(tessage.GetType()));

   public ISerializationSamples Document(object document) =>
      Listing(document.GetType(), SampleOf(StoredValueKind.Document, document.GetType(), _storedValues.OfDocument(document)), FileNameOf(document.GetType()));

   public void AssertEachReadsBack()
   {
      var kept = KeptSamples();
      var newlyKept = KeepASampleOfEachListedValueOfANewShape(kept);

      var findings = new Findings(_folder);
      foreach(var sample in kept.Concat(newlyKept)) ReadBack(sample, findings);
      foreach(var unlisted in ClassesTheStoresKeep.In(_assembliesOfTheStoredClasses).Except(_listed.Select(it => it.Class)).OrderBy(it => it.FullName, StringComparer.Ordinal))
         findings.NoValueListedOf(unlisted);
      foreach(var (listed, members) in MembersNoSampleHoldsAValueIn(kept.Concat(newlyKept))) findings.NoSampleHoldsAValueIn(listed, members);
      foreach(var sample in newlyKept) findings.Kept(sample);

      findings.AssertThereAreNone();
   }

   ///<summary>For the values listed of each class, the members today's build writes of them that no sample of the class holds a value in,<br/>
   /// kept or listed: a value listed must fill each, for a sample to guard it.</summary>
   IEnumerable<(Sample Listed, IReadOnlyList<string> Members)> MembersNoSampleHoldsAValueIn(IEnumerable<Sample> kept)
   {
      var samplesOfEachClass = kept.Concat(_listed.Select(it => it.Sample)).ToLookup(it => (it.Kind, it.StoredAs));
      foreach(var listedOfAClass in _listed.Select(it => it.Sample).GroupBy(it => (it.Kind, it.StoredAs)))
      {
         var holdingAValue = samplesOfEachClass[listedOfAClass.Key].SelectMany(it => MembersOf(it).HoldingAValue).ToHashSet(StringComparer.Ordinal);
         var holdingNone = listedOfAClass.SelectMany(it => MembersOf(it).Written).Distinct(StringComparer.Ordinal)
                                         .Where(it => !holdingAValue.Contains(it))
                                         .Order(StringComparer.Ordinal)
                                         .ToList();
         if(holdingNone.Count > 0) yield return (listedOfAClass.First(), holdingNone);
      }
   }

   StoredMembers MembersOf(Sample sample) => StoredMembers.Of(sample.Json, IsTheTypeIdOfANone);

   bool IsTheTypeIdOfANone(string persisted) =>
      _typeMap.TryGetId(persisted, out var typeId) && typeId.Type is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(Option<>.None);

   ///<summary>Keeps a sample of each listed value whose shape no sample of its type has, kept or listed before it, and returns them.</summary>
   IReadOnlyList<Sample> KeepASampleOfEachListedValueOfANewShape(IEnumerable<Sample> kept)
   {
      var shapesGuarded = kept.Select(it => it.WhatItGuards).ToHashSet(StringComparer.Ordinal);
      return [.._listed.Where(it => shapesGuarded.Add(it.Sample.WhatItGuards))
                       .Select(it => Sample.KeptIn(it.Sample.KeepIn(_folder, it.FileName)))];
   }

   ///<summary>Reads <paramref name="sample"/> back, as today's build would read what it holds, noting in <paramref name="findings"/> what doesn't.</summary>
   void ReadBack(Sample sample, Findings findings)
   {
      if(TypeOf(sample) is not {} type)
      {
         findings.TypeNotKnown(sample);
         return;
      }

      try
      {
         foreach(var loss in _storedValues.WhatReadingBackLoses(sample.Kind, type, sample.Json)) findings.Lost(sample, loss);
      }
      catch(JsonException memberOrValueThatDoesNotFitTheType)
      {
         findings.DoesNotRead(sample, memberOrValueThatDoesNotFitTheType);
      }
      catch(InvalidOperationException typeIdThatMapsToNoType)
      {
         findings.DoesNotRead(sample, typeIdThatMapsToNoType);
      }
   }

   ///<summary>The type <paramref name="sample"/> is read as today: the snapshot type of the listed snapshots stored under its class's name, or<br/>
   /// the type its type id resolves to. Null where today's build knows no such type.</summary>
   Type? TypeOf(Sample sample) =>
      sample.Kind == StoredValueKind.Snapshot
         ? _snapshotTypesByStoredName.GetValueOrDefault(sample.StoredAs)
         : _typeMap.TryGetId(sample.StoredAs, out var typeId) ? typeId.Type : null;

   IReadOnlyList<Sample> KeptSamples() =>
      _folder.Exists
         ? [.._folder.EnumerateFiles("*.json", SearchOption.AllDirectories).OrderBy(it => it.FullName, StringComparer.Ordinal).Select(Sample.KeptIn)]
         : [];

   ISerializationSamples Listing(Type @class, Sample sample, string fileName)
   {
      _listed.Add(new ListedValue(@class, sample, fileName));
      return this;
   }

   Sample SampleOf(StoredValueKind kind, Type type, string json) => Sample.Of(kind, _typeMap.GetId(type).CanonicalString, ReadableNameOf(type), json);

   ///<summary>A name for a sample file of <paramref name="type"/>: its name, with those of the types it is nested in, without generic arities.</summary>
   static string FileNameOf(Type type) => type.DeclaringType is {} outer ? $"{FileNameOf(outer)}.{WithoutArity(type.Name)}" : WithoutArity(type.Name);

   static string ReadableNameOf(Type type) =>
      type.IsConstructedGenericType
         ? $"{ReadableNameOf(type.GetGenericTypeDefinition())}<{string.Join(", ", type.GetGenericArguments().Select(ReadableNameOf))}>"
         : WithoutArity(type.FullName!.Replace('+', '.'));

   static string WithoutArity(string name) => name.Split('`')[0];

   ///<summary>A value the specification listed: of a class the stores keep, as a sample not yet kept, and the name a file of it gets.</summary>
   sealed class ListedValue(Type @class, Sample sample, string fileName)
   {
      internal Type Class { get; } = @class;
      internal Sample Sample { get; } = sample;
      internal string FileName { get; } = fileName;
   }
}
