using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>How a warning names a type: as C# code names it where its namespace is imported, such as <c>IUserTevent.IRegistered</c>.</summary>
static class Display
{
   internal static string Format(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
}
