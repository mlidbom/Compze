using System.Text;
using Compze.Teventive.Analyzers._internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// The shapes of the tevent classes the code fix adds, one nested in the other, and the text that declares them: each derives from the<br/>
/// class before it, the first from the anchor, the existing tevent class they are nested in, or, where there is none, from Compze's<br/>
/// <c>TaggregateTevent</c>, <c>TaggregateTeventWithIdentity</c>, or the class of the root of the taggregate the root's taggregate inherits.
/// </summary>
/// <remarks>
/// One template, the one Compze's documentation and its consumers write by hand: a primary constructor with a parameter for each<br/>
/// property of the class's interface that no class it derives from implements, each stored in a get-only auto-property, which Compze's<br/>
/// serializer reads back; and the arguments of the constructor of the class it derives from, forwarded. A created tevent, one of<br/>
/// <c>ITaggregateCreatedTevent</c>, takes the taggregate's id, where the class it derives from has a constructor that takes one.
/// </remarks>
sealed class TeventClassShapes
{
   readonly IReadOnlyList<TeventClassShape> _classes;
   readonly SemanticModel _semanticModel;
   readonly int _position;
   readonly RootClass? _root;

   /// <summary>The existing tevent class the added classes are nested in: null where the root has no class either, and its class is added too.</summary>
   internal ClassDeclarationSyntax? Anchor { get; }

   /// <summary>The declaration of the root, beside whose file the new file of the root's class goes.</summary>
   internal InterfaceDeclarationSyntax RootDeclaration { get; }

   /// <summary>How the class of the interface the warning is of is named, nested in the classes it is nested in, such as <c>UserTevent.Profile.Renamed</c>.</summary>
   internal string TargetClassName { get; }

   /// <summary>The name of the new file of the root's class, such as <c>UserTevent.cs</c>.</summary>
   internal string NewFileName => $"{_root!.Name}.cs";

   TeventClassShapes(IReadOnlyList<TeventClassShape> classes, ClassDeclarationSyntax? anchor, RootClass? root, InterfaceDeclarationSyntax rootDeclaration, SemanticModel semanticModel, int position, string targetClassName)
   {
      _classes = classes;
      Anchor = anchor;
      _root = root;
      RootDeclaration = rootDeclaration;
      _semanticModel = semanticModel;
      _position = position;
      TargetClassName = targetClassName;
   }

   /// <summary>
   /// The classes to add for <paramref name="teventInterface"/>, which no class implements, or null where they can't be added: a name<br/>
   /// taken, an anchor with no body of braces, a root with properties of its own, or two properties of one name and different types.
   /// </summary>
   internal static TeventClassShapes? FromInterface(INamedTypeSymbol teventInterface, TaggregateTevents tevents, AssemblyTeventClasses classes, Compilation compilation, CancellationToken cancellation)
   {
      var chain = GetInterfaceChain(teventInterface, tevents);
      var anchorIndex = chain.FindLastIndex(it => classes.FindDeclaringClass(it) is not null);
      var root = chain[0];
      if(root.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellation) is not InterfaceDeclarationSyntax rootDeclaration) return null;

      if(anchorIndex >= 0)
      {
         var anchorClass = classes.FindDeclaringClass(chain[anchorIndex])!;
         if(FindDeclarationWithBody(anchorClass, cancellation) is not {} anchor) return null;
         var semanticModel = compilation.GetSemanticModel(anchor.SyntaxTree);
         var shapes = TeventClassShape.CreateNestedClassShapes(chain.Skip(anchorIndex + 1).ToList(), anchorClass, tevents, compilation, new Spelling(semanticModel, anchor.CloseBraceToken.SpanStart));
         return shapes is null || HasNameConflict(anchorClass, shapes[0].Name)
                   ? null
                   : new TeventClassShapes(shapes, anchor, null, rootDeclaration, semanticModel, anchor.CloseBraceToken.SpanStart, GetTargetClassName(anchorClass, shapes));
      }

      var rootSemanticModel = compilation.GetSemanticModel(rootDeclaration.SyntaxTree);
      var spelling = new Spelling(rootSemanticModel, rootDeclaration.SpanStart);
      if(root.GetMembers().OfType<IPropertySymbol>().Any() || RootClass.FromInterface(root, tevents, compilation, spelling) is not {} rootClass) return null;
      var nestedShapes = TeventClassShape.CreateNestedClassShapes(chain.Skip(1).ToList(), rootClass, tevents, spelling);
      return nestedShapes is null
                ? null
                : new TeventClassShapes(nestedShapes, null, rootClass, rootDeclaration, rootSemanticModel, rootDeclaration.SpanStart, $"{rootClass.Name}.{string.Join(".", nestedShapes.Select(it => it.Name))}");
   }

   /// <summary>The insertion of the classes into <see cref="Anchor"/>: on lines of their own, before the brace that ends it, which nothing else changes.</summary>
   internal TextChange CreateInsertion(ClassDeclarationSyntax anchor, SourceText text)
   {
      var lines = new AnchorText(text, anchor);
      var declarations = new StringBuilder();
      if(lines.HasPrecedingMembers) declarations.Append(lines.LineBreak);
      AppendClasses(declarations, 0, lines.MemberIndentation, lines.IndentationUnit, lines.LineBreak);
      return new TextChange(new TextSpan(lines.ClosingBraceLineStart, 0), declarations.ToString());
   }

   /// <summary>The text of the new file of the root's class: the root's namespace and the usings of its file, and the classes nested in the root's class.</summary>
   internal string GenerateNewFileText()
   {
      var root = _root!;
      var file = (CompilationUnitSyntax)RootDeclaration.SyntaxTree.GetRoot();
      var rootsText = RootDeclaration.SyntaxTree.GetText();
      var rootsFirstLine = rootsText.Lines[0];
      var lineBreak = rootsFirstLine.EndIncludingLineBreak > rootsFirstLine.End ? rootsText.ToString(TextSpan.FromBounds(rootsFirstLine.End, rootsFirstLine.EndIncludingLineBreak)) : "\n";
      var indentationUnit = GetIndentationUnit(RootDeclaration, rootsText);
      var text = new StringBuilder();
      foreach(var @using in file.Usings.Select(it => it.ToString()).Concat(["using Compze.Abstractions;", "using Compze.Teventive.Taggregates.Tevents;"]).Distinct()) text.Append(@using).Append(lineBreak);
      text.Append(lineBreak);
      if(RootDeclaration.Parent is BaseNamespaceDeclarationSyntax @namespace) text.Append("namespace ").Append(@namespace.Name).Append(';').Append(lineBreak).Append(lineBreak);

      text.Append(root.Accessibility).Append(" abstract class ").Append(root.Name).Append(" : ").Append(root.BaseClass).Append(", ").Append(Spell(root.Interface)).Append(lineBreak);
      text.Append('{').Append(lineBreak);
      text.Append(indentationUnit).Append("protected ").Append(root.Name).Append("() {}").Append(lineBreak);
      if(root.HasTaggregateIdParameter)
         text.Append(indentationUnit).Append("protected ").Append(root.Name).Append("(EntityId ").Append(root.TaggregateIdParameterName).Append(") : base(").Append(root.TaggregateIdParameterName).Append(") {}").Append(lineBreak);
      if(_classes.Count > 0) text.Append(lineBreak);
      AppendClasses(text, 0, indentationUnit, indentationUnit, lineBreak);
      text.Append('}').Append(lineBreak);
      return text.ToString();
   }

   void AppendClasses(StringBuilder text, int index, string indentation, string indentationUnit, string lineBreak)
   {
      var shape = _classes[index];
      text.Append(indentation).Append(shape.Accessibility).Append(shape.IsAbstract ? " abstract class " : " class ").Append(shape.Name);
      if(shape.Parameters.Count > 0) text.Append('(').Append(string.Join(", ", shape.Parameters.Select(it => $"{it.Type} {it.Name}"))).Append(')');
      text.Append(" : ").Append(shape.BaseClass);
      if(shape.BaseConstructorArguments.Count > 0) text.Append('(').Append(string.Join(", ", shape.BaseConstructorArguments)).Append(')');
      text.Append(", ").Append(Spell(shape.Interface));

      var hasNested = index + 1 < _classes.Count;
      if(shape.Properties.Count == 0 && !hasNested)
      {
         text.Append(';').Append(lineBreak);
         return;
      }

      text.Append(lineBreak).Append(indentation).Append('{').Append(lineBreak);
      foreach(var property in shape.Properties)
         text.Append(indentation).Append(indentationUnit).Append("public ").Append(property.Type).Append(' ').Append(property.Name).Append(" { ").Append(property.Accessors).Append(" } = ").Append(property.Parameter).Append(';').Append(lineBreak);
      if(hasNested)
      {
         if(shape.Properties.Count > 0) text.Append(lineBreak);
         AppendClasses(text, index + 1, indentation + indentationUnit, indentationUnit, lineBreak);
      }
      text.Append(indentation).Append('}').Append(lineBreak);
   }

   string Spell(INamedTypeSymbol type) => type.ToMinimalDisplayString(_semanticModel, _position);

   /// <summary>How much further than <paramref name="declaration"/> its first member is indented, or four spaces where it has none.</summary>
   static string GetIndentationUnit(TypeDeclarationSyntax declaration, SourceText text)
   {
      var own = GetIndentation(text.Lines.GetLineFromPosition(declaration.SpanStart), text);
      if(declaration.Members.FirstOrDefault() is not {} member) return "    ";
      var members = GetIndentation(text.Lines.GetLineFromPosition(member.SpanStart), text);
      return members.Length > own.Length && members.StartsWith(own, StringComparison.Ordinal) ? members.Substring(own.Length) : "    ";
   }

   static string GetIndentation(TextLine line, SourceText text) => new(text.ToString(line.Span).TakeWhile(it => it is ' ' or '\t').ToArray());

   static List<INamedTypeSymbol> GetInterfaceChain(INamedTypeSymbol teventInterface, TaggregateTevents tevents)
   {
      var chain = new List<INamedTypeSymbol>();
      for(var it = teventInterface; it is not null && tevents.IsTaggregateTeventInterface(it); it = it.ContainingType) chain.Insert(0, it);
      return chain;
   }

   /// <summary>A declaration of <paramref name="type"/> whose body is braces, with its ending brace on a line of its own, which classes can be added before.</summary>
   static ClassDeclarationSyntax? FindDeclarationWithBody(INamedTypeSymbol type, CancellationToken cancellation) =>
      type.DeclaringSyntaxReferences.Select(it => it.GetSyntax(cancellation))
          .OfType<ClassDeclarationSyntax>()
          .FirstOrDefault(it => it.OpenBraceToken.IsKind(SyntaxKind.OpenBraceToken) && !it.CloseBraceToken.IsMissing && IsOnSeparateLine(it.CloseBraceToken));

   static bool IsOnSeparateLine(SyntaxToken closeBrace) =>
      GetLine(closeBrace.GetPreviousToken().Span.End, closeBrace) < GetLine(closeBrace.SpanStart, closeBrace);

   static int GetLine(int position, SyntaxToken sourceToken) => sourceToken.SyntaxTree!.GetLineSpan(new TextSpan(position, 0)).StartLinePosition.Line;

   static bool HasNameConflict(INamedTypeSymbol type, string name) => type.Name == name || type.GetMembers(name).Length > 0;

   static string GetTargetClassName(INamedTypeSymbol anchorClass, IReadOnlyList<TeventClassShape> shapes) =>
      $"{anchorClass.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}.{string.Join(".", shapes.Select(it => it.Name))}";

   /// <summary>The text of the anchor around where the classes go: the line of its ending brace, the indentation of its members, and its line break.</summary>
   sealed class AnchorText
   {
      readonly SourceText _text;

      internal AnchorText(SourceText text, ClassDeclarationSyntax anchor)
      {
         _text = text;
         var endingLine = text.Lines.GetLineFromPosition(anchor.CloseBraceToken.SpanStart);
         ClosingBraceLineStart = endingLine.Start;
         var closingBraceIndentation = GetIndentation(endingLine);
         var firstMemberIndentation = anchor.Members.FirstOrDefault() is {} member ? GetIndentation(text.Lines.GetLineFromPosition(member.SpanStart)) : null;
         IndentationUnit = firstMemberIndentation is not null && firstMemberIndentation.Length > closingBraceIndentation.Length && firstMemberIndentation.StartsWith(closingBraceIndentation, StringComparison.Ordinal)
                             ? firstMemberIndentation.Substring(closingBraceIndentation.Length)
                             : "    ";
         MemberIndentation = closingBraceIndentation + IndentationUnit;
         HasPrecedingMembers = anchor.Members.Count > 0;
         var lineBefore = endingLine.LineNumber > 0 ? text.Lines[endingLine.LineNumber - 1] : endingLine;
         LineBreak = lineBefore.EndIncludingLineBreak > lineBefore.End ? text.ToString(TextSpan.FromBounds(lineBefore.End, lineBefore.EndIncludingLineBreak)) : "\n";
      }

      internal int ClosingBraceLineStart { get; }
      internal string IndentationUnit { get; }
      internal string MemberIndentation { get; }
      internal bool HasPrecedingMembers { get; }
      internal string LineBreak { get; }

      string GetIndentation(TextLine line) => new(_text.ToString(line.Span).TakeWhile(it => it is ' ' or '\t').ToArray());
   }
}
