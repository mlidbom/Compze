using Compze.Abstractions;
using Compze.Internals.Serialization;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.SerializedData;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.TeventStore._internal.SqlLayer;

///<summary>What a migration of a domain database's serialized data does with the tevent store's table, which each database engine's<br/>
/// migrator of the store runs in the engine's SQL: checks that the type map has the type of every tevent the store reads, and rewrites<br/>
/// each of them.</summary>
///<remarks>A tevent is read at the versions the database is at, as the wrapper it is stored as, and written by the store's own serializer, at<br/>
/// the versions the build declares, leaving out what the table's columns hold, as the store does.</remarks>
///<remarks>A tevent that an <see cref="ITeventMigration"/> replaced or removed, once <see cref="ITeventStore.PersistMigrations"/> persisted it,<br/>
/// which no read of the store returns, is left at the versions it was stored at: an application persists its tevent migrations so that it<br/>
/// can delete the types of the tevents they replaced, and a migration of its serialized data must not need them mapped again.</remarks>
///<remarks>The store has no lock of its own: the endpoints that use it hold their process locks, which the migration of their inboxes and<br/>
/// outboxes takes.</remarks>
sealed class TeventTableMigration
{
   //todo:compze: ISerializedDataMigration has each store's migrator write its own loop over a table's rows in batches by its key, in each
   //   database engine's migrator of each store. A method of it that runs those batches, given how to read the rows after a key, would
   //   leave each migrator only its SQL. Once it lands, replace the loops in the three migrators of the store.

   ///<summary>The store, as the messages of a migration name it.</summary>
   internal const string StoreName = "the tevent store";

   ///<summary>How many rows a batch of a migration rewrites at most: see <c>ISerializedDataMigration.ExecuteBatchAsync</c>.</summary>
   internal const int RowsPerBatch = 1000;

   ///<summary>The condition on a row of the store's table that holds a tevent the store reads: one that no persisted tevent migration<br/>
   /// replaced or removed. The migration checks and rewrites those rows only: see <see cref="TeventTableMigration"/>.</summary>
   internal const string ARowTheStoreReads = $"{TeventTableSchemaStrings.EffectiveVersion} > 0";

   readonly ITypeMap _typeMap;
   readonly ITypeIdInterner _interner;
   readonly TeventStoreSerializer _serializer;

   internal TeventTableMigration(ITypeMap typeMap, ITypeIdInterner interner)
   {
      _typeMap = typeMap;
      _interner = interner;
      _serializer = new TeventStoreSerializer(typeMap);
   }

   ///<summary>Returns at once a hold of nothing: the store has no lock of its own. See <see cref="TeventTableMigration"/>.</summary>
   internal static Task<IAsyncDisposable> TakeExclusiveUseAsync() => Task.FromResult<IAsyncDisposable>(new NothingHeld());

   ///<summary>Fails if the type map has no type of one of <paramref name="storedTypes"/>, the types of the tevents the store reads, with a message<br/>
   /// that names each such type.</summary>
   internal void AssertTheTypesOfTheTeventsAreMapped(IReadOnlyCollection<StoredTeventType> storedTypes)
   {
      var unmapped = storedTypes.Where(it => !_interner.TryGetTypeId(it.InternedId, out _)).ToList();
      if(unmapped.Count > 0)
         throw new InvalidOperationException(
            $"The tevent store stores tevents of types that the type map doesn't map, so the migration of the domain database's serialized data rewrote nothing:{Environment.NewLine}"
          + string.Join(Environment.NewLine, unmapped.Select(it => it.LastKnownName ?? $"the type interned as {it.InternedId}"))
          + $"{Environment.NewLine}Map the types in the container that runs the migration, as the application's containers map them.");
   }

   ///<summary>The rewriting of the stored tevents, which <paramref name="from"/> are the versions of, for a migration that verifies each with<br/>
   /// <paramref name="verifyRewrittenValue"/>: <c>ISerializedDataMigration.VerifyRewrittenValue</c>.</summary>
   internal TeventRewriting RewritingFrom(SerializedDataVersions from, VerifyRewrittenValue verifyRewrittenValue) => new(this, from, verifyRewrittenValue);

   ///<summary>The verification a migration makes of each value it rewrites: it compares <paramref name="rewritten"/> with<br/>
   /// <paramref name="stored"/>, a value of <paramref name="declaredType"/>, member by member, as <paramref name="asRead"/> reads the stored value,<br/>
   /// and fails for a member whose value was lost, naming the value by <paramref name="description"/>.</summary>
   internal delegate void VerifyRewrittenValue(string description, Type declaredType, string stored, string rewritten, IStoredJson asRead);

   ///<summary>A type of the tevents the store reads: its interned type id, and the name the interner last knew it by.</summary>
   internal sealed class StoredTeventType
   {
      internal StoredTeventType(int internedId, string? lastKnownName)
      {
         InternedId = internedId;
         LastKnownName = lastKnownName;
      }

      internal int InternedId { get; }
      internal string? LastKnownName { get; }
   }

   ///<summary>Rewrites the stored tevents it is given: see <see cref="RewritingFrom"/>.</summary>
   internal sealed class TeventRewriting
   {
      readonly TeventTableMigration _migration;
      readonly TeventStoreSerializer _asStored;
      readonly IStoredJson _asRead;
      readonly VerifyRewrittenValue _verify;

      internal TeventRewriting(TeventTableMigration migration, SerializedDataVersions from, VerifyRewrittenValue verify)
      {
         _migration = migration;
         _asStored = TeventStoreSerializer.At(from, migration._typeMap);
         _asRead = IStoredJson.At(from, migration._typeMap, Option.IsAnAbsenceOfAValue);
         _verify = verify;
      }

      ///<summary>The tevent <paramref name="teventId"/>, stored as the wrapper type interned as <paramref name="internedTypeId"/>, as the store<br/>
      /// writes it, of <paramref name="stored"/>, as its row stores it: verified to have lost nothing of it.</summary>
      internal string Rewrite(Guid teventId, int internedTypeId, string stored)
      {
         var wrapperType = WrapperTypeOf(internedTypeId);
         var rewritten = _migration._serializer.Serialize(_asStored.Deserialize(wrapperType, stored));
         _verify($"the tevent {teventId} in the tevent store", wrapperType, stored, rewritten, _asRead);
         return rewritten;
      }

      Type WrapperTypeOf(int internedTypeId) =>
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
