using Compze.Must;
using Compze.Internals.Sql.PostgreSql._private;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Sql.InternalSpecifications.PostgreSqlCommands;

///<summary>How many statements the text of a PostgreSQL command holds, as the check that refuses a synchronous command of more than one<br/>
/// tells: a semicolon ends a statement only outside strings, quoted identifiers, dollar-quoted strings and comments.</summary>
///<remarks>A wrong answer either way costs: one statement taken for two fails a command that runs fine, and two taken for one lets a<br/>
/// command stall while the thread pool is busy.</remarks>
public static class The_text_of_a_PostgreSQL_command
{
   static bool HoldsMoreThanOneStatement(string text) => PgSqlCommandText.HoldsMoreThanOneStatement(text);

   public static class holds_one_statement
   {
      [Fact] public static void with_no_semicolon() => HoldsMoreThanOneStatement("SELECT 1").Must().BeFalse();
      [Fact] public static void ended_by_a_semicolon() => HoldsMoreThanOneStatement("SELECT 1;").Must().BeFalse();
      [Fact] public static void ended_by_a_semicolon_then_whitespace_and_comments() => HoldsMoreThanOneStatement("SELECT 1; -- done\n /* really */ \n").Must().BeFalse();
      [Fact] public static void with_a_semicolon_in_a_string() => HoldsMoreThanOneStatement("SELECT 'a;b'").Must().BeFalse();
      [Fact] public static void with_a_semicolon_in_a_string_after_a_doubled_quote() => HoldsMoreThanOneStatement("SELECT 'it''s; fine'").Must().BeFalse();
      [Fact] public static void with_a_semicolon_in_an_escape_string_after_an_escaped_quote() => HoldsMoreThanOneStatement(@"SELECT E'it\'s; fine'").Must().BeFalse();
      [Fact] public static void with_a_semicolon_in_a_quoted_identifier() => HoldsMoreThanOneStatement("SELECT 1 AS \"a;b\"").Must().BeFalse();
      [Fact] public static void with_semicolons_in_a_dollar_quoted_string() => HoldsMoreThanOneStatement("DO $$ BEGIN PERFORM 1; PERFORM 2; END $$").Must().BeFalse();
      [Fact] public static void with_semicolons_in_a_tagged_dollar_quoted_string_that_holds_a_bare_dollar_quote() =>
         HoldsMoreThanOneStatement("DO $body$ BEGIN EXECUTE $$SELECT 1;$$; END $body$").Must().BeFalse();
      [Fact] public static void with_a_semicolon_in_a_line_comment() => HoldsMoreThanOneStatement("SELECT 1 -- ; SELECT 2\n").Must().BeFalse();
      [Fact] public static void with_semicolons_in_nested_block_comments() => HoldsMoreThanOneStatement("SELECT 1 /* ; /* ; */ ; */").Must().BeFalse();
      [Fact] public static void with_a_dollar_in_an_identifier() => HoldsMoreThanOneStatement("SELECT a$b$; ").Must().BeFalse();
   }

   public static class holds_more_than_one_statement
   {
      [Fact] public static void with_a_statement_after_a_semicolon() => HoldsMoreThanOneStatement("SELECT 1; SELECT 2").Must().BeTrue();
      [Fact] public static void with_a_statement_after_a_string_and_a_semicolon() => HoldsMoreThanOneStatement("SELECT 'a;b'; SELECT 2").Must().BeTrue();
      [Fact] public static void with_a_statement_after_a_positional_parameter_and_a_semicolon() => HoldsMoreThanOneStatement("SELECT $1; SELECT 2").Must().BeTrue();
      [Fact] public static void with_a_statement_after_a_comment_after_a_semicolon() => HoldsMoreThanOneStatement("SELECT 1; /* then */ SELECT 2").Must().BeTrue();
   }
}
