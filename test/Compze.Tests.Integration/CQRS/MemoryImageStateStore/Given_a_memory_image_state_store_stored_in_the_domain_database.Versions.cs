using System.Data.Common;
using System.Diagnostics;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common.Teventive;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_stored_in_the_domain_database
{
   int VocabVersion => GetReader(MemoryImage).Get<StoredVocab>(VocabId).Version;

   ///<summary>Changes the vocab's meaning in a unit of work, and returns the version of the tevent it publishes.</summary>
   int ChangeVocabMeaning(string meaning) => MemoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
   {
      var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
      var published = new PublishedTeventRecorder(vocab);
      vocab.ChangeMeaning(meaning);
      return published.All.Single().Tevent.TaggregateVersion;
   });

   public class after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      public after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning()
      {
         RunInUnitOfWork(MemoryImage, taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         ChangeVocabMeaning("to eat");
      }

      [PCT] public void the_vocab_is_at_version_2() => VocabVersion.Must().Be(2);

      public class and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly StorageChanges _changes;

         public and_the_memory_image_loads_from_its_tables_again() => _changes = GetStore(MemoryImage).LoadFromStorage();

         [PCT] public void the_vocab_is_still_at_version_2() => VocabVersion.Must().Be(2);
         [PCT] public void it_reports_nothing_changed() => _changes.Changed.Must().BeEmpty();
      }

      public class and_the_next_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartMemoryImageAsync();
         }

         [PCT] public void the_vocab_is_at_version_2_there() => VocabVersion.Must().Be(2);

         public class and_a_unit_of_work_changes_its_meaning_again : and_the_next_memory_image_starts
         {
            int _teventVersion;

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               _teventVersion = ChangeVocabMeaning("to dine");
            }

            [PCT] public void the_tevent_has_version_3() => _teventVersion.Must().Be(3);
            [PCT] public void the_vocab_is_at_version_3() => VocabVersion.Must().Be(3);
         }
      }

      public class and_the_memory_image_writes_every_taggregate_anew_and_the_next_one_starts : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            GetStore(MemoryImage).WriteAllToStorage();
            await RestartMemoryImageAsync();
         }

         [PCT] public void the_vocab_is_at_version_2_there() => VocabVersion.Must().Be(2);
      }

      public class and_another_program_sets_the_version_in_its_row_back_to_1_and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly StorageChanges _changes;

         public and_another_program_sets_the_version_in_its_row_back_to_1_and_the_memory_image_loads_from_its_tables_again()
         {
            ExecuteScalar($"UPDATE {TaggregateTable} SET Version = 1");
            _changes = GetStore(MemoryImage).LoadFromStorage();
         }

         [PCT] public void the_vocab_is_at_the_version_its_row_holds() => VocabVersion.Must().Be(1);
         [PCT] public void it_reports_the_vocab_changed() => _changes.Changed.Must().SequenceEqual([VocabId]);
      }

      public class and_another_program_inserts_a_row_of_another_vocab_that_names_no_version_and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly EntityId _insertedId = new(Guid.NewGuid());

         public and_another_program_inserts_a_row_of_another_vocab_that_names_no_version_and_the_memory_image_loads_from_its_tables_again()
         {
            ExecuteScalar($"INSERT INTO {TaggregateTable} (Id, TypeId, Snapshot) SELECT @id, TypeId, @snapshot FROM {TaggregateTable}",
                          ("@id", _insertedId.Value),
                          ("@snapshot", $$"""{"Id":"{{_insertedId.Value}}","Question":"nomu","Meaning":"to drink"}"""));
            GetStore(MemoryImage).LoadFromStorage();
         }

         [PCT] public void the_inserted_vocab_is_at_version_1() => GetReader(MemoryImage).Get<StoredVocab>(_insertedId).Version.Must().Be(1);
      }
   }

   ///<summary>The table is as Compze 0.125.0-alpha created it, and holds the row of a vocab, as the first memory image starts.</summary>
   public class whose_table_was_created_before_rows_held_the_version : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      //todo: Remove this class with the code it specifies, which adds the version's column: see the todo in MsSqlMemoryImageStateStoreSqlLayer.Schema.cs.
      public whose_table_was_created_before_rows_held_the_version() : base(TestDatabaseSchemas.CreatedByUsers)
      {
         ReserveDomainDatabase();
         ExecuteScalar(CreateTableWithoutVersionSql);
         ExecuteScalar($"INSERT INTO {TaggregateTable} (Id, TypeId, Snapshot) VALUES (@id, '449d8227-225b-4300-84bc-b6282b990af5, 0', @snapshot)",
                       ("@id", VocabId.Value),
                       ("@snapshot", $$"""{"Id":"{{VocabId.Value}}","Question":"taberu","Meaning":"to eat"}"""));
      }

      static string CreateTableWithoutVersionSql => TestEnv.SqlLayer switch
      {
         SqlLayer.PgSql => $"""
                            CREATE FUNCTION MemoryImageSnapshotHash(snapshot text) RETURNS bytea
                            LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $hash$ SELECT sha256(convert_to(snapshot, 'UTF8')) $hash$;
                            CREATE TABLE {TaggregateTable}
                            (
                                Id UUID NOT NULL PRIMARY KEY,
                                TypeId VARCHAR(400) NOT NULL,
                                Snapshot TEXT NOT NULL,
                                SnapshotHash BYTEA GENERATED ALWAYS AS (MemoryImageSnapshotHash(Snapshot)) STORED
                            )
                            """,
         SqlLayer.MsSql => $"""
                            CREATE TABLE {TaggregateTable}
                            (
                                Id uniqueidentifier NOT NULL,
                                TypeId nvarchar(400) NOT NULL,
                                Snapshot nvarchar(max) NOT NULL,
                                SnapshotHash AS CAST(HASHBYTES('SHA2_256', Snapshot) AS binary(32)) PERSISTED,
                                CONSTRAINT PK_{TaggregateTable} PRIMARY KEY CLUSTERED (Id)
                            )
                            """,
         SqlLayer.MySql => $"""
                            CREATE TABLE {TaggregateTable}
                            (
                                Id CHAR(36) NOT NULL,
                                TypeId VARCHAR(400) NOT NULL,
                                Snapshot LONGTEXT NOT NULL,
                                SnapshotHash BINARY(32) GENERATED ALWAYS AS (UNHEX(SHA2(Snapshot, 256))) STORED,
                                PRIMARY KEY (Id)
                            )
                            ENGINE = InnoDB DEFAULT CHARACTER SET = utf8mb4
                            """,
         _ => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

      [PCT] public void the_vocab_has_the_meaning_its_row_holds() => GetReader(MemoryImage).Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void the_vocab_is_at_version_1() => VocabVersion.Must().Be(1);

      [PCT] public void after_a_first_use_that_fails_as_it_adds_the_versions_column_the_next_use_adds_it()
      {
         using(InjectedDatabaseCommandFailure.FailNextCommand(ReservedDatabase, sql => sql.Contains("ALTER TABLE", StringComparison.Ordinal)))
            Invoking(() => VocabVersion).Must().Throw<DbException>().Which.Message.Must().Contain(InjectedDatabaseCommandFailure.MissingTable);

         VocabVersion.Must().Be(1);
      }

      public class and_a_unit_of_work_changes_its_meaning_and_the_next_memory_image_starts : whose_table_was_created_before_rows_held_the_version
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            ChangeVocabMeaning("to dine");
            await RestartMemoryImageAsync();
         }

         [PCT] public void the_vocab_is_at_version_2_there() => VocabVersion.Must().Be(2);
      }
   }
}
