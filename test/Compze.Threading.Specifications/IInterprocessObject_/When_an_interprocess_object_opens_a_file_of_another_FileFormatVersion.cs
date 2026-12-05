using System.Buffers.Binary;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IInterprocessObject_;

///<summary>A file that begins with another <see cref="IInterprocessObject.FileFormatVersion"/>, negated, as a version of Compze.Threading.Interprocess<br/>
/// that keeps its files in another format writes it.</summary>
public abstract class When_an_interprocess_object_opens_a_file_of_another_FileFormatVersion : UniversalTestBase
{
   const int MaxBytes = 4096;
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   readonly IInterprocessObject<SharedObject> _instance;
   readonly string _whyItCannotBeRead;

   protected When_an_interprocess_object_opens_a_file_of_another_FileFormatVersion(int fileFormatVersion)
   {
      var file = new FileInfo(Path.Combine(_directory.FullName, "shared.mmf"));
      var bytes = new byte[2 * sizeof(int) + MaxBytes];
      BinaryPrimitives.WriteInt32LittleEndian(bytes, -fileFormatVersion);
      File.WriteAllBytes(file.FullName, bytes);
      _instance = IInterprocessObject.NewGlobal(file, new SharedObjectSerializer(), () => new SharedObject(), MaxBytes);
      _whyItCannotBeRead = Invoking(() => _instance.Read(it => it.Name)).Must().Throw<InterprocessObjectDeserializationException>().Which.InnerException!.Message;
   }

   protected override void DisposeInternal()
   {
      _instance.Dispose();
      _directory.Delete(recursive: true);
   }

   public class of_a_later_version : When_an_interprocess_object_opens_a_file_of_another_FileFormatVersion
   {
      public of_a_later_version() : base(IInterprocessObject.FileFormatVersion + 1) {}

      [XF] public void the_read_failure_says_a_later_version_wrote_it() => _whyItCannotBeRead.Must().Contain("a later version");
      [XF] public void the_read_failure_names_the_files_format_version() => _whyItCannotBeRead.Must().Contain($"format version {IInterprocessObject.FileFormatVersion + 1}");
      [XF] public void the_read_failure_names_this_versions_FileFormatVersion() => _whyItCannotBeRead.Must().Contain($"format version {IInterprocessObject.FileFormatVersion},");
   }

   public class of_an_earlier_version : When_an_interprocess_object_opens_a_file_of_another_FileFormatVersion
   {
      public of_an_earlier_version() : base(IInterprocessObject.FileFormatVersion - 1) {}

      [XF] public void the_read_failure_says_an_earlier_version_wrote_it() => _whyItCannotBeRead.Must().Contain("an earlier version");
      [XF] public void the_read_failure_names_the_files_format_version() => _whyItCannotBeRead.Must().Contain($"format version {IInterprocessObject.FileFormatVersion - 1}");
   }
}
