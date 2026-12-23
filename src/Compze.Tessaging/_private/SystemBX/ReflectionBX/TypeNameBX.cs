using System.Reflection.Metadata;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.SystemBX;

namespace Compze.Tessaging._private.SystemBX.ReflectionBX;

///<summary>Extensions of <see cref="TypeName"/>, a type's name parsed without loading the type, which needn't exist.</summary>
static class TypeNameBX
{
   extension(TypeName @this)
   {
      ///<summary>The name that <see cref="TypeBX.GetFullNameCompilable"/> gives the type that <paramref name="this"/> names.</summary>
      internal string GetFullNameCompilable()
      {
         if(@this.IsArray) return $"{@this.GetElementType().GetFullNameCompilable()}[{new string(',', @this.GetArrayRank() - 1)}]";
         if(!@this.IsConstructedGenericType) return @this.FullName.ReplaceOrdinal("+", ".");

         var typeArguments = @this.GetGenericArguments();
         var genericTypeName = @this.GetGenericTypeDefinition().FullName.ReplaceOrdinal("+", ".").ReplaceOrdinal($"`{typeArguments.Length}", "");
         return $"{genericTypeName}<{string.Join(",", typeArguments.Select(it => it.GetFullNameCompilable()))}>";
      }
   }
}
