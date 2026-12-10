using Microsoft.CodeAnalysis;

namespace Compze.TypeIdentifiers.Analyzers._private;

/// <summary>A part of a type mapper this analyzer can't read, which leaves which types the mapper maps unknown: where it is, and why.</summary>
sealed class UnreadableMapping
{
   internal Location Location { get; }
   internal string Why { get; }

   internal UnreadableMapping(Location location, string why)
   {
      Location = location;
      Why = why;
   }
}
