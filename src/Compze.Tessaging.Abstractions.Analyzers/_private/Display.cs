using Microsoft.CodeAnalysis;

namespace Compze.Tessaging.Abstractions.Analyzers._private;

/// <summary>How a warning names a type: as C# code names it where its namespace is imported, such as <c>IUserTevent.Registered</c>.</summary>
static class Display
{
   internal static string Of(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
}
