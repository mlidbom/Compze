using System.Data.Common;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>A unit of work stores a tessage for two receivers, is rolled back, and is attempted again. When the second attempt has written the row<br/>
/// for the second receiver in the order of the outbox's index, a numbering round reads the rows that have no number yet. The unit of work<br/>
/// then writes the row for the first, and commits.</summary>
///<remarks>On SQL Server the round's scan of the index waits at the row that it comes upon, for the commit. The rows that were rolled back have left<br/>
/// their places in the index, and the scan has passed the place of the first by then. Without them SQL Server returns to it.<br/>
/// A round that numbered the tessage for only one of its receivers could have the two get the tessages they share in opposite orders.</remarks>
///<remarks>An internal specification, since nothing public can hold a unit of work between the two rows.</remarks>
public class When_a_numbering_round_reads_the_rows_of_a_tessage_as_they_commit : UniversalTestBase
{
   static readonly EndpointId FirstReceiver = new(Guid.Parse("00000000-0000-0000-0000-000000000001"));
   static readonly EndpointId SecondReceiver = new(Guid.Parse("00000000-0000-0000-0000-000000000002"));

   readonly IDependencyInjectionContainer _rootContainer;
   readonly TestingEndpointHost _host;
   readonly Outbox.ITessageStorage _storage;
   readonly ITessagingSqlLayer.IOutboxSqlLayer _sqlLayer;
   readonly OrderedTommand _committedBefore = new();
   readonly TessageId _committedMeanwhile = TessageId.New();
   IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage> _read = [];

   public When_a_numbering_round_reads_the_rows_of_a_tessage_as_they_commit()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      _rootContainer = builder.Build();
      _host = MatrixEndpointHost.Create(_rootContainer);
      var sender = _host.RegisterEndpoint(new Sender());
      _storage = sender.ServiceLocator.Resolve<Outbox.ITessageStorage>();
      _sqlLayer = sender.ServiceLocator.Resolve<ITessagingSqlLayer.IOutboxSqlLayer>();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _storage.StartAsync();
      await _storage.SaveTessageAsync(_storage.CreateWireRepresentation(_committedBefore, _committedBefore.Id), [FirstReceiver]);

      var database = _rootContainer.RootResolver.Resolve<IDbPool>().GetDatabase(Sender.Id.ToString());
      await using var connection = await database.OpenConnectionAsync();
      await using(var rolledBack = await connection.BeginTransactionAsync())
      {
         await WriteTessageAsync(rolledBack);
         await WriteRowAsync(rolledBack, SecondReceiver);
         await WriteRowAsync(rolledBack, FirstReceiver);
         await rolledBack.RollbackAsync();
      }

      await using var unitOfWork = await connection.BeginTransactionAsync();
      await WriteTessageAsync(unitOfWork);
      await WriteRowAsync(unitOfWork, SecondReceiver);

      var read = ReadUnnumberedAsync();
      if(TestEnv.SqlLayer == SqlLayer.MsSql) await database.AwaitLockWaitersAsync(sessions: 1, TimeSpan.FromSeconds(30));
      else await read; //The other engines read what had committed when the read began.

      await WriteRowAsync(unitOfWork, FirstReceiver);
      await unitOfWork.CommitAsync();
      _read = await read;
   }

   Task<IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage>> ReadUnnumberedAsync() => _sqlLayer.GetUnnumberedTessagesUpToAsync(bound: long.MaxValue, maxCount: 10, CancellationToken.None);

   Task WriteTessageAsync(DbTransaction unitOfWork) => ExecuteAsync(unitOfWork, $"""
                                                                                  INSERT INTO E1_OutboxTessages (TypeId, TessageId, SerializedTessage)
                                                                                      SELECT TypeId, '{_committedMeanwhile.Value}', SerializedTessage
                                                                                      FROM E1_OutboxTessages
                                                                                      WHERE TessageId = '{_committedBefore.Id.Value}'
                                                                                  """);

   Task WriteRowAsync(DbTransaction unitOfWork, EndpointId receiver) => ExecuteAsync(unitOfWork, $"""
                                                                                                   INSERT INTO E1_OutboxTessageDispatching (TessageId, EndpointId, IsReceived, IsStranded)
                                                                                                       SELECT '{_committedMeanwhile.Value}', '{receiver.Value}', IsReceived, IsStranded
                                                                                                       FROM E1_OutboxTessageDispatching
                                                                                                       WHERE TessageId = '{_committedBefore.Id.Value}'
                                                                                                   """);

   static async Task ExecuteAsync(DbTransaction unitOfWork, string sql)
   {
      await using var command = unitOfWork.Connection!.CreateCommand();
      command.Transaction = unitOfWork;
      (await command.SetCommandText(sql).ExecuteNonQueryAsync()).Must().Be(1);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public void it_reads_the_tessages_rows_for_both_receivers_or_for_neither() =>
      _read.Where(it => it.TessageId == _committedMeanwhile).Select(it => it.ReceiverId).Must().SequenceEqual(TestEnv.SqlLayer == SqlLayer.MsSql ? [FirstReceiver, SecondReceiver] : []);

   [PCT] public void it_reads_the_tessage_that_had_committed_before() => _read.Count(it => it.TessageId == _committedBefore.Id).Must().Be(1);

   class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderReadAsItCommits";
      public static EndpointId Id { get; } = new(Guid.Parse("c7a2f9d4-6e13-4b85-9c0a-3d8f5b1e7264"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }
}
