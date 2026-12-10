using Microsoft.CodeAnalysis;

namespace Compze.TypeIdentifiers.Analyzers._internal;

/// <summary>How a warning or a code fix names a type: as C# code names it where its namespace is imported, such as <c>Outer.Inner</c>.</summary>
static class Display
{
   internal static string Of(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
}
