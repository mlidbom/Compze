using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>One call to an endpoint from outside every endpoint, by a <see cref="TypermediaClient"/> of its own.</summary>
sealed class ExternalCall : IAsyncDisposable
{
   readonly TypermediaClient _client;

   ExternalCall(TypermediaClient client, Func<IRemotableTypermediaNavigator, Task> call)
   {
      _client = client;
      Outcome = call(client.Navigator);
   }

   internal Task Outcome { get; }

   internal static async Task<ExternalCall> StartAsync(BestEffortEndpoint endpoint, Func<IRemotableTypermediaNavigator, Task> call) =>
      new(await MatrixTypermediaClient.ConnectToAsync(endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings()), call);

   public async ValueTask DisposeAsync()
   {
      await Outcome.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      await _client.DisposeAsync();
   }
}
