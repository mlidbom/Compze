using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging._private.SqlLayer;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer;

static class EndpointTessagesMigrationRegistrar
{
   ///<summary>Registers the <see cref="EndpointTessagesMigration"/> of the container's domain database, with the type mappings the tessages'<br/>
   /// serialization requires: called by each Tessaging provider's SQL layer as it registers its migrator of the inboxes and outboxes.<br/>
   /// <paramref name="typeIdOfAnInternedId"/> resolves an interned type id with the database's <typeparamref name="TTypeIdInterner"/>: null for<br/>
   /// one whose type the type map doesn't map.</summary>
   ///<remarks>Generic, since Compze.Tessaging doesn't reference the type id interner: each provider names it.</remarks>
   internal static IComponentRegistrar EndpointTessagesMigration<TTypeIdInterner>(this IComponentRegistrar registrar, Func<TTypeIdInterner, int, TypeId?> typeIdOfAnInternedId)
      where TTypeIdInterner : class =>
      TessagingSerializer.RequireTheTypeMappingsItNeeds(registrar)
                         .Register(Singleton.For<EndpointTessagesMigration>()
                                            .CreatedBy((ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog, EndpointTableNumbering numbering, ITypeMap typeMap, TTypeIdInterner interner)
                                                          => new EndpointTessagesMigration(catalog, numbering, typeMap, internedId => typeIdOfAnInternedId(interner, internedId))));
}
