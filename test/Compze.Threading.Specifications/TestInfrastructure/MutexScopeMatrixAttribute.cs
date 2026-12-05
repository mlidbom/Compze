using System.Runtime.CompilerServices;
using Compze.xUnitMatrix;

namespace Compze.Threading.Specifications.TestInfrastructure;

///<summary>Runs a specification for both scopes in which a consumer can open an <see cref="Compze.Threading.Interprocess.IMutex"/>.</summary>
sealed class MutexScopeMatrixAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<MutexScope>(null, sourceFilePath, sourceLineNumber)
{
   internal static MutexScope Current => CurrentDimensionValue1;
}
