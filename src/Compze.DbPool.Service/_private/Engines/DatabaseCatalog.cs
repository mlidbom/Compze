namespace Compze.DbPool.Service._private.Engines;

///<summary>What a database holds besides its rows, as its catalog lists it: its tables and their columns, indexes, constraints and other<br/>
/// objects, a line each. The service reads it right after it sets a database up, and again when the database is returned: a database whose<br/>
/// catalog is the same is emptied of its rows and lent again with its tables.</summary>
sealed class DatabaseCatalog
{
   readonly IReadOnlyList<string> _lines;

   internal DatabaseCatalog(IEnumerable<string> lines) => _lines = [..lines.Order(StringComparer.Ordinal)];

   internal bool IsTheSameAs(DatabaseCatalog other) => _lines.SequenceEqual(other._lines, StringComparer.Ordinal);

   ///<summary>The lines of this catalog that <paramref name="before"/> lacks, and those of <paramref name="before"/> that this one lacks, each<br/>
   /// prefixed as added or missing.</summary>
   internal IReadOnlyList<string> ChangesSince(DatabaseCatalog before) =>
      [..Lacking(before._lines, _lines).Select(it => $"added: {it}"), ..Lacking(_lines, before._lines).Select(it => $"missing: {it}")];

   static IEnumerable<string> Lacking(IReadOnlyList<string> catalog, IReadOnlyList<string> lines) => lines.Except(catalog, StringComparer.Ordinal);
}
