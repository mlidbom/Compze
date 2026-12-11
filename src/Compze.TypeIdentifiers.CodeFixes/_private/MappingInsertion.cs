using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Compze.TypeIdentifiers.CodeFixes._private;

/// <summary>
/// Where in a type mapper's <c>Map</c> method the code fix adds its mappings, and the text it adds: one insertion, which removes and<br/>
/// changes nothing, so that every character of the mapper is still there afterwards, in the same order, and no existing mapping is<br/>
/// removed or changed.
/// </summary>
/// <remarks>
/// After the last statement of calls on the registrar, as the code shapes it:<br/>
/// - Calls one after the other, the last on a line of its own: a line for each new call, before the last call and any comment<br/>
///   above it, indented as the last call is. Every existing line is as it was.<br/>
/// - A statement on a line of its own, in a block: a statement for each new call, on lines after it, indented as it is. Every<br/>
///   existing line is as it was.<br/>
/// - Otherwise, such as <c>=&gt; map.Map&lt;A&gt;("…");</c> on one line: each new call right after the last call, on a new line,<br/>
///   lined up under the first call. The line it is added to keeps its every character.<br/>
/// - A <c>Map</c> method with no such statement: a statement for each new call, before the brace that ends it.
/// </remarks>
static class MappingInsertion
{
   /// <summary>
   /// The insertion of <paramref name="calls"/>, each such as <c>.Map&lt;TheType&gt;("…")</c>, into <paramref name="mapMethod"/>, whose<br/>
   /// registrar is <paramref name="registrar"/>, in <paramref name="text"/>.
   /// </summary>
   internal static TextChange Of(IReadOnlyList<string> calls, BaseMethodDeclarationSyntax mapMethod, string registrar, SourceText text)
   {
      if(!CanAddTo(mapMethod, registrar)) throw new InvalidOperationException($"No calls can be added to {mapMethod}: it has no statement of calls on {registrar}, and no block body.");
      var source = new TheMapMethodsText(text, mapMethod);
      return LastStatementOfCallsOnThe(registrar, mapMethod) is {} lastCall
                ? AfterTheCallsOf(lastCall, calls, registrar, source)
                : AsStatementsBeforeTheEndOf(mapMethod, calls, registrar, source);
   }

   /// <summary>
   /// Whether calls can be added to <paramref name="mapMethod"/>: it has a statement of calls on <paramref name="registrar"/>, or a block<br/>
   /// body to add one to. An expression body that is no calls on the registrar has neither.
   /// </summary>
   internal static bool CanAddTo(BaseMethodDeclarationSyntax mapMethod, string registrar) =>
      LastStatementOfCallsOnThe(registrar, mapMethod) is not null || mapMethod.Body is not null;

   static TextChange AfterTheCallsOf(InvocationExpressionSyntax lastCall, IReadOnlyList<string> calls, string registrar, TheMapMethodsText source)
   {
      var lastCallsAccess = (MemberAccessExpressionSyntax)lastCall.Expression;
      var callBefore = lastCallsAccess.Expression;
      if(source.LineOf(lastCallsAccess.OperatorToken.SpanStart) > source.LineOf(callBefore.Span.End)
         && source.StartOfTheLineAfter(callBefore.Span.End) is var lineAfterTheCallBefore
         && source.IsBetweenTokensAndComments(lineAfterTheCallBefore))
      {
         var indentation = source.IndentationOfTheLineStartingWith(lastCallsAccess.OperatorToken);
         return new TextChange(new TextSpan(lineAfterTheCallBefore, 0), string.Concat(calls.Select(call => indentation + call + source.LineBreak)));
      }

      if(lastCall.Parent is ExpressionStatementSyntax { Parent: BlockSyntax block } statement
         && source.StartOfTheLineAfter(statement.Span.End) is var lineAfterTheStatement
         && lineAfterTheStatement <= block.CloseBraceToken.SpanStart
         && source.IsBetweenTokensAndComments(lineAfterTheStatement)
         && source.IsTheFirstOnItsLine(statement.GetFirstToken()))
      {
         var indentation = source.IndentationOfTheLineStartingWith(statement.GetFirstToken());
         return new TextChange(new TextSpan(lineAfterTheStatement, 0), string.Concat(calls.Select(call => indentation + registrar + call + ";" + source.LineBreak)));
      }

      var underTheFirstCall = new string(' ', source.ColumnOf(TheFirstCallOf(lastCall).OperatorToken.SpanStart));
      return new TextChange(new TextSpan(lastCall.Span.End, 0), string.Concat(calls.Select(call => source.LineBreak + underTheFirstCall + call)));
   }

   static TextChange AsStatementsBeforeTheEndOf(BaseMethodDeclarationSyntax mapMethod, IReadOnlyList<string> calls, string registrar, TheMapMethodsText source)
   {
      var body = mapMethod.Body!;
      if(source.IsTheFirstOnItsLine(body.CloseBraceToken))
      {
         var indentation = source.IndentationOfTheLineStartingWith(body.CloseBraceToken) + source.OneIndentation(mapMethod);
         var startOfTheLine = source.StartOfTheLineOf(body.CloseBraceToken.SpanStart);
         return new TextChange(new TextSpan(startOfTheLine, 0), string.Concat(calls.Select(call => indentation + registrar + call + ";" + source.LineBreak)));
      }
      return new TextChange(new TextSpan(body.OpenBraceToken.Span.End, 0), string.Concat(calls.Select(call => " " + registrar + call + ";")));
   }

   /// <summary>
   /// The last call of the last statement of <paramref name="mapMethod"/>'s own that is calls on <paramref name="registrar"/>, one after the<br/>
   /// other, such as <c>map.Map&lt;A&gt;("…").Map&lt;B&gt;("…");</c>, or its expression body that is: null when it has none.
   /// </summary>
   static InvocationExpressionSyntax? LastStatementOfCallsOnThe(string registrar, BaseMethodDeclarationSyntax mapMethod)
   {
      var expressions = mapMethod.ExpressionBody is {} expressionBody
                           ? [expressionBody.Expression]
                           : mapMethod.Body!.Statements.OfType<ExpressionStatementSyntax>().Select(it => it.Expression);
      return expressions.OfType<InvocationExpressionSyntax>().LastOrDefault(it => IsCallsOnThe(registrar, it));
   }

   static bool IsCallsOnThe(string registrar, ExpressionSyntax expression) =>
      expression switch
      {
         InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } access } => IsCallsOnThe(registrar, access.Expression),
         IdentifierNameSyntax identifier => identifier.Identifier.ValueText == registrar,
         _ => false
      };

   static MemberAccessExpressionSyntax TheFirstCallOf(InvocationExpressionSyntax lastCall)
   {
      var access = (MemberAccessExpressionSyntax)lastCall.Expression;
      while(access.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax callBefore }) access = callBefore;
      return access;
   }

   /// <summary>The text of a <c>Map</c> method's file, as the insertion reads it: its lines, their indentation, and its line break.</summary>
   sealed class TheMapMethodsText
   {
      readonly SourceText _text;
      readonly SyntaxNode _root;

      internal TheMapMethodsText(SourceText text, BaseMethodDeclarationSyntax mapMethod)
      {
         _text = text;
         _root = mapMethod.SyntaxTree.GetRoot();
         LineBreak = TheLineBreakOf(text, LineOf(mapMethod.SpanStart));
      }

      /// <summary>The line break the file's lines end with: that of the <c>Map</c> method's first line, or, where it has none, <c>\n</c>.</summary>
      internal string LineBreak { get; }

      internal int LineOf(int position) => _text.Lines.GetLineFromPosition(position).LineNumber;

      internal int ColumnOf(int position) => position - _text.Lines.GetLineFromPosition(position).Start;

      internal int StartOfTheLineOf(int position) => _text.Lines.GetLineFromPosition(position).Start;

      /// <summary>Where the line after the one <paramref name="position"/> is on starts: the end of the text where that is its last line.</summary>
      internal int StartOfTheLineAfter(int position) => _text.Lines.GetLineFromPosition(position).EndIncludingLineBreak;

      /// <summary>Whether only spaces and tabs come before <paramref name="token"/> on its line.</summary>
      internal bool IsTheFirstOnItsLine(SyntaxToken token) =>
         _text.ToString(TextSpan.FromBounds(StartOfTheLineOf(token.SpanStart), token.SpanStart)).All(IsSpaceOrTab);

      /// <summary>The spaces and tabs <paramref name="token"/>'s line starts with: where it is the first on its line, all that comes before it.</summary>
      internal string IndentationOfTheLineStartingWith(SyntaxToken token) =>
         new(_text.ToString(TextSpan.FromBounds(StartOfTheLineOf(token.SpanStart), token.SpanStart)).TakeWhile(IsSpaceOrTab).ToArray());

      /// <summary>
      /// Whether text inserted at <paramref name="position"/> would be code: it is inside no token, comment or text a preprocessor<br/>
      /// directive leaves out, and before the end of the text.
      /// </summary>
      internal bool IsBetweenTokensAndComments(int position)
      {
         if(position >= _text.Length) return false;
         var token = _root.FindToken(position, findInsideTrivia: false);
         if(token.Span.Start < position && position < token.Span.End) return false;
         var trivia = _root.FindTrivia(position, findInsideTrivia: false);
         return !(trivia.IsKind(SyntaxKind.DisabledTextTrivia) && trivia.Span.Contains(position))
             && !(trivia.Span.Start < position && position < trivia.Span.End && !trivia.IsKind(SyntaxKind.WhitespaceTrivia));
      }

      /// <summary>
      /// One step of indentation, as <paramref name="mapMethod"/>'s file indents: how much further its line is indented than that of<br/>
      /// the type that declares it, or, where it isn't, four spaces.
      /// </summary>
      internal string OneIndentation(BaseMethodDeclarationSyntax mapMethod)
      {
         var methods = IndentationOfTheLineStartingWith(mapMethod.GetFirstToken());
         var types = mapMethod.Parent is {} type ? IndentationOfTheLineStartingWith(type.GetFirstToken()) : "";
         return methods.Length > types.Length && methods.StartsWith(types, StringComparison.Ordinal) ? methods.Substring(types.Length) : "    ";
      }

      static string TheLineBreakOf(SourceText text, int lineNumber)
      {
         var line = text.Lines[lineNumber];
         return line.EndIncludingLineBreak > line.End ? text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak)) : "\n";
      }

      static bool IsSpaceOrTab(char character) => character is ' ' or '\t';
   }
}
