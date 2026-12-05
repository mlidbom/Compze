using System.Runtime.CompilerServices;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitMatrix;

namespace Compze.Threading.Specifications.IMutex_.Infrastructure;

///<summary>Runs each guarantee shared by the two public mutex APIs in both scopes.</summary>
sealed class NamedMutexMatrixAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<NamedMutexMatrixAttribute.MutexApi, MutexScope>(null, sourceFilePath, sourceLineNumber)
{
   internal enum MutexApi { IMutex, IAwaitableMutex }

   internal static MutexScope Scope => CurrentDimensionValue2;

   internal static NamedMutex Open(string name, DirectoryInfo directory, Action? onAbandonedMutex = null) =>
      CurrentDimensionValue1 switch
      {
         MutexApi.IMutex => new NamedMutex(Scope.OpenMutex(name, onAbandonedMutex)),
         MutexApi.IAwaitableMutex => new NamedMutex(Scope.OpenAwaitableMutex(name, directory, onAbandonedMutex)),
         _ => throw new ArgumentOutOfRangeException()
      };
}
