using Compze.Abstractions;
using Compze.DocumentDb._internal;
using Compze.Internals.Serialization;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive._internal;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore._internal;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing._private;

///<summary>Values of a type map's types as Compze's stores keep them: written as the store of each <see cref="StoredValueKind"/> writes<br/>
/// them, and read back as it reads them. For checking that what an earlier build stored still reads, with nothing lost.</summary>
sealed class StoredValues
{
   readonly TaggregateSnapshotSerializer _snapshots;
   readonly TeventStoreSerializer _tevents;
   readonly TessagingSerializer _tessages;
   readonly DocumentDbSerializer _documents;
   readonly IStoredJson _storedJson;

   ///<summary>The values of the types <paramref name="typeMap"/> maps, which must map what the stores' serializers require mapped.</summary>
   internal StoredValues(ITypeMap typeMap)
   {
      _snapshots = new TaggregateSnapshotSerializer(typeMap);
      _tevents = new TeventStoreSerializer(typeMap);
      _tessages = new TessagingSerializer(typeMap);
      _documents = new DocumentDbSerializer(typeMap);
      _storedJson = IStoredJson.Of(typeMap, IsAnOptionNone);
   }

   ///<summary>The assemblies whose types the stores' serializers require mapped, as their registrars require them.</summary>
   internal static TypeMapBuilder RequireWhatTheStoresRequire(TypeMapBuilder types)
   {
      //refactor: The assemblies the RegisterWith of each store's serializer requires of a container, repeated here by hand. One list,
      //   which both declare, would keep them in step.
      return types.MapTypesFromAssemblyContaining<EntityId>()
                  .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
                  .MapTypesFromAssemblyContaining<TessagingSerializer>()
                  .MapTypesFromAssemblyContaining<ITaggregateTevent>();
   }

   ///<summary>What a memory image state store keeps of <paramref name="snapshot"/>, a snapshot of a taggregate class whose snapshot type is<br/>
   /// <paramref name="snapshotType"/>.</summary>
   internal string OfSnapshot(object snapshot, Type snapshotType) => _snapshots.Serialize(snapshot, snapshotType);

   ///<summary><paramref name="tevent"/>, wrapped as a <paramref name="taggregateClass"/> wraps it when it publishes it: what the tevent store keeps.</summary>
   internal static ITaggregateTevent<ITaggregateTeventWithIdentity> TeventAsPublishedBy(Type taggregateClass, ITaggregateTeventWithIdentity tevent) =>
      TeventsAsTheirTaggregateClassPublishesThem.Wrap(taggregateClass, tevent);

   ///<summary>What the tevent store keeps of <paramref name="wrappedTevent"/>.</summary>
   internal string OfTevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent) => _tevents.Serialize(wrappedTevent);

   ///<summary>What an endpoint's inbox and outbox keep of <paramref name="tessage"/>.</summary>
   internal string OfTessage(IExactlyOnceTessage tessage) => _tessages.SerializeTessage(tessage);

   ///<summary>What the document db keeps of <paramref name="document"/>.</summary>
   internal string OfDocument(object document) => _documents.Serialize(document);

   ///<summary>Reads <paramref name="json"/>, a <paramref name="kind"/> of value kept as a <paramref name="type"/>, as the store of that kind<br/>
   /// reads it, writes what it read again as the store writes it, and lists what that lost of what <paramref name="json"/> holds: a line for<br/>
   /// each member lost, with what was stored and what came back. Throws as the store's reader does where it can't read <paramref name="json"/>.</summary>
   ///<remarks>A snapshot is kept as the snapshot type of its taggregate's class, a tevent as its wrapper, and a tessage and a document as<br/>
   /// their own types.</remarks>
   internal IReadOnlyList<string> WhatReadingBackLoses(StoredValueKind kind, Type type, string json) =>
      _storedJson.WhatTheRewriteLost(type, stored: json, rewritten: ReadAndWriteAgain(kind, type, json));

   ///<summary>Each member <paramref name="json"/>, kept as a <paramref name="type"/>, holds, of the type it is a member of, wherever that type<br/>
   /// sits in it, and whether it holds a value there.</summary>
   internal IReadOnlyList<StoredMember> MembersIn(Type type, string json) => _storedJson.MembersIn(type, json);

   string ReadAndWriteAgain(StoredValueKind kind, Type type, string json) =>
      kind switch
      {
         StoredValueKind.Snapshot => _snapshots.Serialize(_snapshots.Deserialize(type, json)!, type),
         StoredValueKind.Tevent => _tevents.Serialize(_tevents.Deserialize(type, json)),
         StoredValueKind.Tessage => _tessages.SerializeTessage(_tessages.DeserializeTessage(type, json)),
         StoredValueKind.Document => _documents.Serialize(_documents.Deserialize(type, json)!),
         _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
      };

   ///<summary>Whether a value of <paramref name="type"/> is <see cref="Option{T}.None"/>, Compze's absence of a value.</summary>
   static bool IsAnOptionNone(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Option<>.None);
}
