using System.Linq.Expressions;
using System.Reflection;

namespace Compze.Internals.SystemBX.LinqBX;

///<summary>Extracts member names from expressions</summary>
public static class ExpressionUtil
{
   //refactor: Nothing calls it, and Compze.Must holds a copy of its own: it is public, so removing it waits for Magnus's word.
   public static MemberInfo ExtractFinalMemberInfo(this LambdaExpression lambda) =>
      lambda.Body.ExtractFinalMemberInfo();

   static MemberInfo ExtractFinalMemberInfo(this Expression expression) =>
      expression.ExtractFinalMemberAccessExpression().Member;

   static MemberExpression ExtractFinalMemberAccessExpression(this Expression expression)
   {
      try
      {
         return expression is UnaryExpression unaryExpression
                   ? (MemberExpression)unaryExpression.Operand
                   : (MemberExpression)expression;
      }
      catch(InvalidCastException ex)
      {
         throw new ArgumentException("The expression must end with accessing a property or field", nameof(expression), ex);
      }
   }
}
