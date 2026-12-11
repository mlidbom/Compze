namespace DevScripts.Specifications.Scenarios;

/// <summary>What ends the lines of a text file: <c>\n</c> alone, <c>\r\n</c> alone, both, or no line break at all.</summary>
public enum LineEndings
{
   None,
   Lf,
   Crlf,
   Mixed
}
