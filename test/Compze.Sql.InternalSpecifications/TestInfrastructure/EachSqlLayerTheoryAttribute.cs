using System.Runtime.CompilerServices;
using Compze.xUnitMatrix;

// ReSharper disable ExplicitCallerInfoArgument

namespace Compze.Sql.InternalSpecifications.TestInfrastructure;

///<summary>Runs a fact once for each combination that the combinations file lists: the sql layer it runs on, and the dependency injection<br/>
/// container the sql layer is registered in.</summary>
///<remarks>The file is <c>TestUsingPluggableComponentCombinations</c>, whose lines are <c>SqlLayer:Container:Transport</c>, such as<br/>
/// <c>MySql:Microsoft:NamedPipes</c>. The transport means nothing to Compze.Sql: a fact runs once for each transport the file lists.</remarks>
sealed class EachSqlLayerTheoryAttribute(
   [CallerFilePath] string? sourceFilePath = null,
   [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<SqlLayer, Container, Transport>(
      configurationFileName: "TestUsingPluggableComponentCombinations",
      sourceFilePath: sourceFilePath,
      sourceLineNumber: sourceLineNumber)
{
   //wip: the file is Compze's, which every test project of Compze's repository gets, while Compze.Sql lives there. In a repository of
   //   its own, a file of its own can list the sql layers and the containers alone.

   ///<summary>The sql layer of the combination the running fact runs on.</summary>
   internal static SqlLayer SqlLayer => CurrentDimensionValue1;

   ///<summary>The dependency injection container of the combination the running fact runs on.</summary>
   internal static Container Container => CurrentDimensionValue2;
}
