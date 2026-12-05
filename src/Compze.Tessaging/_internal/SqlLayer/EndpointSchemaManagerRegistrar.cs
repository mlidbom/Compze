using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.SqlLayer;

namespace Compze.Tessaging._internal.SqlLayer;

static class EndpointSchemaManagerRegistrar
{
   ///<summary>Has the endpoint create its SQL layer's schema manager, a <typeparamref name="TSchemaManager"/>, as it is built, rather than as it<br/>
   /// starts: see <see cref="EndpointSchemaManager"/>. Every Tessaging provider's SQL layer registers it.</summary>
   ///<remarks>Generic, since Compze.Tessaging references no SQL: each provider names its engine's schema manager.</remarks>
   internal static IComponentRegistrar CreateTheSchemaManagerAsTheEndpointIsBuilt<TSchemaManager>(this IComponentRegistrar registrar) where TSchemaManager : class =>
      registrar.Register(Singleton.For<EndpointSchemaManager>().CreatedBy((TSchemaManager _) => new EndpointSchemaManager()));
}
