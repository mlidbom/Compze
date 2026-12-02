using System.Reflection;

namespace Compze.Must._private.Serialization;

/// <summary>
/// Tells the fields the compiler generates to hold the values of auto-properties, which it names such as
/// <c>&lt;Name&gt;k__BackingField</c>, from the fields a class declares itself.
/// </summary>
static class FieldInfoCE
{
   const string BackingFieldNameStart = "<";
   const string BackingFieldNameEnd = ">k__BackingField";

   extension(FieldInfo @this)
   {
      /// <summary>The name of the auto-property whose value this field holds, or null when it is no auto-property's backing field.</summary>
      public string? NameOfTheAutoPropertyItBacks =>
         @this.Name.StartsWithOrdinal(BackingFieldNameStart) && @this.Name.EndsWithOrdinal(BackingFieldNameEnd)
            ? @this.Name[BackingFieldNameStart.Length..^BackingFieldNameEnd.Length]
            : null;
   }
}
