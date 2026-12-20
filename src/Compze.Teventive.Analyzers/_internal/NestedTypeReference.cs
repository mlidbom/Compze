using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Compze.Teventive.Analyzers._internal;

/// <summary>The part of a written type reference that needs its containing types written out, leaving its type arguments and members in place.</summary>
sealed class NestedTypeReference
{
   internal TextSpan Span { get; }
   internal INamedTypeSymbol Type { get; }
   internal bool IsPrefix => Span.IsEmpty;

   NestedTypeReference(TextSpan span, INamedTypeSymbol type)
   {
      Span = span;
      Type = type;
   }

   internal static NestedTypeReference? FindMissingNesting(SimpleNameSyntax name, INamedTypeSymbol type, INamedTypeSymbol outermost,
                                                       SemanticModel model, CancellationToken cancellation)
   {
      while(true)
      {
         var reference = GetReferenceSyntax(name);
         if(name.Identifier.ValueText != type.Name || name.Arity != type.Arity)
            return new NestedTypeReference(reference.Span, type);
         if(SymbolEqualityComparer.Default.Equals(type, outermost)) return null;

         var containingType = type.ContainingType!;
         if(FindQualifier(reference) is not {} qualifier)
            return new NestedTypeReference(new TextSpan(name.SpanStart, 0), containingType);
         if(!SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(qualifier, cancellation).Symbol, containingType))
            return new NestedTypeReference(qualifier.Span, containingType);
         name = FindLastName(qualifier)!;
         type = containingType;
      }
   }

   /// <summary>The full reference ending at <paramref name="name"/>, in a type, an expression such as nameof, or a documentation link.</summary>
   internal static SyntaxNode GetReferenceSyntax(SimpleNameSyntax name) => name.Parent switch
   {
      QualifiedNameSyntax qualified when qualified.Right == name => qualified,
      MemberAccessExpressionSyntax member when member.Name == name => member,
      AliasQualifiedNameSyntax alias when alias.Name == name => alias,
      NameMemberCrefSyntax { Parent: QualifiedCrefSyntax cref } when cref.Member == name.Parent => cref,
      _ => name
   };

   internal static SimpleNameSyntax? FindLastName(SyntaxNode reference) => reference switch
   {
      QualifiedNameSyntax qualified => qualified.Right,
      MemberAccessExpressionSyntax member => member.Name,
      AliasQualifiedNameSyntax alias => alias.Name,
      QualifiedCrefSyntax { Member: NameMemberCrefSyntax { Name: SimpleNameSyntax member } } => member,
      SimpleNameSyntax simple => simple,
      _ => null
   };

   static SyntaxNode? FindQualifier(SyntaxNode reference) => reference switch
   {
      QualifiedNameSyntax qualified => qualified.Left,
      MemberAccessExpressionSyntax member => member.Expression,
      AliasQualifiedNameSyntax alias => alias.Alias,
      QualifiedCrefSyntax cref => cref.Container,
      _ => null
   };

   /// <summary>When one reference qualifies another nested tevent, the warning belongs to the whole reference.</summary>
   internal static bool QualifiesAnotherNestedTevent(SyntaxNode reference, SemanticModel model, INamedTypeSymbol tevent, CancellationToken cancellation) =>
      reference.Parent is {} parent && FindQualifier(parent) == reference
      && model.GetSymbolInfo(parent, cancellation).Symbol is INamedTypeSymbol { TypeKind: TypeKind.Interface, ContainingType: not null } nested
      && nested.AllInterfaces.Contains(tevent, SymbolEqualityComparer.Default);
}
