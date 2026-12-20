using System.Data.Common;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;
using Inbox = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>How every engine's SQL layer stores and reads back what it stores of an endpoint's at-least-once tommands, in the columns<br/>
/// that store it: the same columns, and the same reading, on every engine.</summary>
static class StoredTommandExecution
{
   ///<summary>The columns a read of <see cref="EndpointTableSet.TommandRunnerOwnership"/> selects, in the order<br/>
   /// <see cref="ReadRunnerOwnership"/> reads them.</summary>
   internal const string RunnerOwnershipColumns = $"{Runner.StoreId}, {Runner.LockDomainId}, {Runner.Generation}, {Runner.Location}, {Runner.MachineId}";

   ///<summary>The columns of a tommand's inbox row that store its <see cref="AttemptState"/>, in the order <see cref="ReadAttempt"/> reads<br/>
   /// them. Five of them are the inbox's own, which every tessage's failed handling writes: the count of failures, the failing duration and<br/>
   /// the last exception.</summary>
   internal const string AttemptColumns = $"{Inbox.AttemptNumber}, {Inbox.AttemptGeneration}, {Inbox.AttemptPhase}, {Inbox.ExceptionCount}, {Inbox.FailingDurationMilliseconds}, " +
                                          $"{Inbox.RetryDueUtc}, {Inbox.LastFailureUtc}, {Inbox.LastFailureWasTimeout}, {Inbox.ExceptionType}, {Inbox.ExceptionMessage}, {Inbox.ExceptionStackTrace}";

   ///<summary>The assignments of an <c>UPDATE</c> of a tommand's inbox row that store its <see cref="AttemptState"/>, each from the<br/>
   /// parameter named as its column.</summary>
   internal const string AttemptAssignments = $"{Inbox.AttemptNumber} = @{Inbox.AttemptNumber}, {Inbox.AttemptGeneration} = @{Inbox.AttemptGeneration}, " +
                                              $"{Inbox.AttemptPhase} = @{Inbox.AttemptPhase}, {Inbox.ExceptionCount} = @{Inbox.ExceptionCount}, " +
                                              $"{Inbox.FailingDurationMilliseconds} = @{Inbox.FailingDurationMilliseconds}, {Inbox.RetryDueUtc} = @{Inbox.RetryDueUtc}, " +
                                              $"{Inbox.LastFailureUtc} = @{Inbox.LastFailureUtc}, {Inbox.LastFailureWasTimeout} = @{Inbox.LastFailureWasTimeout}, " +
                                              $"{Inbox.ExceptionType} = @{Inbox.ExceptionType}, {Inbox.ExceptionMessage} = @{Inbox.ExceptionMessage}, " +
                                              $"{Inbox.ExceptionStackTrace} = @{Inbox.ExceptionStackTrace}";

   internal static TommandRunnerOwnershipState ReadRunnerOwnership(DbDataReader reader) =>
      new(storeId: reader.GetGuid(0),
          lockDomainId: GuidOrNull(reader, 1),
          generation: GuidOrNull(reader, 2),
          location: StringOrNull(reader, 3),
          machineId: StringOrNull(reader, 4));

   ///<summary>The tommand's attempt state, from the <see cref="AttemptColumns"/> of its inbox row: null before its first attempt began.</summary>
   internal static AttemptState? ReadAttempt(DbDataReader reader) =>
      reader.IsDBNull(0)
         ? null
         : new AttemptState(number: reader.GetInt32(0),
                            generation: reader.GetGuid(1),
                            phase: (Phase)reader.GetInt16(2),
                            failedHandlingAttempts: reader.GetInt32(3),
                            failingDuration: TimeSpan.FromMilliseconds(reader.GetInt64(4)),
                            retryDueUtc: UtcOrNull(reader, 5),
                            lastFailureUtc: UtcOrNull(reader, 6),
                            lastFailureWasTimeout: reader.GetBoolean(7),
                            exceptionType: StringOrNull(reader, 8),
                            message: StringOrNull(reader, 9),
                            stackTrace: StringOrNull(reader, 10));

   static Guid? GuidOrNull(DbDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetGuid(column);
   static string? StringOrNull(DbDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
   static DateTime? UtcOrNull(DbDataReader reader, int column) => reader.IsDBNull(column) ? null : DateTime.SpecifyKind(reader.GetDateTime(column), DateTimeKind.Utc);
}
