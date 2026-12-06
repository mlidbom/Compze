using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation._internal;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.Advertisement;

class EndpointInformationQueryExecutor
{
   readonly IScopeFactory _scopeFactory;
   IReadOnlyDictionary<Type, Func<object, IScopeResolver, IClientInstancePresence?, object>> _queryHandlers = new Dictionary<Type, Func<object, IScopeResolver, IClientInstancePresence?, object>>();
   readonly IMonitor _monitor = IMonitor.New();

   EndpointInformationQueryExecutor(IScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

   ///<summary>Registers <paramref name="handler"/> to answer each <typeparamref name="TQuery"/>, given a scope of its own and the<br/>
   /// presence of the client instance that sent the query: null for a query this endpoint executes itself.</summary>
   internal void RegisterQueryHandler<TQuery, TResult>(Func<TQuery, IScopeResolver, IClientInstancePresence?, TResult> handler) where TQuery : ITuery<TResult> where TResult : class => _monitor.Locked(() =>
   {
      object Value(object query, IScopeResolver scopeResolver, IClientInstancePresence? sender)
      {
         var typedQuery = (TQuery)query;
         return TessageValidator.RequireResult(typedQuery, handler(typedQuery, scopeResolver, sender));
      }
      Interlocked.Exchange(ref _queryHandlers, _queryHandlers.AddToCopy(typeof(TQuery), Value));
   });

   internal object ExecuteQuery(ITuery query, IClientInstancePresence? sender)
   {
      this.Log().Debug($"Executing endpoint-discovery query {query.GetType().Name}");
      return _scopeFactory.ExecuteInIsolatedScope(scopeResolver =>
      {
         if(!_queryHandlers.TryGetValue(query.GetType(), out var handler))
            throw new InvalidOperationException($"No endpoint-discovery query handler registered for {query.GetType().FullName}");

         return handler(query, scopeResolver, sender);
      });
   }

   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
                  Singleton.For<EndpointInformationQueryExecutor>()
                           .CreatedBy((IScopeFactory scopeFactory)
                                         => new EndpointInformationQueryExecutor(scopeFactory)));
}
