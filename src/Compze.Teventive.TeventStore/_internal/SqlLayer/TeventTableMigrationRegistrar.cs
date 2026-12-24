using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Teventive.TeventStore._private;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.TeventStore._internal.SqlLayer;

static class TeventTableMigrationRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the <see cref="SqlLayer.TeventTableMigration"/> of the container's domain database, with the type mappings the<br/>
      /// tevents' serialization requires: called by each database engine's SQL layer of the tevent store as it registers its migrator.</summary>
      internal IComponentRegistrar TeventTableMigration() =>
         TeventStoreSerializer.RequireTeventTypeMappings(@this)
                              .Register(Singleton.For<TeventTableMigration>()
                                                 .CreatedBy((ITypeMap typeMap, ITypeIdInterner interner) => new TeventTableMigration(typeMap, interner)));
   }
}
