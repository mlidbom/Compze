using Compze.Internals.Sql.Common._internal;

namespace Compze.Internals.Sql.Common.Connections;

public interface IPoolableConnection : IDisposable, IAsyncDisposable
{
   void Open();
   Task OpenAsync(CancellationToken cancellationToken = default);

   ///<summary>Disposes it, ending its database session rather than giving it back to the driver's pool, as disposing it does: for a session<br/>
   /// whose state no other user of the pool may inherit, such as one that may still hold a lock: see <see cref="ConnectionSource{TConnection,TSettings}.ThrowAway"/>.</summary>
   void ThrowAwayItsSession();
}