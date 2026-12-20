using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.TypeIdentifiers;

namespace Compze.DocumentDb._internal.SqlLayer;

static class DocumentTableMigrationRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the <see cref="SqlLayer.DocumentTableMigration"/> of the container's domain database: called by each database<br/>
      /// engine's SQL layer of the document db as it registers its migrator.</summary>
      internal IComponentRegistrar DocumentTableMigration() =>
         @this.Register(Singleton.For<DocumentTableMigration>()
                                 .CreatedBy((ITypeMap typeMap, ITypeIdInterner interner) => new DocumentTableMigration(typeMap, interner)));
   }
}
