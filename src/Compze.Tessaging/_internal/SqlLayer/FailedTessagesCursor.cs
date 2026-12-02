using Compze.Contracts;
using Compze.Internals.SystemCE;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>A place in the inbox's failed tessages, ordered by mark time and then by admission.</summary>
sealed class FailedTessagesCursor
{
   internal static FailedTessagesCursor First { get; } = new(null, 0);

   internal static FailedTessagesCursor MarkedSince(DateTime utc)
   {
      Argument.Assert(utc.Kind == DateTimeKind.Utc);
      var storedPrecision = utc.TruncateToMicroseconds();
      return new(storedPrecision, utc == storedPrecision ? 0 : long.MaxValue);
   }

   internal static FailedTessagesCursor After(ITessagingSqlLayer.FailedTessage last) => new(last.MarkedFailedUtc, last.GeneratedId);

   FailedTessagesCursor(DateTime? markedFromUtc, long afterGeneratedId)
   {
      MarkedFromUtc = markedFromUtc;
      AfterGeneratedId = afterGeneratedId;
   }

   internal DateTime? MarkedFromUtc { get; }
   internal long AfterGeneratedId { get; }

   internal string SqlCondition => MarkedFromUtc == null ? "" :
      $"AND {Tessage.MarkedFailedUtc} >= @MarkedFromUtc AND ({Tessage.MarkedFailedUtc} > @MarkedFromUtc OR {Tessage.GeneratedId} > @AfterGeneratedId)";
}
