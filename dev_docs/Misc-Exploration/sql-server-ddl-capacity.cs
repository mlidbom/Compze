#:package Microsoft.Data.SqlClient@6.1.3
#:property NuGetAuditMode=direct

// How many pool-database uses a SQL Server completes per second when a test suite's worth of them run at once, with each
// way of resetting a database: the counterpart for SQL Server of
// https://github.com/mlidbom/Compze.DbPool/blob/main/src/Compze.DbPool.MySql/dev_docs/measuring-a-mysql-test-server/ddl_capacity.py, for lending databases with their
// schemas (https://github.com/mlidbom/Compze.DbPool/blob/main/src/Compze.DbPool/dev_docs/TODO/lending-databases-with-their-schemas.md).
//
// Each of <workers> workers holds a connection of its own to a database of its own, dbpool_measurement_capacity_<n>, and
// loops for <seconds>: the reset, a test's schema creation (the 15 tables below, each behind IF NOT EXISTS, as Compze's
// SQL Server schema code creates them), and a test's 5 commits of a row each. The databases are dropped at the end.
//
// The reset is one of:
//    drop-objects       What the DbPool service does: drops every object in the database, and sets read-committed
//                       snapshot isolation on (Compze.DbPool.Service's MsSqlDropAllObjects). The schema creation then
//                       creates every table anew.
//    delete             DELETE FROM every table, in one transaction, children before the tables they reference. The
//                       tables stay, and the schema creation finds them.
//    delete-and-reseed  The same, and then DBCC CHECKIDENT ... RESEED of each table whose identity has given out a value,
//                       so that the next use numbers its rows from 1 again, as in a database created anew.
//
// It also reports SQL Server's own processor time and log flushes for each use: the instance's counters, so they include
// whatever else it did meanwhile. Measure on a quiet server.
//
// Usage: dotnet run --file sql-server-ddl-capacity.cs -- [<workers> [<seconds>]] [--reset <reset>]
//    16 workers, 30 seconds and drop-objects by default. The server is COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING's,
//    or this machine's default instance with Windows authentication.
using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.SqlClient;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string[] resets = ["drop-objects", "delete", "delete-and-reseed"];
var positional = args.TakeWhile(it => !it.StartsWith("--", StringComparison.Ordinal)).Select(it => int.Parse(it, CultureInfo.InvariantCulture)).ToArray();
var workers = positional.Length > 0 ? positional[0] : 16;
var seconds = positional.Length > 1 ? positional[1] : 30;
var reset = args.SkipWhile(it => it != "--reset").Skip(1).FirstOrDefault() ?? "drop-objects";
if(!resets.Contains(reset)) throw new ArgumentException($"--reset is one of {string.Join(", ", resets)}, not {reset}.");

var master = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                         ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;")
             { Pooling = false, CommandTimeout = 300 };

string[] tablesInCreationOrder =
[
   "DatabaseProcessLockHolder", "EndpointCatalog", "Store", "TaggregateLock", "TypeIds", "TypeStrings", "TypeNames", "Tevent",
   "TestingContainer_InboxTessages", "TestingContainer_InboxDeliveryStreamAdmissions", "TestingContainer_OutboxTessages",
   "TestingContainer_OutboxTessageDispatching", "TestingContainer_OutboxDeliveryStreamCounters", "TestingContainer_Peers",
   "TestingContainer_PeerHandledTessageTypes"
];

var resetSql = reset switch
{
   "drop-objects" => DropAllObjectsAndSetReadCommittedSnapshotOn,
   "delete" => DeleteFromEveryTable(),
   _ => DeleteFromEveryTable() + ReseedEveryIdentityThatGaveOutAValue
};

var resetTimes = new List<double>();
var schemaCreationTimes = new List<double>();
var uses = 0;
var tally = new Lock();

var (processorBefore, flushesBefore) = ServerCounters();
var clock = Stopwatch.StartNew();
var deadline = TimeSpan.FromSeconds(seconds);
var threads = Enumerable.Range(0, workers).Select(number => new Thread(() => Worker(number))).ToList();
threads.ForEach(it => it.Start());
threads.ForEach(it => it.Join());
var elapsed = clock.Elapsed.TotalSeconds;
var (processorAfter, flushesAfter) = ServerCounters();

Console.WriteLine(
   $"SQL Server {ServerVersion()}, --reset {reset}, {workers} workers, {elapsed:0} s: {uses / elapsed:0.0} database uses/s, "
 + $"{(processorAfter - processorBefore) / uses:0} ms of SQL Server's processor time and {(double)(flushesAfter - flushesBefore) / uses:0} log flushes a use; "
 + $"the reset's median {Median(resetTimes):0.000} s, p90 {Percentile(resetTimes, 0.9):0.000} s, max {resetTimes.Max():0.000} s; "
 + $"the schema creation's median {Median(schemaCreationTimes):0.000} s, p90 {Percentile(schemaCreationTimes, 0.9):0.000} s");
return;

void Worker(int number)
{
   var database = $"dbpool_measurement_capacity_{number}";
   ExecuteOnMaster($"""
                    IF DB_ID('{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END
                    CREATE DATABASE [{database}];
                    ALTER DATABASE [{database}] SET READ_COMMITTED_SNAPSHOT ON;
                    """);
   using(var connection = new SqlConnection(new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = database }.ConnectionString))
   {
      connection.Open();
      Execute(connection, SchemaCreation); //The first use's: a database that holds the tables, as every later reset finds it.
      while(clock.Elapsed < deadline)
      {
         var started = clock.Elapsed;
         Execute(connection, resetSql);
         var resetDone = clock.Elapsed;
         Execute(connection, SchemaCreation);
         var schemaCreated = clock.Elapsed;
         for(var row = 0; row < 5; row++) Execute(connection, $"INSERT INTO TypeIds (CurrentName) VALUES ('Type{row}')");
         lock(tally)
         {
            resetTimes.Add((resetDone - started).TotalSeconds);
            schemaCreationTimes.Add((schemaCreated - resetDone).TotalSeconds);
            uses++;
         }
      }
   }
   ExecuteOnMaster($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
}

string DeleteFromEveryTable() =>
   "SET XACT_ABORT ON; BEGIN TRANSACTION; " + string.Concat(tablesInCreationOrder.Reverse().Select(table => $"DELETE FROM {table}; ")) + "COMMIT TRANSACTION;";

void ExecuteOnMaster(string sql)
{
   using var connection = new SqlConnection(master.ConnectionString);
   connection.Open();
   Execute(connection, sql);
}

static void Execute(SqlConnection connection, string sql)
{
   using var command = connection.CreateCommand();
   command.CommandText = sql;
   command.ExecuteNonQuery();
}

(long processorMilliseconds, long logFlushes) ServerCounters()
{
   using var connection = new SqlConnection(master.ConnectionString);
   connection.Open();
   using var command = connection.CreateCommand();
   command.CommandText = """
                         SELECT (SELECT process_user_time_ms + process_kernel_time_ms FROM sys.dm_os_sys_info),
                                (SELECT cntr_value FROM sys.dm_os_performance_counters
                                 WHERE counter_name = 'Log Flushes/sec' AND instance_name = '_Total')
                         """;
   using var reader = command.ExecuteReader();
   reader.Read();
   return (reader.GetInt64(0), reader.GetInt64(1));
}

string ServerVersion()
{
   using var connection = new SqlConnection(master.ConnectionString);
   connection.Open();
   return connection.ServerVersion;
}

static double Median(List<double> values) => Percentile(values, 0.5);
static double Percentile(List<double> values, double share) => values.Order().ElementAt((int)(values.Count * share));

partial class Program
{
   ///<summary>Compze.DbPool.Service's MsSqlDropAllObjects.AndSetReadCommittedSnapshotIsolationLevel, as of 2026-12-04.</summary>
   const string DropAllObjectsAndSetReadCommittedSnapshotOn = """
      DECLARE @statements nvarchar(max)
      select @statements = COALESCE(@statements + '
      ', '') + statement
      FROM (SELECT CASE
              WHEN type = 'AF'                           THEN 'DROP AGGREGATE ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type = 'R'                            THEN 'DROP RULE ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type = 'SN'                           THEN 'DROP SYNONYM ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type = 'U'                            THEN 'DROP TABLE ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type = 'V'                            THEN 'DROP VIEW ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type IN('C', 'F', 'UQ')               THEN 'ALTER TABLE ' + QUOTENAME(object_schema_name(parent_object_id)) + '.' + QUOTENAME(object_name(parent_object_id)) + ' DROP CONSTRAINT ' + QUOTENAME(name)
              WHEN type IN('FN', 'FS', 'FT', 'IF', 'TF') THEN 'DROP FUNCTION ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type IN('P', 'PC')                    THEN 'DROP PROCEDURE ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
              WHEN type IN('TA', 'TR')                   THEN 'DROP TRIGGER ' + QUOTENAME(schema_name(schema_id)) + '.' + QUOTENAME(name)
          END statement,
          type FROM sys.objects) as dropStatements
          WHERE statement IS NOT NULL
          ORDER BY CASE WHEN type IN('F') THEN 1 WHEN type IN('C', 'TA', 'TR') THEN 2 WHEN type IN('UQ') THEN 3 ELSE 4 END
      execute sp_executesql @statements

      declare @databaseName varchar(1000)
      select @databaseName = DB_NAME()
      declare @sql nvarchar(500)
      set @sql = 'ALTER DATABASE [' + @databaseName +  '] SET READ_COMMITTED_SNAPSHOT ON'
      exec sp_executesql @sql
      """;

   ///<summary>RESEED to 0 of a table whose identity has given out a value makes its next row 1; a table whose identity never gave
   /// one out would start at 0 instead, so it is left alone.</summary>
   const string ReseedEveryIdentityThatGaveOutAValue = """

      DECLARE @reseeds nvarchar(max) = N'';
      SELECT @reseeds += N'DBCC CHECKIDENT(''' + QUOTENAME(OBJECT_SCHEMA_NAME(object_id)) + N'.' + QUOTENAME(OBJECT_NAME(object_id)) + N''', RESEED, 0) WITH NO_INFOMSGS; '
      FROM sys.identity_columns WHERE last_value IS NOT NULL AND OBJECTPROPERTY(object_id, 'IsUserTable') = 1;
      EXEC sp_executesql @reseeds;
      """;

   ///<summary>The 15 tables a pool database holds after a typical Compze test, as Compze's SQL Server schema code creates them on
   /// 2026-12-04, with an endpoint named TestingContainer: the tables of the MySQL measurements' fixture, pool-tables.sql.</summary>
   const string SchemaCreation = """
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'DatabaseProcessLockHolder')
          CREATE TABLE DatabaseProcessLockHolder
          (
              LockName nvarchar(200)  NOT NULL CONSTRAINT PK_DatabaseProcessLockHolder PRIMARY KEY CLUSTERED,
              Holder   nvarchar(1000) NOT NULL
          );
      IF NOT EXISTS (SELECT name FROM sys.tables WHERE name = 'EndpointCatalog')
          CREATE TABLE EndpointCatalog
          (
              EndpointName nvarchar(64)     NOT NULL,
              EndpointId   uniqueidentifier NOT NULL,
              CreatedUtc   datetime2        NOT NULL,
              CONSTRAINT PK_EndpointCatalog PRIMARY KEY CLUSTERED ( EndpointName ),
              CONSTRAINT IX_EndpointCatalog_Unique_EndpointId UNIQUE ( EndpointId )
          );
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'Store')
          CREATE TABLE Store
          (
              Id          nvarchar(500) NOT NULL,
              ValueTypeId int           NOT NULL,
              Created     datetime2     NOT NULL,
              Updated     datetime2     NOT NULL,
              Value       nvarchar(max) NOT NULL,
              CONSTRAINT PK_Store PRIMARY KEY CLUSTERED (Id ASC, ValueTypeId ASC) WITH (ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = OFF)
          );
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'TaggregateLock')
          CREATE TABLE TaggregateLock ( TaggregateId uniqueidentifier NOT NULL CONSTRAINT PK_TaggregateLock PRIMARY KEY CLUSTERED );
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'TypeIds')
          CREATE TABLE TypeIds
          (
              Id          int IDENTITY(1,1) NOT NULL,
              CurrentName nvarchar(max)     NOT NULL,
              CONSTRAINT PK_TypeIds PRIMARY KEY CLUSTERED (Id ASC)
          );
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'TypeStrings')
          CREATE TABLE TypeStrings
          (
              TypeString   nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
              TypeId       int           NOT NULL,
              FirstSeenUtc datetime2     NOT NULL,
              CONSTRAINT FK_TypeStrings_TypeIds FOREIGN KEY (TypeId) REFERENCES TypeIds (Id),
              INDEX IX_TypeStrings_TypeId NONCLUSTERED (TypeId)
          );
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'TypeNames')
          CREATE TABLE TypeNames
          (
              TypeId             int           NOT NULL,
              Seq                int           NOT NULL,
              FullyQualifiedName nvarchar(max) NOT NULL,
              FirstSeenUtc       datetime2     NOT NULL,
              CONSTRAINT PK_TypeNames PRIMARY KEY CLUSTERED (TypeId ASC, Seq ASC),
              CONSTRAINT FK_TypeNames_TypeIds FOREIGN KEY (TypeId) REFERENCES TypeIds (Id)
          );
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'Tevent')
      BEGIN
          CREATE TABLE Tevent
          (
              InsertionOrder     bigint IDENTITY(1,1)               NOT NULL,
              TaggregateId       uniqueidentifier                   NOT NULL,
              UtcTimeStamp       datetime2                          NOT NULL,
              TeventType         int                                NOT NULL,
              Tevent             nvarchar(max)                      NOT NULL,
              TeventId           uniqueidentifier                   NOT NULL,
              InsertedVersion    int                                NOT NULL,
              SqlInsertTimeStamp datetime2 default SYSUTCDATETIME() NOT NULL,
              ReadOrder          decimal(38,19)                     NOT NULL,
              EffectiveVersion   int                                NOT NULL,
              TargetTevent       uniqueidentifier                   NULL,
              RefactoringType    tinyint                            NULL,
              CONSTRAINT PK_Tevent PRIMARY KEY CLUSTERED (TaggregateId ASC, InsertedVersion ASC) WITH (ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = OFF),
              CONSTRAINT IX_Tevent_Unique_TeventId UNIQUE ( TeventId ),
              CONSTRAINT IX_Tevent_Unique_InsertionOrder UNIQUE ( InsertionOrder ),
              CONSTRAINT IX_Tevent_Unique_ReadOrder UNIQUE ( ReadOrder ),
              CONSTRAINT FK_Tevent_TargetTevent FOREIGN KEY ( TargetTevent ) REFERENCES Tevent (TeventId)
          )
          CREATE NONCLUSTERED INDEX IX_Tevent_ReadOrder ON Tevent (ReadOrder, EffectiveVersion) INCLUDE (TeventType, InsertionOrder)
      END
      IF NOT EXISTS(SELECT name FROM sys.tables WHERE name = 'TestingContainer_InboxTessages')
      BEGIN
          CREATE TABLE TestingContainer_InboxTessages
          (
              GeneratedId                  bigint IDENTITY(1,1) NOT NULL,
              TypeId                       int                  NOT NULL,
              TessageId                    uniqueidentifier     NOT NULL,
              SenderEndpointId             uniqueidentifier     NOT NULL,
              DeliveryStreamSequenceNumber bigint               NOT NULL,
              Status                       smallint             NOT NULL,
              Body                         nvarchar(MAX)        NOT NULL,
              ExceptionCount               int                  NOT NULL DEFAULT 0,
              ExceptionType                nvarchar(500)        NULL,
              ExceptionStackTrace          nvarchar(MAX)        NULL,
              ExceptionMessage             nvarchar(MAX)        NULL,
              FailingTimeMilliseconds      bigint               NOT NULL DEFAULT 0,
              FailedWrappedTeventTypeId    int                  NULL,
              MarkedFailedUtc              datetime2            NULL,
              CONSTRAINT PK_TestingContainer_InboxTessages PRIMARY KEY CLUSTERED ( [GeneratedId] ASC ),
              CONSTRAINT IX_TestingContainer_InboxTessages_Unique_TessageId UNIQUE ( TessageId ),
              CONSTRAINT IX_TestingContainer_InboxStreamPosition UNIQUE ( SenderEndpointId, DeliveryStreamSequenceNumber )
          )
          CREATE TABLE TestingContainer_InboxDeliveryStreamAdmissions
          (
              SenderEndpointId           uniqueidentifier NOT NULL,
              LastAdmittedSequenceNumber bigint           NOT NULL,
              CONSTRAINT PK_TestingContainer_InboxDeliveryStreamAdmissions PRIMARY KEY CLUSTERED ( SenderEndpointId )
          )
      END
      IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('TestingContainer_InboxTessages') AND name = 'IX_TestingContainer_InboxFailedMarks')
          CREATE INDEX IX_TestingContainer_InboxFailedMarks ON TestingContainer_InboxTessages (Status, MarkedFailedUtc, GeneratedId)
      IF NOT EXISTS (SELECT name FROM sys.tables WHERE name = 'TestingContainer_OutboxTessages')
      BEGIN
          CREATE TABLE TestingContainer_OutboxTessages
          (
              GeneratedId       bigint IDENTITY(1,1) NOT NULL,
              TypeId            int                  NOT NULL,
              TessageId         uniqueidentifier     NOT NULL,
              SerializedTessage nvarchar(MAX)        NOT NULL,
              CONSTRAINT PK_TestingContainer_OutboxTessages PRIMARY KEY CLUSTERED ( [GeneratedId] ASC ),
              CONSTRAINT IX_TestingContainer_OutboxTessages_Unique_TessageId UNIQUE ( TessageId )
          )
          CREATE TABLE TestingContainer_OutboxTessageDispatching
          (
              TessageId                    uniqueidentifier NOT NULL,
              EndpointId                   uniqueidentifier NOT NULL,
              DeliveryStreamSequenceNumber bigint           NOT NULL,
              IsReceived                   bit              NOT NULL,
              IsStranded                   bit              NOT NULL DEFAULT 0,
              RetryCount                   int              NOT NULL DEFAULT 0,
              LastAttemptTime              datetime2        NULL,
              FailureReason                nvarchar(MAX)    NULL,
              CONSTRAINT PK_TestingContainer_OutboxTessageDispatching PRIMARY KEY CLUSTERED( TessageId, EndpointId) WITH (ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = OFF),
              CONSTRAINT FK_TestingContainer_OutboxTessageDispatching_TessageId FOREIGN KEY ( TessageId ) REFERENCES TestingContainer_OutboxTessages (TessageId),
              CONSTRAINT IX_TestingContainer_OutboxStreamPosition UNIQUE ( EndpointId, DeliveryStreamSequenceNumber )
          )
          CREATE TABLE TestingContainer_OutboxDeliveryStreamCounters
          (
              EndpointId                 uniqueidentifier NOT NULL,
              LastAssignedSequenceNumber bigint           NOT NULL,
              CONSTRAINT PK_TestingContainer_OutboxDeliveryStreamCounters PRIMARY KEY CLUSTERED ( EndpointId )
          )
      END
      IF NOT EXISTS (SELECT name FROM sys.tables WHERE name = 'TestingContainer_Peers')
      BEGIN
          CREATE TABLE TestingContainer_Peers
          (
              EndpointId uniqueidentifier NOT NULL,
              CONSTRAINT PK_TestingContainer_Peers PRIMARY KEY CLUSTERED ( EndpointId )
          )
          CREATE TABLE TestingContainer_PeerHandledTessageTypes
          (
              EndpointId         uniqueidentifier NOT NULL,
              HandledTessageType nvarchar(MAX)    NOT NULL,
              CONSTRAINT FK_TestingContainer_PeerHandledTessageTypes_EndpointId FOREIGN KEY ( EndpointId ) REFERENCES TestingContainer_Peers (EndpointId)
          )
          CREATE INDEX IX_TestingContainer_PeerHandledTessageTypes_EndpointId ON TestingContainer_PeerHandledTessageTypes ( EndpointId )
      END
      """;
}
