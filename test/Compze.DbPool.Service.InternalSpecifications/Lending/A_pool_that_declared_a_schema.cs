using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Lending;

///<summary>A pool whose users left the creation of their tables to it, which declared them to the pool, as a test database pool's named<br/>
/// domain databases do: the service lends it a database with the tables.</summary>
public class A_pool_that_declared_a_schema : DbPoolServiceSpecification
{
   const string ReservationName = "declared";
   const string Table = "declared_by_the_pool";

   protected DbPool NewPoolDeclaringTheTable()
   {
      var pool = NewPool();
      pool.DeclareSchema(ReservationName, [TheSqlInstance.StatementCreating(Table)]);
      return pool;
   }

   public class reserving_its_database : A_pool_that_declared_a_schema
   {
      string _reserved = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _reserved = await NewPoolDeclaringTheTable().ConnectionStringForAsync(ReservationName);
      }

      [PCT] public async Task it_is_given_a_database_with_the_table() => (await Instance.HasTableAsync(_reserved, Table)).Must().BeTrue();
      [PCT] public async Task the_table_holds_no_row() => (await Instance.RowsInAsync(_reserved, Table)).Must().Be(0L);
   }

   ///<summary>The service may create one database only, so the pool that reserves after the return is given the returned one.</summary>
   public class after_another_pool_declaring_the_same_wrote_a_row_into_the_only_database_and_returned_it : A_pool_that_declared_a_schema
   {
      string _written = "", _identityOfTheTableWrittenInto = "", _reserved = "";

      protected override int MaximumNumberOfDatabases => 1;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var writer = NewPoolDeclaringTheTable();
         _written = await writer.ConnectionStringForAsync(ReservationName);
         await Instance.InsertARowIntoAsync(_written, Table);
         _identityOfTheTableWrittenInto = await Instance.IdentityOfAsync(_written, Table);
         await ReturnThePoolsAsync();
         _reserved = await NewPoolDeclaringTheTable().ConnectionStringForAsync(ReservationName);
      }

      [PCT] public void it_is_given_the_returned_database() => Instance.DatabaseNamed(_reserved).Must().Be(Instance.DatabaseNamed(_written));
      [PCT] public async Task the_database_has_the_table() => (await Instance.HasTableAsync(_reserved, Table)).Must().BeTrue();
      [PCT] public async Task the_table_holds_no_row() => (await Instance.RowsInAsync(_reserved, Table)).Must().Be(0L);

      [PCT] public async Task the_table_is_the_one_written_into_emptied_rather_than_created_anew() =>
         (await Instance.IdentityOfAsync(_reserved, Table)).Must().Be(_identityOfTheTableWrittenInto);
   }

   ///<summary>The service may create one database only. The other pool's borrower changed the tables the database was set up with, so the<br/>
   /// service can't lend it again as it was set up by emptying it.</summary>
   public class after_another_pool_declaring_the_same_added_a_table_to_the_only_database_and_returned_it : A_pool_that_declared_a_schema
   {
      const string AddedTable = "added_by_its_borrower";
      string _reserved = "";

      protected override int MaximumNumberOfDatabases => 1;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var adder = NewPoolDeclaringTheTable();
         await Instance.CreateTableAsync(await adder.ConnectionStringForAsync(ReservationName), AddedTable);
         await ReturnThePoolsAsync();
         _reserved = await NewPoolDeclaringTheTable().ConnectionStringForAsync(ReservationName);
      }

      [PCT] public async Task the_database_has_the_declared_table() => (await Instance.HasTableAsync(_reserved, Table)).Must().BeTrue();
      [PCT] public async Task the_database_lacks_the_added_table() => (await Instance.HasTableAsync(_reserved, AddedTable)).Must().BeFalse();
   }
}
