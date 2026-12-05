namespace Compze.Tessaging._private.SqlLayer;

///<summary>The schema manager of an exactly-once endpoint's SQL layer, which creates the endpoint's tables in its domain database, as<br/>
/// Compze.Tessaging, which references no SQL, knows it: only as created. The endpoint creates it as it is built, rather than as it<br/>
/// starts: a schema manager whose database comes from a test database pool hands the endpoint's tables to the pool as it is created, and<br/>
/// the pool sets the database up with the tables of every endpoint that uses it as it reserves the database, at the first one's start.</summary>
sealed class EndpointSchemaManager;
