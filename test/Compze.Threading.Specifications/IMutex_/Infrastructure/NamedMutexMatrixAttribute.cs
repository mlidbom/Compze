using System.Runtime.CompilerServices;
using Compze.Threading.Interprocess;
using Compze.xUnitMatrix;

namespace Compze.Threading.Specifications.IMutex_.Infrastructure;

///<summary>Runs each guarantee shared by the named mutexes a consumer can open: an <see cref="IMutex"/> in either scope, and an<br/>
/// <see cref="IAwaitableMutex"/>.</summary>
sealed class NamedMutexMatrixAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<NamedMutexMatrixAttribute.NamedMutexKind>(null, sourceFilePath, sourceLineNumber)
{
   internal enum NamedMutexKind { LocalIMutex, GlobalIMutex, IAwaitableMutex }

   ///<summary>The mutex of the current kind for <paramref name="name"/>: the <see cref="IMutex"/> of that name, or the <see cref="IAwaitableMutex"/><br/>
   /// over the file of that name in <paramref name="directory"/>. Every call with the same arguments opens another instance of the same mutex.</summary>
   internal static NamedMutex Open(string name, DirectoryInfo directory, Action? onAbandonedMutex = null) =>
      CurrentDimensionValue1 switch
      {
         NamedMutexKind.LocalIMutex => new NamedMutex(IMutex.Local(name, onAbandonedMutex: onAbandonedMutex)),
         NamedMutexKind.GlobalIMutex => new NamedMutex(IMutex.Global(name, onAbandonedMutex: onAbandonedMutex)),
         NamedMutexKind.IAwaitableMutex => new NamedMutex(IAwaitableMutex.Global(new FileInfo(Path.Combine(directory.FullName, name)), onAbandonedMutex: onAbandonedMutex)),
         _ => throw new ArgumentOutOfRangeException()
      };
}
