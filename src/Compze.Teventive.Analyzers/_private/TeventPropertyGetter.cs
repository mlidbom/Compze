using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Compze.Teventive.Analyzers._private;

/// <summary>Recognizes a getter that can reproduce its value from constants and the properties Compze restores.</summary>
static class TeventPropertyGetter
{
   internal static bool ReadsOnlyConstantsOrStoredProperties(BasePropertyDeclarationSyntax declaration, INamedTypeSymbol tevent, SyntaxNodeAnalysisContext context)
   {
      var getter = declaration.AccessorList?.Accessors.FirstOrDefault(it => it.IsKind(SyntaxKind.GetAccessorDeclaration));
      SyntaxNode? body = declaration switch
      {
         PropertyDeclarationSyntax { ExpressionBody: {} expression } => expression,
         IndexerDeclarationSyntax { ExpressionBody: {} expression } => expression,
         _ => (SyntaxNode?)getter?.Body ?? getter?.ExpressionBody
      };
      return body is not null && context.SemanticModel.GetOperation(body, context.CancellationToken) is {} operation && ReadsOnlyStoredValues(operation, tevent);
   }

   static bool ReadsOnlyStoredValues(IOperation operation, INamedTypeSymbol tevent)
   {
      if(operation.ConstantValue.HasValue) return true;
      return operation switch
      {
         IDefaultValueOperation or ICollectionExpressionOperation { Elements.IsEmpty: true } => true,
         IPropertyReferenceOperation reference => ReadsStoredProperty(reference, tevent),
         ILocalReferenceOperation or IConditionalAccessInstanceOperation => true,
         IBlockOperation or IReturnOperation or IConditionalOperation or ICoalesceOperation { ValueConversion.IsUserDefined: false } or IParenthesizedOperation
         or IConditionalAccessOperation
         or IIsPatternOperation or IConstantPatternOperation or INegatedPatternOperation or IBinaryPatternOperation or IRelationalPatternOperation
         or ISwitchExpressionOperation or ISwitchExpressionArmOperation or IDiscardPatternOperation
         or IVariableDeclarationGroupOperation or IVariableDeclarationOperation or IVariableDeclaratorOperation or IVariableInitializerOperation
         or IConversionOperation { OperatorMethod: null } or IBinaryOperation { OperatorMethod: null } or IUnaryOperation { OperatorMethod: null } =>
            operation.ChildOperations.All(it => ReadsOnlyStoredValues(it, tevent)),
         _ => false
      };
   }

   static bool ReadsStoredProperty(IPropertyReferenceOperation reference, INamedTypeSymbol tevent) =>
      reference.Instance switch
      {
         IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } =>
            PropertiesTheSerializerReadsBack.Includes(reference.Property, tevent),
         { Type: INamedTypeSymbol ownerType } owner =>
            ReadsOnlyStoredValues(owner, tevent) && PropertiesTheSerializerReadsBack.Includes(reference.Property, ownerType),
         _ => false
      };
}
