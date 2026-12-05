using Compze.Threading.Interprocess.ResourceAccess;

namespace Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

///<summary>Reads an <see cref="IInterprocessObject{T}"/>'s file while instances hold it open. Each instance keeps the file open for reading and<br/>
/// writing until it is disposed, so a reader must share it for both, which <see cref="File.ReadAllBytes(string)"/> doesn't.</summary>
static class FileInUse
{
   internal static byte[] ReadAllBytes(string path)
   {
      using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      var bytes = new byte[file.Length];
      file.ReadExactly(bytes);
      return bytes;
   }
}
