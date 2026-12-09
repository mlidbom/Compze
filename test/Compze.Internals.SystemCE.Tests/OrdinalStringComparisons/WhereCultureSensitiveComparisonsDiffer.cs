using System.Globalization;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

///<summary>What a culture-sensitive comparison compares differently than an ordinal one does,<br/>
/// for the specifications to show that the helpers compare ordinally: char by char, by no culture's rules.</summary>
static class WhereCultureSensitiveComparisonsDiffer
{
   ///<summary>The soft hyphen, U+00AD, which marks where a word may be hyphenated:<br/>
   /// a culture-sensitive comparison ignores it, and an ordinal one compares it as any other char.</summary>
   internal const char SoftHyphen = (char)0x00AD;

   ///<summary>The result of <paramref name="comparison"/>, run with the Turkish culture as the current culture.<br/>
   /// In Turkish, the uppercase of i is I with a dot above, and I is the uppercase of the dotless i,<br/>
   /// so a culture-sensitive comparison that ignores case finds "file" and "FILE" unequal there.</summary>
   internal static bool InTheTurkishCulture(Func<bool> comparison)
   {
      var originalCulture = CultureInfo.CurrentCulture;
      CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
      try
      {
         return comparison();
      }
      finally
      {
         CultureInfo.CurrentCulture = originalCulture;
      }
   }
}
