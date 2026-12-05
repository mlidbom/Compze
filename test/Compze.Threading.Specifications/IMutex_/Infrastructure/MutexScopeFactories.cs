using Compze.Threading.Interprocess;
using Compze.Threading.Specifications.TestInfrastructure;

namespace Compze.Threading.Specifications.IMutex_.Infrastructure;

static class MutexScopeFactories
{
   extension(MutexScope scope)
   {
      internal IMutex OpenMutex(string name, Action? onAbandonedMutex = null) => scope switch
      {
         MutexScope.Local  => IMutex.Local(name, onAbandonedMutex: onAbandonedMutex),
         MutexScope.Global => IMutex.Global(name, onAbandonedMutex: onAbandonedMutex),
         _                 => throw new ArgumentOutOfRangeException(nameof(scope))
      };
   }
}
