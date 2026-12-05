using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.SqlLayer;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._internal.SqlLayer;

static class EndpointTableNumberingRegistrar
{
   ///<summary>Has the endpoint's tables named by the number <paramref name="numberOf"/> gives it (<see cref="EndpointTableNumbering"/>),<br/>
   /// when the container's domain database is a <typeparamref name="TPooledDatabase"/>, which only a test database pool registers. Call it<br/>
   /// after declaring the domain database.</summary>
   ///<remarks>Generic, since Compze.Tessaging references no SQL: each provider names its pooled database's type.</remarks>
   internal static IComponentRegistrar NumberEndpointTablesWhenPooled<TPooledDatabase>(this IComponentRegistrar registrar, Func<TPooledDatabase, EndpointId, int?> numberOf)
      where TPooledDatabase : class =>
      registrar.IsRegistered<TPooledDatabase>()
         ? registrar.Register(Singleton.For<EndpointTableNumbering>().CreatedBy((TPooledDatabase database) => new EndpointTableNumbering(endpoint => numberOf(database, endpoint))))
         : registrar;
}
