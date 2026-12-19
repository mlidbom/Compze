using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;

namespace Compze.Internals.Sql.MySql._private;

///<summary>One feature backend's part of the schema of the database behind the endpoint's <see cref="IMySqlConnectionPool"/>:<br/>
/// the SQL that creates the backend's tables. Each backend's registration contributes its own — through<br/>
/// <see cref="MySqlSchemaContributionRegistrar.MySqlSchemaContribution"/>, as a component set member — and the<br/>
/// <see cref="MySqlSqlLayerSchemaManager"/> resolves the whole set and creates every contributed schema in a single batch<br/>
/// before the database's first use. So no composing layer ever needs to know which backends need what schemas.</summary>
sealed class MySqlSchemaContribution(string schemaCreationSql)
{
   ///<summary>The SQL that creates this feature backend's tables.</summary>
   internal string SchemaCreationSql { get; } = schemaCreationSql;
}
