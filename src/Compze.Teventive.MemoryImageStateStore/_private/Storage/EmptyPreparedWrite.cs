namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The prepared write of a unit of work that writes nothing to the storage: there is nothing to commit, to discard, nor to wait for.</summary>
sealed class EmptyPreparedWrite : IPreparedWrite
{
   ///<summary>The one instance: it holds nothing.</summary>
   internal static readonly EmptyPreparedWrite Instance = new();

   EmptyPreparedWrite() {}

   public void Commit() {}
   public void Discard() {}
   public void Complete() {}
}
