using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;

namespace Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

static class InterprocessObjectInScope
{
   internal static IInterprocessObject<T> Open<T>(MutexScope scope, string name, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault,
                                                  int maxBytes, DirectoryInfo directory) where T : class =>
      scope switch
      {
         MutexScope.Local  => IInterprocessObject.NewLocal(name, serializer, createDefault, maxBytes, directory),
         MutexScope.Global => IInterprocessObject.NewGlobal(name, serializer, createDefault, maxBytes, directory),
         _                 => throw new ArgumentOutOfRangeException(nameof(scope))
      };
}
