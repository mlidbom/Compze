using System.Buffers.Binary;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IInterprocessObject_;

///<summary>Versions of Compze.Threading.Interprocess before 0.17 kept an interprocess object's file as the length of its content, then the content, and<br/>
/// locked it by a mutex named after the name they were given: a process of such a version and one of this version would each hold a lock of its own<br/>
/// over one file. Version 0.17 began the file with its format, -2, then kept a single value, which it replaced by renaming a new file over the old one.<br/>
/// No earlier version can run here beside this one, so these specifications write and read the file as the earlier versions do.</summary>
public class When_an_interprocess_object_and_an_earlier_version_open_one_file : UniversalTestBase
{
   const int MaxBytes = 4096;
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   readonly List<IDisposable> _instances = [];

   protected override void DisposeInternal()
   {
      _instances.ForEach(it => it.Dispose());
      _directory.Delete(recursive: true);
   }

   FileInfo TheFile => new(Path.Combine(_directory.FullName, "shared.mmf"));

   IInterprocessObject<SharedObject> AnInstance()
   {
      var opened = IInterprocessObject.NewGlobal(TheFile, new SharedObjectSerializer(), () => new SharedObject(), MaxBytes);
      _instances.Add(opened);
      return opened;
   }

   public class and_the_earlier_version_wrote_it : When_an_interprocess_object_and_an_earlier_version_open_one_file
   {
      readonly byte[] _bytesTheEarlierVersionWrote = new byte[sizeof(int) + MaxBytes];
      readonly IInterprocessObject<SharedObject> _instance;

      public and_the_earlier_version_wrote_it()
      {
         var content = new SharedObjectSerializer().Serialize(new SharedObject { Name = "Of the earlier version" });
         BinaryPrimitives.WriteInt32LittleEndian(_bytesTheEarlierVersionWrote, content.Length);
         content.CopyTo(_bytesTheEarlierVersionWrote, sizeof(int));
         File.WriteAllBytes(TheFile.FullName, _bytesTheEarlierVersionWrote);
         _instance = AnInstance();
      }

      [XF] public void reading_it_throws_an_InterprocessObjectDeserializationException_that_says_an_earlier_version_may_have_written_it() =>
         Invoking(() => _instance.Read(it => it.Name)).Must().Throw<InterprocessObjectDeserializationException>().Which.InnerException!.Message.Must().Contain("an earlier version");

      public class and_an_instance_fails_to_update_it_as_it_cannot_read_it : and_the_earlier_version_wrote_it
      {
         public and_an_instance_fails_to_update_it_as_it_cannot_read_it() =>
            Invoking(() => _instance.Update(it => it.Name = "Of this version")).Must().Throw<InterprocessObjectDeserializationException>();

         [XF] public void the_file_still_holds_what_the_earlier_version_wrote() => File.ReadAllBytes(TheFile.FullName).Must().SequenceEqual(_bytesTheEarlierVersionWrote);
      }
   }

   public class and_version_0_17_wrote_it : When_an_interprocess_object_and_an_earlier_version_open_one_file
   {
      const int FormatOfVersion0_17 = -2;
      readonly byte[] _bytesVersion0_17Wrote = new byte[2 * sizeof(int) + MaxBytes];
      readonly IInterprocessObject<SharedObject> _instance;

      public and_version_0_17_wrote_it()
      {
         var content = new SharedObjectSerializer().Serialize(new SharedObject { Name = "Of version 0.17" });
         BinaryPrimitives.WriteInt32LittleEndian(_bytesVersion0_17Wrote, FormatOfVersion0_17);
         BinaryPrimitives.WriteInt32LittleEndian(_bytesVersion0_17Wrote.AsSpan(sizeof(int)), content.Length);
         content.CopyTo(_bytesVersion0_17Wrote, 2 * sizeof(int));
         File.WriteAllBytes(TheFile.FullName, _bytesVersion0_17Wrote);
         _instance = AnInstance();
      }

      [XF] public void reading_it_throws_an_InterprocessObjectDeserializationException_that_says_an_earlier_version_wrote_it() =>
         Invoking(() => _instance.Read(it => it.Name)).Must().Throw<InterprocessObjectDeserializationException>().Which.InnerException!.Message.Must().Contain("an earlier version");

      public class and_an_instance_that_cannot_read_it_replaces_it : and_version_0_17_wrote_it
      {
         readonly string? _keptIn;

         public and_an_instance_that_cannot_read_it_replaces_it()
         {
            Invoking(() => _instance.Read(it => it.Name)).Must().Throw<InterprocessObjectDeserializationException>();
            _keptIn = _instance.ReplaceIfUnreadable(new SharedObject { Name = "Of this version" });
         }

         [XF] public void the_file_it_kept_holds_what_version_0_17_wrote() => File.ReadAllBytes(_keptIn!).Must().SequenceEqual(_bytesVersion0_17Wrote);
         [XF] public void the_replacing_instance_reads_the_replacement() => _instance.Read(it => it.Name).Must().Be("Of this version");
         [XF] public void another_instance_reads_the_replacement() => AnInstance().Read(it => it.Name).Must().Be("Of this version");
      }
   }

   public class and_this_version_wrote_it : When_an_interprocess_object_and_an_earlier_version_open_one_file
   {
      public and_this_version_wrote_it() => AnInstance().Update(it => it.Name = "Of this version");

      [XF] public void an_earlier_version_reads_the_length_of_its_content_as_negative_which_it_refuses() =>
         BinaryPrimitives.ReadInt32LittleEndian(FileInUse.ReadAllBytes(TheFile.FullName)).Must().BeLessThan(0);

      [XF] public void the_file_begins_with_its_FileFormatVersion_negated() =>
         BinaryPrimitives.ReadInt32LittleEndian(FileInUse.ReadAllBytes(TheFile.FullName)).Must().Be(-IInterprocessObject.FileFormatVersion);
   }
}
