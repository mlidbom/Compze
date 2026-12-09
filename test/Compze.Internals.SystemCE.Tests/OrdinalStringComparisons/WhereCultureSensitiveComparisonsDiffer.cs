using System.Globalization;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

///<summary>What a culture-sensitive comparison compares differently than an ordinal one does,<br/>
/// for the specifications to show that the helpers compare ordinally: char by char, by no culture's rules.</summary>
static class WhereCultureSensitiveComparisonsDiffer
{
   ///<summary>The soft hyphen, U+00AD, which marks where a word may be hyphenated:<br/>
   /// a culture-sensitive comparison ignores it, and an ordinal one compares it as any other char.</summary>
   internal const char SoftHyphen = (char)0x00AD;

   ///<summary>The combining acute accent, U+0301, which puts an acute accent on the letter before it:<br/>
   /// a culture-sensitive comparison takes an e followed by it as <see cref="EWithAnAcuteAccent"/>, and an ordinal one as the two chars it is.</summary>
   internal const char CombiningAcuteAccent = (char)0x0301;

   ///<summary>The letter é, U+00E9, as one char.</summary>
   internal const char EWithAnAcuteAccent = (char)0x00E9;

   ///<summary>The result of <paramref name="operation"/>, run with the Turkish culture as the current culture.<br/>
   /// In Turkish, the uppercase of i is I with a dot above, and I is the uppercase of the dotless i,<br/>
   /// so a culture-sensitive comparison that ignores case finds "file" and "FILE" unequal there,<br/>
   /// and lower-casing "FILE" by the current culture's rules gives "fıle", with a dotless i.</summary>
   internal static TResult InTheTurkishCulture<TResult>(Func<TResult> operation)
   {
      var originalCulture = CultureInfo.CurrentCulture;
      CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
      try
      {
         return operation();
      }
      finally
      {
         CultureInfo.CurrentCulture = originalCulture;
      }
   }
}
