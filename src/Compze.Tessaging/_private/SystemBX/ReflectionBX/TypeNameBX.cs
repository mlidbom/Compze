using System.Reflection.Metadata;
using Compze.Internals.SystemBX.ReflectionBX;

namespace Compze.Tessaging._private.SystemBX.ReflectionBX;

///<summary>Extensions of <see cref="TypeName"/>, a type's name parsed without loading the type, which needn't exist.</summary>
static class TypeNameBX
{
   extension(TypeName @this)
   {
      ///<summary>The name that <see cref="TypeBX.GetFullNameCompilable"/> gives the type that <paramref name="this"/> names.</summary>
      internal string GetFullNameCompilable()
      {
         //refactor: TypeBX.GetFullNameCompilable writes a Type's name by the same rules, and the two must always agree. This class
         //   belongs beside it, in Compze.Internals.SystemBX, which takes a new public class there.
         if(@this.IsArray)
         {
            var elementType = @this;
            var ranks = "";
            while(elementType.IsArray)
            {
               ranks += $"[{new string(',', elementType.GetArrayRank() - 1)}]";
               elementType = elementType.GetElementType();
            }

            return $"{elementType.GetFullNameCompilable()}{ranks}";
         }

         if(!@this.IsConstructedGenericType) return @this.FullName.ReplaceOrdinal("+", ".");

         var typeArguments = @this.GetGenericArguments();
         var genericTypeName = @this.GetGenericTypeDefinition().FullName.ReplaceOrdinal("+", ".").ReplaceOrdinal($"`{typeArguments.Length}", "");
         return $"{genericTypeName}<{string.Join(",", typeArguments.Select(it => it.GetFullNameCompilable()))}>";
      }
   }
}
