using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Tests.Infrastructure.ConsumerProjects;

namespace Compze.Teventive.Specifications.TestInfrastructure;

/// <summary>
/// The <see cref="ConsumerProject"/>s of these specifications: projects of a consumer of Compze.Teventive, their files of tevent<br/>
/// interfaces and tevent classes in the folder <c>Tevents</c>, compiled with the analyzers that Compze.Teventive's and<br/>
/// Compze.Tessaging.Abstractions' packages give its compiler, and fixed with the code fix Compze.Teventive's package gives its IDE.<br/>
/// Each file has the usings it needs written in it.
/// </summary>
static class TeventiveConsumerProjects
{
   static readonly ReferencedPackages CompzeTeventiveAndTessagingAbstractions =
      new([typeof(ITevent).Assembly, typeof(EntityId).Assembly, typeof(ITaggregateTevent).Assembly],
          analyzerAssemblies: [AnalyzerAssembly.BesideTheSpecifications("Compze.Teventive.Analyzers.dll"),
                               AnalyzerAssembly.BesideTheSpecifications("Compze.Tessaging.Abstractions.Analyzers.dll")],
          codeFixAssembly: AnalyzerAssembly.BesideTheSpecifications("Compze.Teventive.CodeFixes.dll"));

   extension(ConsumerProject)
   {
      /// <summary>The project of the files <paramref name="files"/>, each by its name, such as <c>IUserTevent.cs</c>, in the folder <c>Tevents</c>.</summary>
      internal static ConsumerProject With(params (string Name, string Code)[] files) =>
         new(CompzeTeventiveAndTessagingAbstractions, [..files.Select(it => new ConsumerFile($"Tevents/{it.Name}", it.Code))]);
   }
}
