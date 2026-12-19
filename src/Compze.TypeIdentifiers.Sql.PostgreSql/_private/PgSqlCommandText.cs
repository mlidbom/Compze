using Compze.SystemBX;

namespace Compze.TypeIdentifiers.Sql.PostgreSql._private;

///<summary>The text of a PostgreSQL command, as far as telling how many statements it holds: a semicolon ends a statement, except<br/>
/// inside a string, a quoted identifier, a dollar-quoted string or a comment.</summary>
///<remarks>Why: Npgsql sends a command's statements after the first from the thread pool, so a synchronous command of more than one<br/>
/// statement waits for a free pool thread, and stalls while the pool is busy. See <see cref="CompzeNpgsqlCommand"/>.</remarks>
///<remarks>It reads PostgreSQL's lexical rules: strings in single quotes, with a doubled quote inside, and escape strings, <c>E'…'</c>,<br/>
/// whose backslash escapes the next character; identifiers in double quotes, with a doubled quote inside; dollar-quoted strings,<br/>
/// <c>$tag$…$tag$</c>, where a dollar followed by a digit is a positional parameter instead; line comments, <c>--</c>; and block<br/>
/// comments, <c>/* … */</c>, which nest. A semicolon followed by nothing but whitespace and comments ends the one statement.</remarks>
static class PgSqlCommandText
{
   ///<summary>Whether <paramref name="text"/> holds more than one statement.</summary>
   internal static bool HoldsMoreThanOneStatement(string text)
   {
      var position = 0;
      var aStatementHasEnded = false;
      while(position < text.Length)
      {
         var character = text[position];
         if(char.IsWhiteSpace(character)) position++;
         else if(IsAt(text, position, "--")) position = AfterTheLine(text, position);
         else if(IsAt(text, position, "/*")) position = AfterTheBlockComment(text, position);
         else if(aStatementHasEnded) return true;
         else if(character == ';')
         {
            aStatementHasEnded = true;
            position++;
         } else if(character == '\'') position = AfterTheQuoted(text, position, '\'', backslashEscapes: IsAnEscapeStringAt(text, position));
         else if(character == '"') position = AfterTheQuoted(text, position, '"', backslashEscapes: false);
         else if(character == '$' && TryReadDollarQuoteTagAt(text, position) is {} tag) position = AfterTheDollarQuoted(text, position, tag);
         else position++;
      }

      return false;
   }

   static bool IsAt(string text, int position, string token) => string.CompareOrdinal(text, position, token, 0, token.Length) == 0;

   static int AfterTheLine(string text, int position)
   {
      var lengthOfTheLine = text.AsSpan(position).IndexOf('\n');
      return lengthOfTheLine < 0 ? text.Length : position + lengthOfTheLine + 1;
   }

   static int AfterTheBlockComment(string text, int position)
   {
      var depth = 0;
      while(position < text.Length)
      {
         if(IsAt(text, position, "/*"))
         {
            depth++;
            position += 2;
         } else if(IsAt(text, position, "*/"))
         {
            depth--;
            position += 2;
            if(depth == 0) return position;
         } else position++;
      }

      return text.Length;
   }

   ///<summary>Whether the single quote at <paramref name="position"/> opens an escape string: one an <c>E</c> or <c>e</c> prefixes that<br/>
   /// isn't the end of an identifier.</summary>
   static bool IsAnEscapeStringAt(string text, int position) =>
      position > 0 && text[position - 1] is 'E' or 'e' && (position == 1 || !IsIdentifierCharacter(text[position - 2]));

   static int AfterTheQuoted(string text, int position, char quote, bool backslashEscapes)
   {
      position++;
      while(position < text.Length)
      {
         var character = text[position];
         if(backslashEscapes && character == '\\') position += 2;
         else if(character != quote) position++;
         else if(position + 1 < text.Length && text[position + 1] == quote) position += 2;
         else return position + 1;
      }

      return text.Length;
   }

   ///<summary>The tag of the dollar quote that opens at <paramref name="position"/>, <c>$$</c> or <c>$tag$</c>, or null where the dollar<br/>
   /// opens none: in an identifier, or before a positional parameter's number.</summary>
   static string? TryReadDollarQuoteTagAt(string text, int position)
   {
      if(position > 0 && IsIdentifierCharacter(text[position - 1])) return null;
      var end = position + 1;
      if(end < text.Length && (char.IsLetter(text[end]) || text[end] == '_'))
         while(end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
      return end < text.Length && text[end] == '$' ? text.Substring(position, end - position + 1) : null;
   }

   static int AfterTheDollarQuoted(string text, int position, string tag)
   {
      var closing = text.IndexOfOrdinal(tag, position + tag.Length);
      return closing < 0 ? text.Length : closing + tag.Length;
   }

   static bool IsIdentifierCharacter(char character) => char.IsLetterOrDigit(character) || character is '_' or '$';
}
