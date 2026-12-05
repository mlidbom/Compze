using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;

namespace Compze.Threading.Interprocess.ResourceAccess._private;

sealed partial class InterprocessObjectFile
{
   ///<summary>The object's file, held open and mapped into this process's memory, so that reading and committing values opens no file.<br/>
   /// The file stays open, and can be deleted, while it is mapped: every process opens it with <see cref="FileShare.Delete"/>.</summary>
   ///<remarks>Its members read and write the file's memory with no lock of their own: the object's mutex serializes every access to it.</remarks>
   sealed unsafe class Mapping : IDisposable
   {
      readonly InterprocessObjectFile _objectFile;
      readonly FileStream _file;
      readonly MemoryMappedFile _memoryMappedFile;
      readonly MemoryMappedViewAccessor _view;
      readonly byte* _start;
      readonly int _slotCapacity;

      ///<summary>Opens the object's file and maps it, after growing its slots to hold the instance's maxBytes, if they hold less.</summary>
      ///<exception cref="InterprocessObjectDeserializationException">The file isn't in this version's format.</exception>
      internal static Mapping Of(InterprocessObjectFile objectFile)
      {
         var file = new FileStream(objectFile.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, bufferSize: 1);
         try
         {
            var slotCapacity = SlotCapacityOf(file, objectFile);
            if(slotCapacity < objectFile._maxBytes)
            {
               GrowTheSlots(file, slotCapacity, objectFile._maxBytes);
               slotCapacity = objectFile._maxBytes;
            }

            return new Mapping(objectFile, file, slotCapacity);
         }
         catch
         {
            file.Dispose();
            throw;
         }
      }

      Mapping(InterprocessObjectFile objectFile, FileStream file, int slotCapacity)
      {
         _objectFile = objectFile;
         _file = file;
         _slotCapacity = slotCapacity;
         var size = SizeOfAFileWhoseSlotsHold(slotCapacity);
         _memoryMappedFile = MemoryMappedFile.CreateFromFile(file, mapName: null, size, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, leaveOpen: true);
         _view = _memoryMappedFile.CreateViewAccessor(0, size, MemoryMappedFileAccess.ReadWrite);
         byte* pointer = null;
         _view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
         _start = pointer + _view.PointerOffset;
      }

      ///<summary>False once another process has deleted the mapped file, grown its slots, or replaced it with a file in another format: then the<br/>
      /// object's file must be mapped again.</summary>
      internal bool StillMapsTheObjectsFile =>
         Volatile.Read(ref Unsafe.AsRef<int>(_start + FormatOffset)) == Format
      && Volatile.Read(ref Unsafe.AsRef<int>(_start + SlotCapacityOffset)) == _slotCapacity;

      internal byte[] CommittedContent()
      {
         var commit = TheCommit;
         if(!commit.FitsAFileWhoseSlotsHold(_slotCapacity))
            throw _objectFile.InvalidContent($"The header commits {commit}, but the file's slots hold {_slotCapacity} bytes each.");
         return SlotSpan(commit.Slot)[..commit.Length].ToArray();
      }

      ///<summary>Writes <paramref name="content"/> into the slot that doesn't hold the committed value, then commits it in one 8-byte store.</summary>
      internal void WriteAndCommit(byte[] content)
      {
         var slot = TheCommit.OtherSlot;
         content.CopyTo(SlotSpan(slot));
         Interlocked.Exchange(ref CommitWord, new Commit(slot, content.Length).Word);
      }

      public void Dispose()
      {
         _view.SafeMemoryMappedViewHandle.ReleasePointer();
         _view.Dispose();
         _memoryMappedFile.Dispose();
         _file.Dispose();
      }

      Commit TheCommit => Commit.FromWord(Interlocked.Read(ref CommitWord));

      ref long CommitWord => ref Unsafe.AsRef<long>(_start + CommitOffset);

      Span<byte> SlotSpan(int slot) => new(_start + HeaderSize + (long)slot * _slotCapacity, _slotCapacity);

      static int SlotCapacityOf(FileStream file, InterprocessObjectFile objectFile)
      {
         if(file.Length < HeaderSize) throw objectFile.InvalidContent("The header is incomplete.");
         Span<byte> header = stackalloc byte[HeaderSize];
         file.ReadExactly(header);
         var format = BinaryPrimitives.ReadInt32LittleEndian(header[FormatOffset..]);
         if(format != Format) throw objectFile.InvalidContent(WhyThisVersionCannotReadTheFormat(format));
         var slotCapacity = BinaryPrimitives.ReadInt32LittleEndian(header[SlotCapacityOffset..]);
         if(slotCapacity < 0 || file.Length < SizeOfAFileWhoseSlotsHold(slotCapacity))
            throw objectFile.InvalidContent($"The file holds {file.Length} bytes, too few for the header and the two slots of {slotCapacity} bytes it declares.");
         return slotCapacity;
      }

      ///<summary>Makes each slot of <paramref name="file"/> hold <paramref name="newSlotCapacity"/> bytes, where it holds <paramref name="slotCapacity"/>.<br/>
      /// Slot 0 begins where it did, and slot 1 moves, so a value committed in slot 1 is first committed again in slot 0. Then the file is<br/>
      /// lengthened, and only then is the new capacity written: a process killed at any step leaves a file whose header describes it.</summary>
      ///<remarks>Every other instance maps the file again at its next access, once it reads a capacity other than the one it mapped.</remarks>
      static void GrowTheSlots(FileStream file, int slotCapacity, int newSlotCapacity)
      {
         Span<byte> commitWord = stackalloc byte[sizeof(long)];
         file.Position = CommitOffset;
         file.ReadExactly(commitWord);
         var commit = Commit.FromWord(BinaryPrimitives.ReadInt64LittleEndian(commitWord));
         if(commit.Slot == 1 && commit.FitsAFileWhoseSlotsHold(slotCapacity))
         {
            var content = new byte[commit.Length];
            file.Position = HeaderSize + (long)slotCapacity;
            file.ReadExactly(content);
            file.Position = HeaderSize;
            file.Write(content);
            BinaryPrimitives.WriteInt64LittleEndian(commitWord, new Commit(slot: 0, commit.Length).Word);
            file.Position = CommitOffset;
            file.Write(commitWord);
         }

         file.SetLength(SizeOfAFileWhoseSlotsHold(newSlotCapacity));
         Span<byte> capacity = stackalloc byte[sizeof(int)];
         BinaryPrimitives.WriteInt32LittleEndian(capacity, newSlotCapacity);
         file.Position = SlotCapacityOffset;
         file.Write(capacity);
      }
   }
}
