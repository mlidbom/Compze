using Microsoft.CodeAnalysis;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>What the <see cref="Diagnostic"/>s a compiler gives say of a consumer's code, as the specifications read it.</summary>
public static class DiagnosticCE
{
   extension(IEnumerable<Diagnostic> @this)
   {
      /// <summary>Each error among the diagnostics, as the compiler writes it: its file and place in the code, its id and its message.</summary>
      public IReadOnlyList<string> ErrorsAsTheCompilerWritesThem() =>
         [..@this.Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString())];
   }
}
