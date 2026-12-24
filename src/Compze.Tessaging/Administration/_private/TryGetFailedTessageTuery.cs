using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

sealed class TryGetFailedTessageTuery : Remotable.NonTransactional.Tueries.Tuery<Option<FailedTessageResource>>, IAdministrationTuery<Option<FailedTessageResource>>, IAdministrationTessage
{
   public TessageId Id { get; }

   internal TryGetFailedTessageTuery(TessageId id)
   {
      Argument.NotNull(id);
      Id = id;
   }

   async Task<Option<FailedTessageResource>> IAdministrationTuery<Option<FailedTessageResource>>.ExecuteAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken) =>
      (await endpoint.Inbox.GetFailedTessagesAsync(FailedTessagesQuery.WithId(Id), cancellationToken).caf()).SingleOrDefault() is {} failed ? new FailedTessageResource(failed, endpoint.Id) : Option.None;
}

sealed class TryGetFailedTessageTuery<TTessage> : Remotable.NonTransactional.Tueries.Tuery<Option<FailedTessageResource<TTessage>>>, IAdministrationTuery<Option<FailedTessageResource<TTessage>>>, IAdministrationTessage where TTessage : ITessage
{
   public TessageId Id { get; }

   internal TryGetFailedTessageTuery(TessageId id)
   {
      Argument.NotNull(id);
      Id = id;
   }

   async Task<Option<FailedTessageResource<TTessage>>> IAdministrationTuery<Option<FailedTessageResource<TTessage>>>.ExecuteAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken)
   {
      var failed = (await endpoint.Inbox.GetFailedTessagesAsync(FailedTessagesQuery.WithId(Id), cancellationToken).caf()).SingleOrDefault();
      if(failed == null || !typeof(TTessage).IsAssignableFrom(failed.Type.ApplicationType)) return Option.None;
      return new FailedTessageResource<TTessage>(failed, endpoint.Id, endpoint.Deserialize<TTessage>(failed));
   }
}
