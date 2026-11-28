using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

#pragma warning disable CS8777 // On netstandard2.0 the BCL string methods lack nullable annotations, but our checks guarantee non-null at exit

namespace Compze.Contracts;

/// <summary>String null/empty/whitespace assertion extensions for <see cref="ContractAsserter"/>.</summary>
public static class StringNotNullEmptyOrWhitespace
{
   extension(ContractAsserter @this)
   {
      ///<summary>Throws if the string is null, empty, or contains only whitespace.</summary>
      [MethodImpl(MethodImplOptions.AggressiveInlining)]
      public ContractAsserter NotNullEmptyOrWhitespace([NotNull] string? value, [CallerArgumentExpression(nameof(value))] string valueExpression = "")
      {
         if(string.IsNullOrWhiteSpace(value)) @this.ThrowFailed(valueExpression);
         return @this;
      }
   }
}
