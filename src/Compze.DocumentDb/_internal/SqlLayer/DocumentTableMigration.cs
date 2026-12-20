using Compze.Abstractions;
using Compze.Internals.Serialization;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.DocumentDb._internal.SqlLayer;

///<summary>What a migration of a domain database's serialized data does with the document db's table, which each database engine's<br/>
/// migrator of the document db runs in the engine's SQL: checks that the type map has the type of every stored document, and rewrites<br/>
/// each.</summary>
///<remarks>A document is read at the versions the database is at, as the type it is stored as, and written by the document db's own<br/>
/// serializer, at the versions the build declares.</remarks>
///<remarks>The document db has no lock of its own: the endpoints that use it hold their process locks, which the migration of their<br/>
/// inboxes and outboxes takes.</remarks>
sealed class DocumentTableMigration
{
   //todo:compze: ISerializedDataMigration has each store's migrator write its own loop over a table's rows in batches by its key, in each
   //   database engine's migrator of each store. A method of it that runs those batches, given how to read the rows after a key, would
   //   leave each migrator only its SQL. Once it lands, replace the loops in the three migrators of the document db.

   ///<summary>The store, as the messages of a migration name it.</summary>
   internal const string StoreName = "the document db";

   ///<summary>How many rows a batch of a migration rewrites at most: see <c>ISerializedDataMigration.ExecuteBatchAsync</c>.</summary>
   internal const int RowsPerBatch = 1000;

   readonly ITypeMap _typeMap;
   readonly ITypeIdInterner _interner;
   readonly DocumentDbSerializer _serializer;

   internal DocumentTableMigration(ITypeMap typeMap, ITypeIdInterner interner)
   {
      _typeMap = typeMap;
      _interner = interner;
      _serializer = new DocumentDbSerializer(typeMap);
   }

   ///<summary>Returns at once a hold of nothing: the document db has no lock of its own. See <see cref="DocumentTableMigration"/>.</summary>
   internal static Task<IAsyncDisposable> TakeExclusiveUseAsync() => Task.FromResult<IAsyncDisposable>(new NothingHeld());

   ///<summary>Fails if the type map has no type of one of <paramref name="storedTypes"/>, the types of the stored documents, with a message that<br/>
   /// names each such type.</summary>
   internal void AssertTheTypesOfTheDocumentsAreMapped(IReadOnlyCollection<StoredDocumentType> storedTypes)
   {
      var unmapped = storedTypes.Where(it => !_interner.TryGetTypeId(it.InternedId, out _)).ToList();
      if(unmapped.Count > 0)
         throw new InvalidOperationException(
            $"The document db stores documents of types that the type map doesn't map, so the migration of the domain database's serialized data rewrote nothing:{Environment.NewLine}"
          + string.Join(Environment.NewLine, unmapped.Select(it => it.LastKnownName ?? $"the type interned as {it.InternedId}"))
          + $"{Environment.NewLine}Map the types in the container that runs the migration, as the application's containers map them.");
   }

   ///<summary>The rewriting of the stored documents, which <paramref name="from"/> are the versions of, for a migration that verifies each with<br/>
   /// <paramref name="verifyRewrittenValue"/>: <c>ISerializedDataMigration.VerifyRewrittenValue</c>.</summary>
   internal DocumentRewriting RewritingFrom(SerializedDataVersions from, VerifyRewrittenValue verifyRewrittenValue) => new(this, from, verifyRewrittenValue);

   ///<summary>The verification a migration makes of each value it rewrites: it compares <paramref name="rewritten"/> with<br/>
   /// <paramref name="stored"/>, a value of <paramref name="declaredType"/>, member by member, as <paramref name="asRead"/> reads the stored value,<br/>
   /// and fails for a member whose value was lost, naming the value by <paramref name="description"/>.</summary>
   internal delegate void VerifyRewrittenValue(string description, Type declaredType, string stored, string rewritten, IStoredJson asRead);

   ///<summary>A type of the stored documents: its interned type id, and the name the interner last knew it by.</summary>
   internal sealed class StoredDocumentType
   {
      internal StoredDocumentType(int internedId, string? lastKnownName)
      {
         InternedId = internedId;
         LastKnownName = lastKnownName;
      }

      internal int InternedId { get; }
      internal string? LastKnownName { get; }
   }

   ///<summary>Rewrites the stored documents it is given: see <see cref="RewritingFrom"/>.</summary>
   internal sealed class DocumentRewriting
   {
      readonly DocumentTableMigration _migration;
      readonly DocumentDbSerializer _asStored;
      readonly IStoredJson _asRead;
      readonly VerifyRewrittenValue _verify;

      internal DocumentRewriting(DocumentTableMigration migration, SerializedDataVersions from, VerifyRewrittenValue verify)
      {
         _migration = migration;
         _asStored = DocumentDbSerializer.At(from, migration._typeMap);
         _asRead = IStoredJson.At(from, migration._typeMap, Option.IsAnAbsenceOfAValue);
         _verify = verify;
      }

      ///<summary>The document at <paramref name="key"/>, stored as the type interned as <paramref name="internedTypeId"/>, as the document db<br/>
      /// writes it, of <paramref name="stored"/>, as its row stores it: verified to have lost nothing of it.</summary>
      internal string Rewrite(string key, int internedTypeId, string stored)
      {
         var type = TypeOf(internedTypeId);
         var description = $"the document {key} of the type {type.FullName} in the document db";
         var document = _asStored.Deserialize(type, stored) ?? throw new InvalidOperationException($"The row of {description} stores null.");
         var rewritten = _migration._serializer.Serialize(document);
         _verify(description, type, stored, rewritten, _asRead);
         return rewritten;
      }

      Type TypeOf(int internedTypeId) =>
         _migration._interner.TryGetTypeId(internedTypeId, out var typeId)
            ? typeId.Type
            : throw new InvalidOperationException($"The type interned as {internedTypeId} is not mapped: the migration checks that every stored type is, before it rewrites anything.");
   }

   ///<summary>The hold of no lock, whose disposal releases nothing.</summary>
   sealed class NothingHeld : IAsyncDisposable
   {
      public ValueTask DisposeAsync() => ValueTask.CompletedTask;
   }
}
