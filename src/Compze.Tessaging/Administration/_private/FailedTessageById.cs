using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

sealed class FailedTessageById : Remotable.NonTransactional.Tueries.Tuery<Option<FailedTessage>>, IAdministrationTuery<Option<FailedTessage>>, IAdministrationTessage
{
   public TessageId Id { get; }

   internal FailedTessageById(TessageId id)
   {
      Argument.NotNull(id);
      Id = id;
   }

   async Task<Option<FailedTessage>> IAdministrationTuery<Option<FailedTessage>>.AnswerAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken) =>
      (await endpoint.Inbox.GetFailedTessagesAsync(FailedTessagesQuery.WithId(Id), cancellationToken).caf()).SingleOrDefault() is {} failed ? new FailedTessage(failed, endpoint.Id) : Option.None;
}

sealed class FailedTessageById<TTessage> : Remotable.NonTransactional.Tueries.Tuery<Option<FailedTessage<TTessage>>>, IAdministrationTuery<Option<FailedTessage<TTessage>>>, IAdministrationTessage where TTessage : ITessage
{
   public TessageId Id { get; }

   internal FailedTessageById(TessageId id)
   {
      Argument.NotNull(id);
      Id = id;
   }

   async Task<Option<FailedTessage<TTessage>>> IAdministrationTuery<Option<FailedTessage<TTessage>>>.AnswerAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken)
   {
      var failed = (await endpoint.Inbox.GetFailedTessagesAsync(FailedTessagesQuery.WithId(Id), cancellationToken).caf()).SingleOrDefault();
      if(failed == null || !typeof(TTessage).IsAssignableFrom(failed.ApplicationType)) return Option.None;
      return new FailedTessage<TTessage>(failed, endpoint.Id, endpoint.Deserialize<TTessage>(failed));
   }
}
