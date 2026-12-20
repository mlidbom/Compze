using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.SqlLayer;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._internal.SqlLayer;

static class EndpointTableNumberingRegistrar
{
   ///<summary>Registers the <see cref="EndpointTableNumbering"/> of the container's domain database: the numbers <paramref name="getEndpointNumber"/><br/>
   /// gives the endpoints whose tables are named by them, when the database is a <typeparamref name="TPooledDatabase"/>, which only a test<br/>
   /// database pool registers, and none otherwise, as in production. Call it after declaring the domain database.</summary>
   ///<remarks>Generic, since Compze.Tessaging references no SQL: each provider names its pooled database's type.</remarks>
   internal static IComponentRegistrar RegisterEndpointTableNumbering<TPooledDatabase>(this IComponentRegistrar registrar, Func<TPooledDatabase, EndpointId, int?> getEndpointNumber)
      where TPooledDatabase : class =>
      registrar.Register(registrar.IsRegistered<TPooledDatabase>()
                            ? Singleton.For<EndpointTableNumbering>().CreatedBy((TPooledDatabase database) => new EndpointTableNumbering(endpoint => getEndpointNumber(database, endpoint)))
                            : Singleton.For<EndpointTableNumbering>().Instance(EndpointTableNumbering.NoNumbers));

   ///<summary>Has <paramref name="contribute"/> contribute the tables of the exactly-once endpoint the container hosts to the schema of its<br/>
   /// domain database, if it hosts one: an endpoint's builder registers its <see cref="EndpointTableSet"/> before it declares the database.<br/>
   /// A container that hosts none, such as the one an application's migration of its serialized data runs in, has no endpoint tables to<br/>
   /// create: it uses those the endpoints created.</summary>
   internal static IComponentRegistrar RegisterHostedEndpointTables(this IComponentRegistrar registrar, Action<IComponentRegistrar> contribute)
   {
      if(registrar.IsRegistered<EndpointTableSet>()) contribute(registrar);
      return registrar;
   }
}
