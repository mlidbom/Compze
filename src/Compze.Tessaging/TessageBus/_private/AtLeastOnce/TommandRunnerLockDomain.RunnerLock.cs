using Compze.Contracts;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

sealed partial class TommandRunnerLockDomain
{
   ///<summary>The OS lock on the outside work of one endpoint and store: the one process on the machine that holds it runs that work.<br/>
   /// Its file, and the description its holder writes beside it, are deleted by a process's first open of the domain once no one holds it.</summary>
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

      ///<summary>Releases the lock and leaves its files, for a later process's first open of the domain to delete. Takes no domain lock,<br/>
      /// so that an endpoint's stop never waits for other endpoints' starts.</summary>
      internal void Release()
      {
         _hold?.Dispose();
         _hold = null;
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
