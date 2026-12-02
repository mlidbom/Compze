using Compze.Contracts;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>Selects a page of an inbox's failed rows, or the one failed row identified by its tessage ID.</summary>
sealed class FailedTessagesQuery
{
   internal static FailedTessagesQuery Page(FailedTessagesCursor cursor, int pageSize, Type? tessageType = null) =>
      new(cursor, pageSize, tessageType, null);

   internal static FailedTessagesQuery WithId(TessageId id)
   {
      Argument.NotNull(id);
      return new(FailedTessagesCursor.First, 1, null, id);
   }

   FailedTessagesQuery(FailedTessagesCursor cursor, int pageSize, Type? tessageType, TessageId? id)
   {
      Cursor = cursor;
      PageSize = pageSize;
      TessageType = tessageType;
      Id = id;
   }

   internal FailedTessagesCursor Cursor { get; }
   internal int PageSize { get; }
   internal Type? TessageType { get; }
   internal TessageId? Id { get; }
   internal string SqlCondition => Id == null ? Cursor.SqlCondition : $"AND {Tessage.TessageId} = @{Tessage.TessageId}";
}
