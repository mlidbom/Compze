using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>The link to a page of the tessages an endpoint's inbox marked failed: those after a place in the inbox's table, as<br/>
/// keyset paging asks for them (see <see cref="ITessagingSqlLayer.IInboxSqlLayer.GetFailedTessagesAsync"/>).</summary>
class FailedTessagesPageLink : Remotable.NonTransactional.Tueries.Tuery<FailedTessagesPage>, IAdministrationTuery<FailedTessagesPage>, IAdministrationTessage
{
   const int PageSize = 100;

   ///<summary>The link to the first page: every place in the inbox's table is after 0.</summary>
   internal static FailedTessagesPageLink First { get; } = new(afterGeneratedId: 0);

   readonly long _afterGeneratedId;

   FailedTessagesPageLink(long afterGeneratedId) => _afterGeneratedId = afterGeneratedId;

   async Task<FailedTessagesPage> IAdministrationTuery<FailedTessagesPage>.AnswerAsync(EndpointUnderAdministration endpoint)
   {
      //One more than a page, to tell whether there is a next one.
      var failed = await endpoint.Inbox.FailedTessagesAfterAsync(_afterGeneratedId, PageSize + 1).caf();
      var page = failed.Take(PageSize).ToList();
      return new FailedTessagesPage([..page.Select(it => AsResource(it, endpoint))],
                                    next: failed.Count > PageSize ? new FailedTessagesPageLink(page[^1].GeneratedId) : null);
   }

   static FailedTessage AsResource(ITessagingSqlLayer.FailedTessage failed, EndpointUnderAdministration endpoint) =>
      new(id: failed.TessageId,
          sender: failed.SenderEndpointId,
          tessageTypeName: failed.TypeId.Type.GetFullNameCompilable(),
          body: failed.SerializedTessage,
          failedTries: failed.FailedTries,
          failingTime: failed.FailingTime,
          markedFailedUtc: failed.MarkedFailedUtc,
          lastFailure: new HandlingFailure(failed.ExceptionType, failed.ExceptionMessage, failed.ExceptionStackTrace),
          retry: new RetryFailedTessage(endpoint.Id, failed.TessageId));
}
