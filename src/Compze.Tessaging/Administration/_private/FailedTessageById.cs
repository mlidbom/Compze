using Compze.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

sealed class FailedTessageById(TessageId id) : Remotable.NonTransactional.Tueries.Tuery<Option<FailedTessage>>, IAdministrationTuery<Option<FailedTessage>>, IAdministrationTessage
{
   readonly FailedTessagesQuery _query = FailedTessagesQuery.WithId(id);

   async Task<Option<FailedTessage>> IAdministrationTuery<Option<FailedTessage>>.AnswerAsync(EndpointUnderAdministration endpoint) =>
      (await endpoint.Inbox.GetFailedTessagesAsync(_query).caf()).SingleOrDefault() is {} failed ? new FailedTessage(failed, endpoint.Id) : Option.None;
}

sealed class FailedTessageById<TTessage>(TessageId id) : Remotable.NonTransactional.Tueries.Tuery<Option<FailedTessage<TTessage>>>, IAdministrationTuery<Option<FailedTessage<TTessage>>>, IAdministrationTessage where TTessage : ITessage
{
   readonly FailedTessagesQuery _query = FailedTessagesQuery.WithId(id);

   async Task<Option<FailedTessage<TTessage>>> IAdministrationTuery<Option<FailedTessage<TTessage>>>.AnswerAsync(EndpointUnderAdministration endpoint)
   {
      var failed = (await endpoint.Inbox.GetFailedTessagesAsync(_query).caf()).SingleOrDefault();
      if(failed == null || !typeof(TTessage).IsAssignableFrom(InboxTessageTypes.ApplicationTessageType(failed.TypeId.Type))) return Option.None;
      return new FailedTessage<TTessage>(failed, endpoint.Id, endpoint.Deserialize<TTessage>(failed));
   }
}
