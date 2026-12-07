namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>One of the shares the keys of an index are split into by their hash codes, so that a load files an index many shares at once, on<br/>
/// its loading threads, rather than wait for one thread to file its largest index whole. Every key is in exactly one share.</summary>
sealed class KeyShare
{
   readonly int _number;
   readonly int _shares;

   KeyShare(int number, int shares)
   {
      _number = number;
      _shares = shares;
   }

   ///<summary>The <paramref name="shares"/> shares that split every key.</summary>
   internal static IReadOnlyList<KeyShare> Split(int shares) => [..Enumerable.Range(0, shares).Select(number => new KeyShare(number, shares))];

   ///<summary>Whether a key whose hash code is <paramref name="hashCode"/> is in this share.</summary>
   internal bool HoldsTheKeyHashedTo(int hashCode) => (uint)hashCode % (uint)_shares == (uint)_number;
}
