using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.MemoryImageStateStore._private.Tables;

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
   }
}
