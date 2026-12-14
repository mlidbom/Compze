namespace Compze.Internals.SystemBX.IOBX;

public interface IBinaryFile : IDisposable
{
   byte[] ReadAllBytes();
   void WriteAllBytes(byte[] bytes);
   void Delete();
}
