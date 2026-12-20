using System.Data.Common;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>How every engine's SQL layer reads back what it stores of an endpoint's at-least-once tommands, from the columns that<br/>
/// store it: the same columns, and the same reading, on every engine.</summary>
static class StoredTommandExecution
{
   ///<summary>The columns a read of <see cref="EndpointTableSet.TommandRunnerOwnership"/> selects, in the order<br/>
   /// <see cref="ReadRunnerOwnership"/> reads them.</summary>
   internal const string RunnerOwnershipColumns = $"{Runner.StoreId}, {Runner.LockDomainId}, {Runner.Generation}, {Runner.Location}, {Runner.MachineId}";

   internal static TommandRunnerOwnershipState ReadRunnerOwnership(DbDataReader reader) =>
      new(storeId: reader.GetGuid(0),
          lockDomainId: GuidOrNull(reader, 1),
          generation: GuidOrNull(reader, 2),
          location: StringOrNull(reader, 3),
          machineId: StringOrNull(reader, 4));

   static Guid? GuidOrNull(DbDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetGuid(column);
   static string? StringOrNull(DbDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
}
