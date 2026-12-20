using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>The inbox administration of a best-effort endpoint, which has no inbox: nothing in it is marked failed.</summary>
class NoInboxAdministration : IInboxAdministration
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IInboxAdministration>().CreatedBy(() => new NoInboxAdministration()));

   public Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken) =>
      Task.FromResult<IReadOnlyList<ITessagingSqlLayer.FailedTessage>>([]);

   //Unreachable through the administration API: a retry form is taken from a tessage the endpoint listed as marked failed, and
   //is rejected by any other endpoint.
   public Task RetryAsync(TessageId tessageId, CancellationToken cancellationToken) =>
      throw new InvalidOperationException($"Tessage {tessageId} was retried on a best-effort endpoint, which has no inbox to have marked it failed.");
}
