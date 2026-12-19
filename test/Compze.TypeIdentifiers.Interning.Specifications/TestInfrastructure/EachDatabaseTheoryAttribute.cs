using System.Runtime.CompilerServices;
using Compze.xUnitMatrix;

// ReSharper disable ExplicitCallerInfoArgument

namespace Compze.TypeIdentifiers.Interning.Specifications.TestInfrastructure;

///<summary>Runs a fact once for each combination that the combinations file lists: the database the type-id interner keeps its tables in,<br/>
/// and the dependency injection container it is registered in.</summary>
///<remarks>The file is <c>TestUsingPluggableComponentCombinations</c>, whose lines are <c>Database:Container:Transport</c>, such as<br/>
/// <c>MySql:Microsoft:NamedPipes</c>. The transport means nothing to the interner: a fact runs once for each transport the file lists.</remarks>
public sealed class EachDatabaseTheoryAttribute(
   [CallerFilePath] string? sourceFilePath = null,
   [CallerLineNumber] int sourceLineNumber = -1)
   : MatrixTheoryAttribute<Database, Container, Transport>(
      configurationFileName: "TestUsingPluggableComponentCombinations",
      sourceFilePath: sourceFilePath,
      sourceLineNumber: sourceLineNumber)
{
   //wip: the file is Compze's, which every test project of Compze's repository gets, while the type identifiers live there. In a
   //   repository of their own, a file of their own can list the databases and the containers alone.

   ///<summary>The database of the combination the running fact runs on.</summary>
   public static Database Database => CurrentDimensionValue1;

   ///<summary>The dependency injection container of the combination the running fact runs on.</summary>
   public static Container Container => CurrentDimensionValue2;
}

///<summary>The database servers the interner keeps its tables in, as the combinations file names them.</summary>
public enum Database
{
   MsSql = 1,
   MySql = 2,
   PgSql = 3
}

///<summary>The dependency injection containers the interner is registered in, as the combinations file names them.</summary>
public enum Container
{
   Microsoft = 1,
   Autofac = 2
}

///<summary>The combinations file's third column, which means nothing to the interner.</summary>
public enum Transport
{
   // ReSharper disable UnusedMember.Global values are referenced by name when the combinations file is parsed
   NamedPipes = 1,
   Tcp = 2
   // ReSharper restore UnusedMember.Global
}
