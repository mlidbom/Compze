using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Sql.Common._internal;

///<summary>Where a <see cref="DatabaseServerConnectionPool{TConnection,TCommand}"/> gets its database's connection string the first time it<br/>
/// needs it: a string it was configured with, or a test database pool's reservation, as its <see cref="Origin"/> says. A synchronous open<br/>
/// gets it synchronously, and an asynchronous open awaits it, so that a reservation made across the network holds no thread of the opener's.</summary>
sealed class ConnectionStringSource
{
   readonly Func<string> _get;
   readonly Func<CancellationToken, Task<string>> _getAsync;

   ConnectionStringSource(Func<string> get, Func<CancellationToken, Task<string>> getAsync, ServerDatabaseOrigin origin)
   {
      _get = get;
      _getAsync = getAsync;
      Origin = origin;
   }

   ///<summary>A source of a string the application configured, which it makes without waiting on anything: an asynchronous open gets it<br/>
   /// synchronously.</summary>
   internal static ConnectionStringSource Configured(Func<string> get) => new(get, _ => Task.FromResult(get()), ServerDatabaseOrigin.ApplicationConfiguration);

   ///<summary>A source whose string may take waiting for, such as a test database pool's reservation: an asynchronous open awaits<br/>
   /// <paramref name="getAsync"/>.</summary>
   internal static ConnectionStringSource Awaitable(Func<string> get, Func<CancellationToken, Task<string>> getAsync, ServerDatabaseOrigin origin) => new(get, getAsync, origin);

   ///<summary>Where the database comes from.</summary>
   internal ServerDatabaseOrigin Origin { get; }

   ///<summary>The source of the string <paramref name="derive"/> makes of this source's, got the way this source's is, of a database of the same origin.</summary>
   internal ConnectionStringSource Derived(Func<string, string> derive) => new(() => derive(_get()), async cancellationToken => derive(await _getAsync(cancellationToken).caf()), Origin);

   internal string Get() => _get();

   internal Task<string> GetAsync(CancellationToken cancellationToken) => _getAsync(cancellationToken);
}
