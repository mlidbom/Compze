using System.Collections;
using System.Runtime.CompilerServices;

namespace Compze.Abstractions.Serialization._internal;

///<summary>The lists the C# compiler makes for a collection expression that targets <see cref="IEnumerable{T}"/>,<br/>
/// <see cref="IReadOnlyCollection{T}"/> or <see cref="IReadOnlyList{T}"/>, such as <c>IReadOnlyList&lt;string&gt; Tags = ["a", "b"]</c>.<br/>
/// Compze's serializer reads one back as the <see cref="List{T}"/> of its items. Behind a collection interface that is read back as that<br/>
/// list, such as the <see cref="IReadOnlyList{T}"/> above, it writes one as it is, with no <c>$type</c>. Behind any other declared type, it<br/>
/// writes one as that list, with the list's <c>$type</c>.</summary>
///<remarks>Nothing reading stored data could build one back as itself: the compiler makes them in the assembly that holds the expression,<br/>
/// which the reading side may not have, and the type map refuses them an identity. A <see cref="List{T}"/> holds the same items in the same<br/>
/// order. They are recognized exactly, by the names and the shape the compiler gives them, so that no other type is ever written without<br/>
/// its <c>$type</c>. A compiler that makes them otherwise has them refused, loudly, by the type map.</remarks>
static class CollectionExpressionLists
{
   static readonly HashSet<string> TheirGenericTypeDefinitionNames = ["<>z__ReadOnlyArray`1", "<>z__ReadOnlyList`1", "<>z__ReadOnlySingleElementList`1"];

   ///<summary>Whether <paramref name="type"/> is one of the lists the compiler makes for a collection expression.</summary>
   internal static bool Include(Type type) =>
      type is { IsConstructedGenericType: true, DeclaringType: null }
   && type.GetGenericTypeDefinition() is var definition
   && string.IsNullOrEmpty(definition.Namespace)
   && TheirGenericTypeDefinitionNames.Contains(definition.Name)
   && definition.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false);

   ///<summary>The <see cref="List{T}"/> of the items of <paramref name="collectionExpressionList"/>, one of the lists the compiler makes for a<br/>
   /// collection expression, which it is written as where it is written with a <c>$type</c>.</summary>
   internal static IList TheListOfItsItems(object collectionExpressionList) =>
      (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(collectionExpressionList.GetType().GetGenericArguments()), collectionExpressionList)!;
}
