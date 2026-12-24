using Compze.Tessaging._private.Transport;
using Compze.Internals.Contracts;

namespace Compze.Tessaging.Typermedia._private;

sealed class RemoteTypermediaCall : IRemoteTypermediaCall
{
   RemoteCallLifetime? _call;
   internal void Initialize(RemoteCallLifetime call)
   {
      State.Assert(_call is null);
      _call = call;
   }

   RemoteCallLifetime Current => _call ?? throw new InvalidOperationException("This scope is outside a remote typermedia call.");
   public RemoteCallDeadline Deadline => Current.Budget.Deadline;
   public CancellationToken CancellationToken => Current.Token;
}
