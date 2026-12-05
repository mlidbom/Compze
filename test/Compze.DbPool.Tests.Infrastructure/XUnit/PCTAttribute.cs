using System.Runtime.CompilerServices;
using Compze.DbPool.Tests.Infrastructure.Matrix;
using Compze.xUnitMatrix;

// ReSharper disable ExplicitCallerInfoArgument

namespace Compze.DbPool.Tests.Infrastructure.XUnit;

///<summary>Pluggable Component Theory: runs a specification once on each <see cref="Matrix.SqlLayer"/> that the file<br/>
/// <see cref="ConfigurationFileName"/> in the test assembly's output folder lists, with the layer in its display name. The specification<br/>
/// reads the layer it runs on from <see cref="TestEnv.SqlLayer"/>.</summary>
public sealed class PCTAttribute(
   [CallerFilePath] string? sourceFilePath = null,
   [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<SqlLayer>(
      configurationFileName: ConfigurationFileName,
      sourceFilePath: sourceFilePath,
      sourceLineNumber: sourceLineNumber)
{
   ///<summary>The file listing the SQL layers to run on, one a line, which the build makes from <c>TestUsingSqlLayers.example</c> beside<br/>
   /// this sproj and copies into the output folder of every specification sproj that references it.</summary>
   public const string ConfigurationFileName = "TestUsingSqlLayers";

   ///<summary>The SQL layer of the specification running on this async flow.</summary>
   public static SqlLayer SqlLayer => CurrentDimensionValue1;
}
