using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Compze.Abstractions.Serialization._internal;

///<summary>The lists the C# compiler makes for a collection expression that targets <see cref="IEnumerable{T}"/>,<br/>
/// <see cref="IReadOnlyCollection{T}"/> or <see cref="IReadOnlyList{T}"/>, such as <c>IReadOnlyList&lt;string&gt; Tags = ["a", "b"]</c>:<br/>
/// types of its own, and for an empty one, <c>[]</c>, the array <see cref="Array.Empty{T}"/> returns. Compze's serializer reads one back as<br/>
/// the <see cref="List{T}"/> of its items. Behind a collection interface that is read back as that list, such as the<br/>
/// <see cref="IReadOnlyList{T}"/> above, it writes one as it is, with no <c>$type</c>. Behind any other declared type, it writes one of the<br/>
/// compiler's own types as that list, with the list's <c>$type</c>.</summary>
///<remarks>Nothing reading stored data could build one back as itself: the compiler makes its types in the assembly that holds the<br/>
/// expression, which the reading side may not have, and the type map refuses them an identity. A <see cref="List{T}"/> holds the same items<br/>
/// in the same order. They are recognized exactly, by the names and the shape the compiler gives its types, and the empty array as the one<br/>
/// instance <see cref="Array.Empty{T}"/> returns, so that no other collection is ever written without its <c>$type</c>. A compiler that makes<br/>
/// them otherwise has its types refused, loudly, by the type map.</remarks>
static class CollectionExpressionLists
{
   static readonly HashSet<string> TheirGenericTypeDefinitionNames = ["<>z__ReadOnlyArray`1", "<>z__ReadOnlyList`1", "<>z__ReadOnlySingleElementList`1"];
   static readonly MethodInfo ArrayEmpty = typeof(Array).GetMethod(nameof(Array.Empty))!;

   ///<summary>Whether <paramref name="type"/> is one of the lists the compiler makes for a collection expression.</summary>
   internal static bool Include(Type type) =>
      type is { IsConstructedGenericType: true, DeclaringType: null }
   && type.GetGenericTypeDefinition() is var definition
   && string.IsNullOrEmpty(definition.Namespace)
   && TheirGenericTypeDefinitionNames.Contains(definition.Name)
   && definition.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false);

   ///<summary>The type of the <see cref="List{T}"/> that holds the items of a <paramref name="collectionExpressionList"/>, one of the types the<br/>
   /// compiler makes for a collection expression: the type it is read back as.</summary>
   internal static Type TheTypeOfTheListOfItsItems(Type collectionExpressionList) => typeof(List<>).MakeGenericType(collectionExpressionList.GetGenericArguments());

   ///<summary>The array the compiler makes for an empty collection expression, <c>[]</c>, that is read back as <paramref name="aList"/>, a<br/>
   /// <see cref="List{T}"/>: the one instance <see cref="Array.Empty{T}"/> returns for the list's item type.</summary>
   internal static Array TheEmptyOneReadBackAs(Type aList) => (Array)ArrayEmpty.MakeGenericMethod(aList.GetGenericArguments()).Invoke(null, null)!;

   ///<summary>The <see cref="List{T}"/> of the items of <paramref name="collectionExpressionList"/>, one of the lists the compiler makes for a<br/>
   /// collection expression, which it is written as where it is written with a <c>$type</c>.</summary>
   internal static IList TheListOfItsItems(object collectionExpressionList) =>
      (IList)Activator.CreateInstance(TheTypeOfTheListOfItsItems(collectionExpressionList.GetType()), collectionExpressionList)!;
}
