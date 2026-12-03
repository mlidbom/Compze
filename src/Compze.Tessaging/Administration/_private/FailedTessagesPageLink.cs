using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>Reads one more row than the page holds to determine whether there is a continuation.</summary>
abstract class FailedTessagesPageTuery<TPage>(FailedTessagesCursor cursor) : Remotable.NonTransactional.Tueries.Tuery<TPage>, IAdministrationTuery<TPage>, IAdministrationTessage where TPage : class
{
   const int PageSize = 100;
   readonly FailedTessagesCursor _cursor = cursor;
   protected abstract Type? TessageType { get; }

   async Task<TPage> IAdministrationTuery<TPage>.AnswerAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken)
   {
      //todo: Before the administration bus carries page links between processes, serialize their mark time and inbox
      //   row ID so the receiving endpoint can restore the cursor.
      var rows = await endpoint.Inbox.GetFailedTessagesAsync(FailedTessagesQuery.Page(_cursor, PageSize + 1, TessageType), cancellationToken).caf();
      var next = rows.Count > PageSize ? FailedTessagesCursor.After(rows[PageSize - 1]) : null;
      return Page(endpoint, rows.Take(PageSize), next);
   }

   protected abstract TPage Page(EndpointUnderAdministration endpoint, IEnumerable<ITessagingSqlLayer.FailedTessage> rows, FailedTessagesCursor? next);
}

sealed class FailedTessagesPageLink(FailedTessagesCursor cursor) : FailedTessagesPageTuery<FailedTessagesPage>(cursor)
{
   protected override Type? TessageType => null;

   protected override FailedTessagesPage Page(EndpointUnderAdministration endpoint, IEnumerable<ITessagingSqlLayer.FailedTessage> rows, FailedTessagesCursor? next) =>
      new([..rows.Select(it => new FailedTessage(it, endpoint.Id))], next == null ? null : new FailedTessagesPageLink(next));
}

sealed class FailedTessagesPageLink<TTessage>(FailedTessagesCursor cursor) : FailedTessagesPageTuery<FailedTessagesPage<TTessage>>(cursor) where TTessage : ITessage
{
   protected override Type TessageType => typeof(TTessage);

   protected override FailedTessagesPage<TTessage> Page(EndpointUnderAdministration endpoint, IEnumerable<ITessagingSqlLayer.FailedTessage> rows, FailedTessagesCursor? next) =>
      new([..rows.Select(it => new FailedTessage<TTessage>(it, endpoint.Id, endpoint.Deserialize<TTessage>(it)))], next == null ? null : new FailedTessagesPageLink<TTessage>(next));
}
