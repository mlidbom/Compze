using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._internal;

/// <summary>How a warning names a type: as C# code names it where its namespace is imported, such as <c>IUserTevent.IRegistered</c>.</summary>
static class Display
{
   internal static string Of(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
}
