using System.Text.Json.Serialization;
using Compze.Tests.Infrastructure.ConsumerProjects;

namespace Compze.TypeIdentifiers.Specifications.TestInfrastructure;

/// <summary>
/// The <see cref="ConsumerProject"/>s of these specifications: projects of a consumer of Compze.TypeIdentifiers, compiled with the<br/>
/// analyzer and fixed with the code fix that Compze.TypeIdentifiers' package gives them, CompzeTypeIdentifiers0001 and<br/>
/// CompzeTypeIdentifiers0002 among its warnings.
/// </summary>
/// <remarks>
/// A project's type mapper is in a file of its own, <see cref="TheMappersFile"/>, its other types in another; code in a file named as<br/>
/// generated, <c>Generated.g.cs</c>, is code a source generator made. It may reference another assembly a consumer writes.
/// </remarks>
static class TypeIdentifiersConsumerProjects
{
   const string TheMappersFile = "TypeIds.cs";

   static readonly ReferencedPackages CompzeTypeIdentifiers =
      new([typeof(JsonConverter).Assembly, typeof(ITypeMap).Assembly],
          analyzerAssemblies: [AnalyzerAssembly.BesideTheSpecifications("Compze.TypeIdentifiers.Analyzers.dll")],
          codeFixAssembly: AnalyzerAssembly.BesideTheSpecifications("Compze.TypeIdentifiers.CodeFixes.dll"));

   extension(ConsumerProject)
   {
      /// <summary>
      /// The project of <paramref name="mapper"/>, the file of its type mapper, and <paramref name="types"/>, the file of its other types;<br/>
      /// with <paramref name="generated"/>, a file a source generator made; referencing <paramref name="otherAssembly"/>, compiled from its code.
      /// </summary>
      internal static ConsumerProject With(string mapper, string types, string? generated = null, string? otherAssembly = null) =>
         new(CompzeTypeIdentifiers,
             [
                new ConsumerFile(TheMappersFile, mapper),
                new ConsumerFile("Types.cs", types),
                ..(generated is null ? [] : new[] { new ConsumerFile("Generated.g.cs", generated) })
             ],
             otherAssembly);
   }

   extension(ConsumerProject @this)
   {
      /// <summary>The text of the file of the type mapper.</summary>
      internal Task<string> TheMapper() => @this.TheFile(TheMappersFile);
   }
}
