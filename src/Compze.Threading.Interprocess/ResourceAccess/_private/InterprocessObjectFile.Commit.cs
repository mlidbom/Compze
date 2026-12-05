namespace Compze.Threading.Interprocess.ResourceAccess._private;

sealed partial class InterprocessObjectFile
{
   ///<summary>Which of the file's two slots holds the committed value, and how many bytes of the slot the value takes. The header stores it as one<br/>
   /// 8-byte <see cref="Word"/>, so that one store commits a value.</summary>
   readonly struct Commit
   {
      internal Commit(int slot, int length)
      {
         Slot = slot;
         Length = length;
      }

      internal static Commit FromWord(long word) => new(slot: (int)(word >> 32), length: (int)(uint)word);

      internal int Slot { get; }
      internal int Length { get; }

      ///<summary>The slot in the high 32 bits, the length in the low 32 bits.</summary>
      internal long Word => (long)Slot << 32 | (uint)Length;

      ///<summary>The slot that doesn't hold the committed value, which the next value is written into.</summary>
      internal int OtherSlot => Slot == 0 ? 1 : 0;

      internal bool FitsAFileWhoseSlotsHold(int slotCapacity) => Slot is 0 or 1 && Length >= 0 && Length <= slotCapacity;

      public override string ToString() => $"{Length} bytes in slot {Slot}";
   }
}
