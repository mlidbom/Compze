using Compze.DbPool.Service._private.Engines;

namespace Compze.DbPool.Service._private.Instances;

///<summary>How a database the service lends is set up: the <see cref="Schema"/> it was set up with, and its catalog as read right after, which<br/>
/// it must have again when it is returned, for the service to empty it and keep its tables. Each database has a catalog of its own: SQL<br/>
/// Server names a constraint the statements don't name differently in each database.</summary>
sealed record DatabaseSetUp(Schema Schema, DatabaseCatalog? CatalogAfterwards)
{
   ///<summary>No tables: an empty database, which the service empties again to no tables when it is returned.</summary>
   internal static readonly DatabaseSetUp None = new(Schema.None, CatalogAfterwards: null);
}
