using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure.ConsumerProjects;

namespace Compze.Tessaging.Abstractions.Specifications.TestInfrastructure;

/// <summary>
/// The build of a consumer of Compze.Tessaging.Abstractions alone, as a csproj that declares only a tapi's types is: its<br/>
/// <see cref="ConsumerCompiler"/> has the analyzers of that package. The consumer's code may use the package's types without imports.
/// </summary>
static class ConsumerBuild
{
   static readonly ConsumerCompiler Compiler =
      new(imports: """
                   using System;
                   using Compze.Abstractions;
                   using Compze.Tessaging.TessageBus;
                   using Compze.Tessaging.TessageTypes;

                   """,
          assemblies: [typeof(ITevent).Assembly, typeof(EntityId).Assembly],
          analyzerAssemblies: [AnalyzerAssembly.FromTestOutput("Compze.Tessaging.Abstractions.Analyzers.dll")]);

   /// <summary>The warnings of the nesting of a tevent hierarchy that <see cref="ConsumerCompiler.GetPackageWarningsAsync(string,string,bool)"/> gives.</summary>
   public static Task<IReadOnlyList<string>> GetTeventNestingWarningsAsync(string code) => Compiler.GetPackageWarningsAsync(code);

   /// <summary>The .NET SDK's warnings that tevents break on purpose, as <see cref="ConsumerCompiler.GetSdkWarningsAsync"/> gives them.</summary>
   public static Task<IReadOnlyList<string>> GetSdkWarningsAsync(string code) => Compiler.GetSdkWarningsAsync(code);
}
