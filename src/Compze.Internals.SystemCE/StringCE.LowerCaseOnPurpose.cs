namespace Compze.Internals.SystemCE;

public static partial class StringCE
{
   extension(string @this)
   {
      ///<summary>The string in lower case, by the rules of the <see cref="System.Globalization.CultureInfo.InvariantCulture">invariant culture</see>,<br/>
      /// so the same whatever culture the program runs in: exactly what <see cref="string.ToLowerInvariant"/> returns.<br/>
      /// Use it where lower case is the form the string is wanted in, such as configuration keys, heading anchors and file names.<br/>
      /// Never use it to compare strings while ignoring case: compare with <see cref="EqualsOrdinalIgnoreCase"/>, <see cref="ContainsOrdinalIgnoreCase"/>,<br/>
      /// <see cref="StartsWithOrdinalIgnoreCase"/> or <see cref="EndsWithOrdinalIgnoreCase"/> instead.</summary>
      ///<remarks>The .NET analyzers' rule CA1308, "Normalize strings to uppercase", warns at each call of <see cref="string.ToLowerInvariant"/>,<br/>
      /// taking the lower-casing to be a normalization for comparing, for which a few characters don't survive the round trip through lower case.<br/>
      /// A call of this method says that the lower case is the form wanted, with no suppression of the rule at the call.</remarks>
      public string ToLowerInvariantIntentional()
      {
         //review-naming: ToLowerInvariantIntentional, compze-owner-rep's choice: "Invariant" keeps the call saying which culture, as ToLowerInvariant does.
         //   jastudio-owner-rep suggested ToLowerCaseForm, "the lower-case form of this text".
#pragma warning disable CA1308 // Normalize strings to uppercase: this method exists for the callers that want lower case as the written form, not to compare.
         return @this.ToLowerInvariant();
#pragma warning restore CA1308
      }
   }
}
