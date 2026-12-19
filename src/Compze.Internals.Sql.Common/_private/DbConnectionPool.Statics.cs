using System.Runtime.CompilerServices;
using Compze.Internals.Sql.Common._internal;
using Compze.Internals.Sql.Common.Connections;

namespace Compze.Internals.Sql.Common._private;

partial class DbConnectionPool<TConnection, TCommand, TReader>
   where TConnection : IPoolableConnection, ICompzeDbConnection<TCommand, TReader>
   where TCommand : DbCommand
   where TReader : DbDataReader
{
   ///<summary>The pool of each <see cref="ConnectionSource"/>, for as long as the source is used: a source is the one of its database and<br/>
   /// settings, so the containers using it share the pool's transaction-specific connections.</summary>
   static readonly ConditionalWeakTable<ConnectionSource, DbConnectionPool<TConnection, TCommand, TReader>> OfEachSource = new();

   ///<summary>The pool of <paramref name="source"/>'s connections, each a <typeparamref name="TConnection"/> that <paramref name="newConnection"/><br/>
   /// makes, which opens through the source.</summary>
   public static IDbConnectionPool<TConnection, TCommand, TReader> Of(ConnectionSource source, Func<TConnection> newConnection) =>
      OfEachSource.GetValue(source, _ => new DbConnectionPool<TConnection, TCommand, TReader>(source, newConnection));
}
