using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.MemoryImageStateStore._private.Tables;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

static class TaggregateTablesRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the <see cref="ITaggregateTables"/> of the domain database, over its <see cref="IMemoryImageStateStoreSqlLayer"/>:<br/>
      /// called by each database's package as it registers the layer, so that whatever registers the layer can hold the tables, with or<br/>
      /// without a store composed.</summary>
      internal IComponentRegistrar TaggregateTablesOverTheSqlLayer() =>
         @this.Register(Singleton.For<ITaggregateTables>().CreatedBy((IMemoryImageStateStoreSqlLayer sqlLayer) => new TaggregateTables(sqlLayer)));

      ///<summary>Registers the <see cref="TaggregateTablesMigration"/> of the domain database's tables, over its<br/>
      /// <see cref="IMemoryImageStateStoreSqlLayer"/>, with the type mappings its snapshots require: called by each database's package as it<br/>
      /// registers the layer, and its migrator of the database's serialized data over it.</summary>
      internal IComponentRegistrar TaggregateTablesMigrationOverTheSqlLayer() =>
         @this.RequireMappedTypesFromAssemblyContaining<EntityId>()
              .Register(Singleton.For<TaggregateTablesMigration>()
                                 .CreatedBy((IMemoryImageStateStoreSqlLayer sqlLayer, ITypeMap typeMap) => new TaggregateTablesMigration(sqlLayer, typeMap)));
   }
}
