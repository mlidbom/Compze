using System.Runtime.CompilerServices;

namespace Compze.Abstractions.Serialization._internal;

///<summary>The lists the C# compiler makes for a collection expression that targets <see cref="IEnumerable{T}"/>,<br/>
/// <see cref="IReadOnlyCollection{T}"/> or <see cref="IReadOnlyList{T}"/>, such as <c>IReadOnlyList&lt;string&gt; Tags = ["a", "b"]</c>.<br/>
/// They are the one exception Compze's serializers make to writing a collection behind a declared type with its <c>$type</c>: written as<br/>
/// a plain array, they are read back as the list the declared interface is read back as, which holds the same items in the same order.</summary>
///<remarks>Nothing reading stored data could build them back: the compiler makes them in the assembly that holds the expression, which the<br/>
/// reading side may not have, and the type map refuses them an identity. They are recognized exactly, by the names and the shape the compiler<br/>
/// gives them, so that no other type is ever written without its <c>$type</c>. A compiler that makes them otherwise has them refused,<br/>
/// loudly, by the type map.</remarks>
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
}
