using Compze.Contracts;
using System.Text.Json;
using System.Reflection;
using Compze.Internals.Serialization;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

using static Compze.Contracts.Contract;

namespace Compze.Serialization.Testing._private;

sealed class SerializationSamples : ISerializationSamples
{
   readonly DirectoryInfo _folder;
   readonly ITypeMap _typeMap;
   readonly IReadOnlyCollection<Assembly> _assembliesOfTheStoredClasses;
   readonly StoredValues _storedValues;
   readonly TheBuildsVersions _theBuildsVersions;
   readonly List<ListedValue> _listed = [];
   readonly Dictionary<string, Type> _snapshotTypesByStoredName = [];

   internal SerializationSamples(DirectoryInfo folder, IReadOnlyCollection<Assembly> assembliesOfTheStoredClasses, Func<TypeMapBuilder, TypeMapBuilder> declareTypes)
   {
      _folder = folder;
      _assembliesOfTheStoredClasses = assembliesOfTheStoredClasses;
      _typeMap = StoredValues.RequireWhatTheStoresRequire(declareTypes(new TypeMapBuilder())).Build();
      _storedValues = new StoredValues(_typeMap);
      _theBuildsVersions = new TheBuildsVersions(_typeMap);
   }

   public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull
   {
      Argument.Assert(_typeMap.TryGetId(typeof(TTaggregate), out var classesTypeId),
                      $"The snapshots of {typeof(TTaggregate).FullName} are listed to be known by its TypeId, and the type map has none for it. Map it in its assembly's type mapper, map.Map<{typeof(TTaggregate).Name}>(\"<a GUID of its own>\"), and declare that assembly to the samples: types => types.MapTypesFromAssemblyContaining<{typeof(TTaggregate).Name}>().");
      return ListingASnapshot<TTaggregate, TSnapshot>(classesTypeId.CanonicalString, snapshot, fileName: FileNameOf(typeof(TTaggregate)));
   }

   public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull =>
      ListingASnapshot<TTaggregate, TSnapshot>(storedAs, snapshot, fileName: storedAs);

   ///<summary>Lists <paramref name="snapshot"/> among the samples of its class, known by <paramref name="storedAs"/>, in a file named by<br/>
   /// <paramref name="fileName"/>.</summary>
   ISerializationSamples ListingASnapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot, string fileName) where TSnapshot : notnull
   {
      Argument.Assert(!_snapshotTypesByStoredName.TryGetValue(storedAs, out var listedAlready) || listedAlready == typeof(TSnapshot),
                      $"Snapshots of two snapshot types are listed as stored as {storedAs}: {listedAlready?.FullName} and {typeof(TSnapshot).FullName}.");
      _snapshotTypesByStoredName[storedAs] = typeof(TSnapshot);
      return Listing(typeof(TTaggregate), Sample.Of(StoredValueKind.Snapshot, storedAs, ReadableNameOf(typeof(TSnapshot)), _theBuildsVersions.Versions, _storedValues.OfSnapshot(snapshot, typeof(TSnapshot))), fileName);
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
      var stored = StoredSamples();
      var newlyStored = StoreASampleOfEachListedValueOfANewShape(stored);

      var findings = new Findings(_folder);
      var readBack = stored.Concat(newlyStored).Where(it => ReadsBack(it, findings)).ToList();
      foreach(var unlisted in StoredClasses.In(_assembliesOfTheStoredClasses).Except(_listed.Select(it => it.Class)).OrderBy(it => it.FullName, StringComparer.Ordinal))
         findings.NoValueListedOf(unlisted);
      foreach(var (member, listed) in MembersNoSampleHoldsAValueIn(readBack)) findings.NoSampleHoldsAValueIn(member, listed);
      foreach(var sample in newlyStored) findings.NewlyStored(sample);

      findings.AssertThereAreNone();
   }

   ///<summary>Each member today's build writes of the values listed that no sample holds a value in, with a value listed that writes it: a<br/>
   /// value listed must fill it, for a sample to guard it. A member is of its type wherever the type sits, so a value in it anywhere guards it,<br/>
   /// and a member renamed since a sample was stored is the same member in it under the name it was stored as.</summary>
   IEnumerable<(StoredMember Member, Sample Listed)> MembersNoSampleHoldsAValueIn(IEnumerable<Sample> readBack)
   {
      var listed = _listed.Select(it => it.Sample).ToList();
      var holdingAValue = readBack.Concat(listed).SelectMany(MembersOf).Where(it => it.HoldsAValue).Select(it => it.OfItsType).ToHashSet(StringComparer.Ordinal);
      return listed.SelectMany(sample => MembersOf(sample).Select(member => (member, sample)))
                   .Where(it => !holdingAValue.Contains(it.member.OfItsType))
                   .DistinctBy(it => it.member.OfItsType)
                   .OrderBy(it => it.member.OfItsType, StringComparer.Ordinal);
   }

   IReadOnlyList<StoredMember> MembersOf(Sample sample) => _storedValues.MembersIn(TypeOf(sample)!, sample.Json, sample.SerializedDataVersions);

   ///<summary>Stores a sample of each listed value whose shape no sample of its type has, stored or listed before it, and returns them.</summary>
   IReadOnlyList<Sample> StoreASampleOfEachListedValueOfANewShape(IEnumerable<Sample> stored)
   {
      var shapesGuarded = stored.Select(it => it.WhatItGuards).ToHashSet(StringComparer.Ordinal);
      return [.._listed.Where(it => shapesGuarded.Add(it.Sample.WhatItGuards))
                       .Select(it => Sample.StoredIn(it.Sample.StoreIn(_folder, it.FileName)))];
   }

   ///<summary>Whether <paramref name="sample"/> reads back, as a migration would read what it holds, at the versions it was stored at, and<br/>
   /// today's build would write it again, noting in <paramref name="findings"/> what doesn't: a sample that reads may still lose a value.</summary>
   bool ReadsBack(Sample sample, Findings findings)
   {
      if(_theBuildsVersions.WhyItDoesntRead(sample.SerializedDataVersions) is { Count: > 0 } whyNot)
      {
         foreach(var why in whyNot) findings.StoredAtAVersionTheBuildDoesNotRead(sample, why);
         return false;
      }

      if(TypeOf(sample) is not {} type)
      {
         findings.TypeNotKnown(sample);
         return false;
      }

      try
      {
         foreach(var loss in _storedValues.WhatReadingBackLoses(sample.Kind, type, sample.Json, sample.SerializedDataVersions)) findings.Lost(sample, loss);
         return true;
      }
      catch(JsonException memberOrValueThatDoesNotFitTheType)
      {
         findings.DoesNotRead(sample, memberOrValueThatDoesNotFitTheType);
         return false;
      }
      catch(InvalidOperationException typeIdThatMapsToNoType)
      {
         findings.DoesNotRead(sample, typeIdThatMapsToNoType);
         return false;
      }
   }

   ///<summary>The type <paramref name="sample"/> is read as today: the snapshot type of the listed snapshots known as its class is, or<br/>
   /// the type its type id resolves to. Null where today's build knows no such type.</summary>
   Type? TypeOf(Sample sample) =>
      sample.Kind == StoredValueKind.Snapshot
         ? _snapshotTypesByStoredName.GetValueOrDefault(sample.StoredAs)
         : _typeMap.TryGetId(sample.StoredAs, out var typeId) ? typeId.Type : null;

   IReadOnlyList<Sample> StoredSamples() =>
      _folder.Exists
         ? [.._folder.EnumerateFiles("*.json", SearchOption.AllDirectories).OrderBy(it => it.FullName, StringComparer.Ordinal).Select(Sample.StoredIn)]
         : [];

   ISerializationSamples Listing(Type @class, Sample sample, string fileName)
   {
      _listed.Add(new ListedValue(@class, sample, fileName));
      return this;
   }

   Sample SampleOf(StoredValueKind kind, Type type, string json) =>
      Sample.Of(kind, _typeMap.GetId(type).CanonicalString, ReadableNameOf(type), _theBuildsVersions.Versions, json);

   ///<summary>A name for a sample file of <paramref name="type"/>: its name, with those of the types it is nested in, without generic arities.</summary>
   static string FileNameOf(Type type) => type.DeclaringType is {} outer ? $"{FileNameOf(outer)}.{WithoutArity(type.Name)}" : WithoutArity(type.Name);

   static string ReadableNameOf(Type type) =>
      type.IsConstructedGenericType
         ? $"{ReadableNameOf(type.GetGenericTypeDefinition())}<{string.Join(", ", type.GetGenericArguments().Select(ReadableNameOf))}>"
         : WithoutArity(type.FullName!.Replace('+', '.'));

   static string WithoutArity(string name) => name.Split('`')[0];

   ///<summary>A value the specification listed: of a stored class, as a sample not yet stored, and the name a file of it gets.</summary>
   sealed class ListedValue(Type @class, Sample sample, string fileName)
   {
      internal Type Class { get; } = @class;
      internal Sample Sample { get; } = sample;
      internal string FileName { get; } = fileName;
   }
}
