namespace Compze.Tessaging._internal.SqlLayer;

///<summary>What a database engine needs written its own way in the SQL that deletes tessages, which a person executes with a client of their own choice.</summary>
///<param name="falseLiteral">How the engine writes false.</param>
///<param name="sessionSettings">The statements to execute first, so that the deletions succeed whatever settings the client connects with.</param>
sealed class DeletionSqlDialect(string falseLiteral, IReadOnlyList<string> sessionSettings)
{
   internal string FalseLiteral { get; } = falseLiteral;
   internal IReadOnlyList<string> SessionSettings { get; } = sessionSettings;
}
