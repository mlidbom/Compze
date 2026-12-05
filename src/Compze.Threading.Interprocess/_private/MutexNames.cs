using System.Security.Cryptography;
using System.Text;

namespace Compze.Threading.Interprocess._private;

///<summary>Names the system <see cref="Mutex"/> that is the lock of an <see cref="IAwaitableMutex"/>, after the file that is the awaitable mutex's<br/>
/// identity: equal files give one name, so one lock, and different files give different names.</summary>
///<remarks>The name is a hash of the file's full path. A mutex's name can't hold the path itself: Windows allows no backslash in it, and limits its<br/>
/// length.</remarks>
static class MutexNames
{
   internal static string OfTheFile(FileInfo file) =>
      $"Compze.AwaitableMutex.{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizedFullPathOf(file))))}";

   ///<summary>The file's full path, in which a relative spelling and one with <c>.</c> or <c>..</c> in it are one path. On Windows it is in capitals,<br/>
   /// as Windows' file systems ignore case; Unix's don't, so there the case is kept.</summary>
   static string NormalizedFullPathOf(FileInfo file) => OperatingSystem.IsWindows() ? file.FullName.ToUpperInvariant() : file.FullName;
}
