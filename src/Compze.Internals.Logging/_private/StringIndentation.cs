namespace Compze.Internals.Logging._private;

static class StringIndentation
{
   extension(string @this)
   {
      ///<summary>Each line of the string indented by <paramref name="depth"/> times <paramref name="indent"/>, its lines ending in<br/>
      /// <see cref="Environment.NewLine"/>, whichever line endings the string had.</summary>
      internal string IndentToDepth(string indent, int depth)
      {
         var indentation = string.Concat(Enumerable.Repeat(indent, depth));
         return string.Join(Environment.NewLine, @this.ReplaceLineEndings().Split(Environment.NewLine).Select(line => indentation + line));
      }
   }
}
