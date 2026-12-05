namespace Compze.DbPool._internal;

///<summary>The schema a <see cref="IDbPool"/> has a database set up with as it reserves it: the statements that create its tables, as the<br/>
/// containers that use the database declared them to the pool, each once, in the order first declared.</summary>
///<remarks>A pool sets the schema up only when the containers that use its databases leave the creation of their tables to it, as a<br/>
/// test pool's named domain databases do. Otherwise it stays <see cref="None"/>, and each container creates its tables itself.</remarks>
sealed class DatabaseSchema
{
   ///<summary>No tables: the database stays empty, for its users to create theirs.</summary>
   internal static readonly DatabaseSchema None = new([]);

   DatabaseSchema(IReadOnlyList<string> statements) => Statements = statements;

   ///<summary>The statements that create the tables, in the order they run.</summary>
   internal IReadOnlyList<string> Statements { get; }

   ///<summary>Those of <paramref name="statements"/> this schema doesn't hold, each once, in their order.</summary>
   internal IReadOnlyList<string> Lacking(IReadOnlyList<string> statements) => [..statements.Except(Statements)];

   ///<summary>This schema, followed by those of <paramref name="statements"/> it doesn't hold.</summary>
   internal DatabaseSchema With(IReadOnlyList<string> statements) => new([..Statements, ..Lacking(statements)]);
}
