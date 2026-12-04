namespace Compze.Threading.Interprocess;

public partial interface IMutex
{
   ///<summary>The lock scopes a thread has taken on one <see cref="IMutex"/>. They can share a disposer because every disposal<br/>
   /// releases one level. A failed restoration retires these scopes together. Fresh acquisitions get their own <see cref="Ownership"/>.</summary>
   internal sealed class Ownership(Action<Ownership> releaseLevel) : ILock, IReadLock, IUpdateLock
   {
      internal int Depth { get; set; }
      internal bool LostDuringRestoration { get; set; }

      public void Dispose()
      {
         if(!LostDuringRestoration) releaseLevel(this);
      }
   }
}
