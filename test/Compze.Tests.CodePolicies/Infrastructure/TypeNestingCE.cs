namespace Compze.Tests.CodePolicies.Infrastructure;

///<summary>The types nested in a type, as compiled: for a policy's own test, which reads the code of a type written to break the policy.</summary>
static class TypeNestingCE
{
   extension(Type @this)
   {
      ///<summary>This type and every type nested in it, at any depth: the types the compiler generates for its lambdas, local functions and<br/>
      /// async methods among them, which hold the code written in its members.</summary>
      public IEnumerable<Type> AndTheTypesNestedInIt()
      {
         var outermostType = @this;
         return outermostType.Assembly.GetTypes().Where(type => IsTheTypeOrNestedIn(type, outermostType));
      }
   }

   static bool IsTheTypeOrNestedIn(Type type, Type outermostType) => type == outermostType || (type.DeclaringType is {} declaringType && IsTheTypeOrNestedIn(declaringType, outermostType));
}
