using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

sealed partial class TommandRunnerLockDomain
{
   ///<summary>The OS lock on the outside work of one endpoint and store: the one process on the machine that holds it runs that work.<br/>
   /// Its file, and the description its holder writes beside it, are deleted as it is released after a clean close, or by the next<br/>
   /// open of the domain after its holder's process died.</summary>
   internal sealed class RunnerLock
   {
      readonly FileInfo _file;
      readonly IProcessLock _lock;
      IProcessLockHold? _hold;

      internal RunnerLock(FileInfo file)
      {
         _file = file;
         _lock = IProcessLock.New(file);
      }

      ///<summary>Called under the domain lock, as every take of a runner lock is.</summary>
      internal bool TryTake(string purpose, CancellationToken cancellationToken)
      {
         State.Assert(_hold == null);
         _hold = _lock.TryTake(purpose, WaitTimeout.Zero, cancellationToken);
         return _hold != null;
      }

      ///<summary>Releases the lock and leaves its files, for the next open of the domain to delete.</summary>
      internal void Release()
      {
         _hold?.Dispose();
         _hold = null;
      }

      ///<summary>Releases the lock and deletes its files.</summary>
      internal async Task ReleaseAndDeleteAsync()
      {
         try
         {
            using(await TakeTheDomainLockAsync(_file.Directory!, $"deleting the tommand runner lock {_file.Name}", CancellationToken.None).caf())
            {
               Release();
               DeleteTheFiles();
            }
         }
         finally
         {
            Release();
         }
      }

      ///<summary>Called under the domain lock, so no one can take the lock between finding it free and deleting its files.</summary>
      internal void DeleteUnlessHeld()
      {
         if(!TryTake("deleting a tommand runner lock that no one holds", CancellationToken.None)) return;
         Release();
         DeleteTheFiles();
      }

      ///<summary>The holder's description first, so that it is never left behind without its lock file, which the next open of the domain looks for.</summary>
      void DeleteTheFiles()
      {
         File.Delete($"{_file.FullName}.holder");
         _file.Delete();
      }
   }
}
