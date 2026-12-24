using Compze.Abstractions;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Tests.Infrastructure.ConsumerProjects;

namespace Compze.Teventive.Specifications.TestInfrastructure;

/// <summary>
/// The build of a consumer of Compze.Teventive: its <see cref="ConsumerCompiler"/> has the analyzers of Compze.Teventive's and<br/>
/// Compze.Tessaging.Abstractions' packages.
/// </summary>
/// <remarks>
/// The consumer's code may use Compze.Teventive's types, Tessaging's tessage types and Compze.Abstractions' without imports. A<br/>
/// consumer of two assemblies compiles the first, then the second with a reference to the first, as a build compiles two projects.
/// </remarks>
static class ConsumerBuild
{
   /// <summary>
   /// The warning of a taggregate's tevent interface that no class implements, which this build leaves out: the specifications of the other<br/>
   /// warnings declare tevent interfaces with no classes, of the rule each specifies. <see cref="ConsumerProject"/> gives it, for the<br/>
   /// specifications of it and of its code fix.
   /// </summary>
   const string MissingTeventClassId = "CompzeTeventive0015";

   static readonly ConsumerCompiler Compiler =
      new(imports: """
                   using System;
                   using Compze.Abstractions;
                   using Compze.Tessaging.TessageBus;
                   using Compze.Tessaging.TessageTypes;
                   using Compze.Teventive;
                   using Compze.Teventive.Taggregates.BaseClasses;
                   using Compze.Teventive.Taggregates.Tevents;

                   """,
          assemblies: [typeof(ITevent).Assembly, typeof(TommandHandlerResult).Assembly, typeof(EntityId).Assembly, typeof(ITaggregateTevent).Assembly],
          analyzerAssemblies: [AnalyzerAssembly.FromTestOutput("Compze.Teventive.Analyzers.dll"), AnalyzerAssembly.FromTestOutput("Compze.Tessaging.Abstractions.Analyzers.dll")],
          disabledWarningIds: MissingTeventClassId);

   /// <summary>The warnings of the structure of a taggregate's tevents that <see cref="ConsumerCompiler.GetPackageWarningsAsync(string,string,bool)"/> gives.</summary>
   public static Task<IReadOnlyList<string>> GetTeventStructureWarningsAsync(string code, string? inAnotherAssembly = null, bool referenceBuiltAssembly = false) =>
      Compiler.GetPackageWarningsAsync(code, inAnotherAssembly, referenceBuiltAssembly);

   /// <summary>The messages of the warnings of the structure of a taggregate's tevents, as <see cref="ConsumerCompiler.GetPackageWarningMessagesAsync"/> gives them.</summary>
   public static Task<IReadOnlyList<string>> GetTeventStructureWarningMessagesAsync(string code) => Compiler.GetPackageWarningMessagesAsync(code);

   /// <summary>The .NET SDK's warnings that tevents break on purpose, as <see cref="ConsumerCompiler.GetSdkWarningsAsync"/> gives them.</summary>
   public static Task<IReadOnlyList<string>> GetSdkWarningsAsync(string code) => Compiler.GetSdkWarningsAsync(code);
}
