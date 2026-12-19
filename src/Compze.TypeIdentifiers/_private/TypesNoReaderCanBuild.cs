using System.Runtime.CompilerServices;
using Compze.TypeIdentifiers._private.SystemBX.ReflectionBX;

namespace Compze.TypeIdentifiers._private;

///<summary>The types the type map refuses an identity, because nothing reading stored data could build them back from it: the types the<br/>
/// compiler makes, such as an anonymous type, a closure, the sequence of a <c>yield</c> method or the list a collection expression builds,<br/>
/// the non-public types of .NET's own, such as the sequence of a LINQ query, and a generic type's or method's parameter, such as the<br/>
/// <c>T</c> of a <c>List&lt;T&gt;</c> constructed with it.</summary>
///<remarks>A compiler-made type's name may change with any build, and it lives in the assembly that made it, which the reading side may not<br/>
/// have. A non-public type of .NET's own, such as LINQ's iterators, has a name every reader can resolve, but no way to be built from its<br/>
/// items. Given an identity, either would be stored, and fail only when read. A generic type's or method's parameter is no type a value<br/>
/// can have, and has no name to store.</remarks>
static class TypesNoReaderCanBuild
{
   ///<summary>Why nothing reading stored data could build <paramref name="type"/>, or one of the types it is made of, such as an array's<br/>
   /// items or a generic type's arguments; or null when something could.</summary>
   internal static string? WhyNothingCouldBuild(Type type)
   {
      foreach(var part in TheTypesItIsMadeOf(type))
      {
         if(part.IsGenericParameter)
            return $"{part.Name} is a generic type's or method's parameter, not a type a value can have, so nothing reading stored data could build it. "
                 + "Construct the generic type with the type of the values instead.";
         if(IsMadeByTheCompiler(part))
            return $"A {part.FullName} is made by the compiler, so nothing reading stored data could build it: its name may change with any build, and it lives in "
                 + $"the assembly that made it, {part.Assembly.GetName().Name}. Store a type of your own instead, or, for a collection, a List<T> or an array.";
         if(IsANonPublicTypeOfDotNetsOwn(part))
            return $"A {part.FullName} is one of .NET's non-public types, such as the sequence of a LINQ query, so nothing reading stored data could build it. "
                 + "Store its items instead, such as with ToList().";
      }
      return null;
   }

   static IEnumerable<Type> TheTypesItIsMadeOf(Type type) =>
      type.IsArray ? TheTypesItIsMadeOf(type.GetElementType()!)
      : type.IsConstructedGenericType ? [type.GetGenericTypeDefinition(), ..type.GetGenericArguments().SelectMany(TheTypesItIsMadeOf)]
      : [type];

   static bool IsMadeByTheCompiler(Type type) => TheTypeAndTheTypesDeclaringIt(type).Any(it => it.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false));

   static bool IsANonPublicTypeOfDotNetsOwn(Type type) => !type.IsVisible && TypeMapBuilder.MicrosoftPublicKeyTokens.Contains(type.Assembly.PublicKeyTokenString);

   static IEnumerable<Type> TheTypeAndTheTypesDeclaringIt(Type type)
   {
      for(var current = type; current != null; current = current.DeclaringType) yield return current;
   }
}
