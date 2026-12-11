using System.Text.RegularExpressions;

namespace Compze.TypeIdentifiers.Specifications.TestInfrastructure;

/// <summary>What a change to a file added to it, and whether it kept every line it had, byte for byte, line breaks included.</summary>
static class LinesAdded
{
   /// <summary>A GUID as the code fix writes one, such as <c>9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11</c>.</summary>
   internal static readonly Regex AGuid = new("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", RegexOptions.CultureInvariant);

   /// <summary>
   /// The lines <paramref name="after"/> has that <paramref name="before"/> hasn't, each with its line break, where <paramref name="after"/><br/>
   /// has every line of <paramref name="before"/>, byte for byte, in the same order; null where it hasn't.
   /// </summary>
   internal static IReadOnlyList<string>? To(string before, string after)
   {
      var linesBefore = LinesOf(before);
      var added = new List<string>();
      var next = 0;
      foreach(var line in LinesOf(after))
      {
         if(next < linesBefore.Count && line == linesBefore[next]) next++;
         else added.Add(line);
      }
      return next == linesBefore.Count ? added : null;
   }

   /// <summary><paramref name="text"/> with each GUID in it written as <c>&lt;GUID&gt;</c>, so that text with new GUIDs can be compared.</summary>
   internal static string WithEachGuidAsAPlaceholder(string text) => AGuid.Replace(text, "<GUID>");

   /// <summary>The GUIDs in <paramref name="text"/>, in order.</summary>
   internal static IReadOnlyList<string> TheGuidsIn(string text) => [..AGuid.Matches(text).Select(it => it.Value)];

   /// <summary><paramref name="text"/>'s lines, each with the line break it ends with, so that a line compares equal only with its line break.</summary>
   static List<string> LinesOf(string text) => [..Regex.Split(text, "(?<=\n)").Where(it => it.Length > 0)];
}
