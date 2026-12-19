using System.Runtime.CompilerServices;
using Compze.Tests.Infrastructure.Matrix;
using Compze.xUnitMatrix;

namespace Compze.UnitOfWork.Specifications.Infrastructure;

///<summary>Runs a fact once for each <see cref="DIContainer"/>.</summary>
sealed class DependencyInjectionContainerMatrixAttribute(
   [CallerFilePath] string? sourceFilePath = null,
   [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<DIContainer>(
      configurationFileName: null,
      sourceFilePath: sourceFilePath,
      sourceLineNumber: sourceLineNumber);
