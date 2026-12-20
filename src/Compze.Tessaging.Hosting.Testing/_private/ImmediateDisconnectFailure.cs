using Compze.Threading.Tasks;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>The <see cref="ConnectionFailure"/> that breaks each connection at once: <see cref="ConnectionFailure.ImmediateDisconnect"/>.</summary>
sealed class ImmediateDisconnectFailure : ConnectionFailure
{
   ///<summary>Closes <paramref name="connection"/> without a word, which breaks it at the client's end.</summary>
   internal override async Task FailAsync(Stream connection, CancellationToken endpointStopping) => await connection.DisposeAsync().caf();
}
