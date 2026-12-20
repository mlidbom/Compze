using Microsoft.CodeAnalysis;

namespace Compze.Teventive.CodeFixes._private;

/// <summary>How the code at one place in a file names a type: as briefly as that place's namespace and usings let it, such as <c>IUserTevent.Profile</c>.</summary>
sealed class Spelling
{
   readonly SemanticModel _semanticModel;
   readonly int _position;

   internal Spelling(SemanticModel semanticModel, int position)
   {
      _semanticModel = semanticModel;
      _position = position;
   }

   internal string FormatType(ITypeSymbol type) => type.ToMinimalDisplayString(_semanticModel, _position);
}
