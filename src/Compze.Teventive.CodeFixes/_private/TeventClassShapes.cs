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
/// property of the class's interface that no class it derives from implements, each kept in a get-only auto-property, which Compze's<br/>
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
   internal InterfaceDeclarationSyntax TheRootsDeclaration { get; }

   /// <summary>How the class of the interface the warning is of is named, nested in the classes it is nested in, such as <c>UserTevent.Profile.Renamed</c>.</summary>
   internal string TheNameOfTheInterfacesClass { get; }

   /// <summary>The name of the new file of the root's class, such as <c>UserTevent.cs</c>.</summary>
   internal string TheNewFilesName => $"{_root!.Name}.cs";

   TeventClassShapes(IReadOnlyList<TeventClassShape> classes, ClassDeclarationSyntax? anchor, RootClass? root, InterfaceDeclarationSyntax theRootsDeclaration, SemanticModel semanticModel, int position, string theNameOfTheInterfacesClass)
   {
      _classes = classes;
      Anchor = anchor;
      _root = root;
      TheRootsDeclaration = theRootsDeclaration;
      _semanticModel = semanticModel;
      _position = position;
      TheNameOfTheInterfacesClass = theNameOfTheInterfacesClass;
   }

   /// <summary>
   /// The classes to add for <paramref name="teventInterface"/>, which no class implements, or null where they can't be added: a name<br/>
   /// taken, an anchor with no body of braces, a root with properties of its own, or two properties of one name and different types.
   /// </summary>
   internal static TeventClassShapes? For(INamedTypeSymbol teventInterface, TaggregateTevents tevents, TeventClassesOfTheAssembly classes, Compilation compilation, CancellationToken cancellation)
   {
      var chain = TheInterfacesItIsNestedInAndItself(teventInterface, tevents);
      var anchorIndex = chain.FindLastIndex(it => classes.TheClassDeclaring(it) is not null);
      var root = chain[0];
      if(root.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellation) is not InterfaceDeclarationSyntax rootsDeclaration) return null;

      if(anchorIndex >= 0)
      {
         var anchorClass = classes.TheClassDeclaring(chain[anchorIndex])!;
         if(TheDeclarationWithABodyOf(anchorClass, cancellation) is not {} anchor) return null;
         var semanticModel = compilation.GetSemanticModel(anchor.SyntaxTree);
         var shapes = TeventClassShape.ForTheInterfacesBelow(chain.Skip(anchorIndex + 1).ToList(), anchorClass, tevents, compilation, new Spelling(semanticModel, anchor.CloseBraceToken.SpanStart));
         return shapes is null || TakesANameOf(anchorClass, shapes[0].Name)
                   ? null
                   : new TeventClassShapes(shapes, anchor, null, rootsDeclaration, semanticModel, anchor.CloseBraceToken.SpanStart, TheNameOf(anchorClass, shapes));
      }

      var rootsModel = compilation.GetSemanticModel(rootsDeclaration.SyntaxTree);
      var spelling = new Spelling(rootsModel, rootsDeclaration.SpanStart);
      if(root.GetMembers().OfType<IPropertySymbol>().Any() || RootClass.For(root, tevents, compilation, spelling) is not {} rootClass) return null;
      var belowTheRoot = TeventClassShape.ForTheInterfacesBelow(chain.Skip(1).ToList(), rootClass, tevents, spelling);
      return belowTheRoot is null
                ? null
                : new TeventClassShapes(belowTheRoot, null, rootClass, rootsDeclaration, rootsModel, rootsDeclaration.SpanStart, $"{rootClass.Name}.{string.Join(".", belowTheRoot.Select(it => it.Name))}");
   }

   /// <summary>The insertion of the classes into <see cref="Anchor"/>: on lines of their own, before the brace that ends it, which nothing else changes.</summary>
   internal TextChange TheInsertionInto(ClassDeclarationSyntax anchor, SourceText text)
   {
      var lines = new TheAnchorsText(text, anchor);
      var declarations = new StringBuilder();
      if(lines.HasMembersBeforeItsEnd) declarations.Append(lines.LineBreak);
      AppendTheClasses(declarations, 0, lines.IndentationOfItsMembers, lines.OneIndentation, lines.LineBreak);
      return new TextChange(new TextSpan(lines.StartOfTheLineOfItsEnd, 0), declarations.ToString());
   }

   /// <summary>The text of the new file of the root's class: the root's namespace and the usings of its file, and the classes nested in the root's class.</summary>
   internal string TheNewFilesText()
   {
      var root = _root!;
      var file = (CompilationUnitSyntax)TheRootsDeclaration.SyntaxTree.GetRoot();
      var rootsText = TheRootsDeclaration.SyntaxTree.GetText();
      var rootsFirstLine = rootsText.Lines[0];
      var lineBreak = rootsFirstLine.EndIncludingLineBreak > rootsFirstLine.End ? rootsText.ToString(TextSpan.FromBounds(rootsFirstLine.End, rootsFirstLine.EndIncludingLineBreak)) : "\n";
      var oneIndentation = OneIndentationOf(TheRootsDeclaration, rootsText);
      var text = new StringBuilder();
      foreach(var @using in file.Usings.Select(it => it.ToString()).Concat(["using Compze.Abstractions;", "using Compze.Teventive.Taggregates.Tevents;"]).Distinct()) text.Append(@using).Append(lineBreak);
      text.Append(lineBreak);
      if(TheRootsDeclaration.Parent is BaseNamespaceDeclarationSyntax @namespace) text.Append("namespace ").Append(@namespace.Name).Append(';').Append(lineBreak).Append(lineBreak);

      text.Append(root.Accessibility).Append(" abstract class ").Append(root.Name).Append(" : ").Append(root.BaseClass).Append(", ").Append(Spell(root.Interface)).Append(lineBreak);
      text.Append('{').Append(lineBreak);
      text.Append(oneIndentation).Append("protected ").Append(root.Name).Append("() {}").Append(lineBreak);
      if(root.TakesTheTaggregatesId)
         text.Append(oneIndentation).Append("protected ").Append(root.Name).Append("(EntityId ").Append(root.TheTaggregatesIdParameter).Append(") : base(").Append(root.TheTaggregatesIdParameter).Append(") {}").Append(lineBreak);
      if(_classes.Count > 0) text.Append(lineBreak);
      AppendTheClasses(text, 0, oneIndentation, oneIndentation, lineBreak);
      text.Append('}').Append(lineBreak);
      return text.ToString();
   }

   void AppendTheClasses(StringBuilder text, int index, string indentation, string oneIndentation, string lineBreak)
   {
      var shape = _classes[index];
      text.Append(indentation).Append(shape.Accessibility).Append(shape.IsAbstract ? " abstract class " : " class ").Append(shape.Name);
      if(shape.Parameters.Count > 0) text.Append('(').Append(string.Join(", ", shape.Parameters.Select(it => $"{it.Type} {it.Name}"))).Append(')');
      text.Append(" : ").Append(shape.BaseClass);
      if(shape.ArgumentsOfTheBaseClass.Count > 0) text.Append('(').Append(string.Join(", ", shape.ArgumentsOfTheBaseClass)).Append(')');
      text.Append(", ").Append(Spell(shape.Interface));

      var hasNested = index + 1 < _classes.Count;
      if(shape.Properties.Count == 0 && !hasNested)
      {
         text.Append(';').Append(lineBreak);
         return;
      }

      text.Append(lineBreak).Append(indentation).Append('{').Append(lineBreak);
      foreach(var property in shape.Properties)
         text.Append(indentation).Append(oneIndentation).Append("public ").Append(property.Type).Append(' ').Append(property.Name).Append(" { ").Append(property.Accessors).Append(" } = ").Append(property.Parameter).Append(';').Append(lineBreak);
      if(hasNested)
      {
         if(shape.Properties.Count > 0) text.Append(lineBreak);
         AppendTheClasses(text, index + 1, indentation + oneIndentation, oneIndentation, lineBreak);
      }
      text.Append(indentation).Append('}').Append(lineBreak);
   }

   string Spell(INamedTypeSymbol type) => type.ToMinimalDisplayString(_semanticModel, _position);

   /// <summary>How much further than <paramref name="declaration"/> its first member is indented, or four spaces where it has none.</summary>
   static string OneIndentationOf(TypeDeclarationSyntax declaration, SourceText text)
   {
      var own = IndentationOf(text.Lines.GetLineFromPosition(declaration.SpanStart), text);
      if(declaration.Members.FirstOrDefault() is not {} member) return "    ";
      var members = IndentationOf(text.Lines.GetLineFromPosition(member.SpanStart), text);
      return members.Length > own.Length && members.StartsWith(own, StringComparison.Ordinal) ? members.Substring(own.Length) : "    ";
   }

   static string IndentationOf(TextLine line, SourceText text) => new(text.ToString(line.Span).TakeWhile(it => it is ' ' or '\t').ToArray());

   static List<INamedTypeSymbol> TheInterfacesItIsNestedInAndItself(INamedTypeSymbol teventInterface, TaggregateTevents tevents)
   {
      var chain = new List<INamedTypeSymbol>();
      for(var it = teventInterface; it is not null && tevents.IsATeventInterface(it); it = it.ContainingType) chain.Insert(0, it);
      return chain;
   }

   /// <summary>A declaration of <paramref name="type"/> whose body is braces, with its ending brace on a line of its own, which classes can be added before.</summary>
   static ClassDeclarationSyntax? TheDeclarationWithABodyOf(INamedTypeSymbol type, CancellationToken cancellation) =>
      type.DeclaringSyntaxReferences.Select(it => it.GetSyntax(cancellation))
          .OfType<ClassDeclarationSyntax>()
          .FirstOrDefault(it => it.OpenBraceToken.IsKind(SyntaxKind.OpenBraceToken) && !it.CloseBraceToken.IsMissing && IsOnALineOfItsOwn(it.CloseBraceToken));

   static bool IsOnALineOfItsOwn(SyntaxToken closeBrace) =>
      LineOf(closeBrace.GetPreviousToken().Span.End, closeBrace) < LineOf(closeBrace.SpanStart, closeBrace);

   static int LineOf(int position, SyntaxToken inTheFileOf) => inTheFileOf.SyntaxTree!.GetLineSpan(new TextSpan(position, 0)).StartLinePosition.Line;

   static bool TakesANameOf(INamedTypeSymbol type, string name) => type.Name == name || type.GetMembers(name).Length > 0;

   static string TheNameOf(INamedTypeSymbol anchorClass, IReadOnlyList<TeventClassShape> shapes) =>
      $"{anchorClass.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}.{string.Join(".", shapes.Select(it => it.Name))}";

   /// <summary>The text of the anchor around where the classes go: the line of its ending brace, the indentation of its members, and its line break.</summary>
   sealed class TheAnchorsText
   {
      readonly SourceText _text;

      internal TheAnchorsText(SourceText text, ClassDeclarationSyntax anchor)
      {
         _text = text;
         var endingLine = text.Lines.GetLineFromPosition(anchor.CloseBraceToken.SpanStart);
         StartOfTheLineOfItsEnd = endingLine.Start;
         var indentationOfItsEnd = IndentationOf(endingLine);
         var indentationOfItsFirstMember = anchor.Members.FirstOrDefault() is {} member ? IndentationOf(text.Lines.GetLineFromPosition(member.SpanStart)) : null;
         OneIndentation = indentationOfItsFirstMember is not null && indentationOfItsFirstMember.Length > indentationOfItsEnd.Length && indentationOfItsFirstMember.StartsWith(indentationOfItsEnd, StringComparison.Ordinal)
                             ? indentationOfItsFirstMember.Substring(indentationOfItsEnd.Length)
                             : "    ";
         IndentationOfItsMembers = indentationOfItsEnd + OneIndentation;
         HasMembersBeforeItsEnd = anchor.Members.Count > 0;
         var lineBefore = endingLine.LineNumber > 0 ? text.Lines[endingLine.LineNumber - 1] : endingLine;
         LineBreak = lineBefore.EndIncludingLineBreak > lineBefore.End ? text.ToString(TextSpan.FromBounds(lineBefore.End, lineBefore.EndIncludingLineBreak)) : "\n";
      }

      internal int StartOfTheLineOfItsEnd { get; }
      internal string OneIndentation { get; }
      internal string IndentationOfItsMembers { get; }
      internal bool HasMembersBeforeItsEnd { get; }
      internal string LineBreak { get; }

      string IndentationOf(TextLine line) => new(_text.ToString(line.Span).TakeWhile(it => it is ' ' or '\t').ToArray());
   }
}
