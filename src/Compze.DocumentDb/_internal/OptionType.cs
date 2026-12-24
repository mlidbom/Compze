using Compze.Abstractions;

namespace Compze.DocumentDb._internal;

///<summary>What a migration of stored data needs to know of a type that may be an <see cref="Option{T}"/>.</summary>
static class OptionType
{
   ///<summary>Whether a value of <paramref name="type"/> is an absence of a value: an <see cref="Option{T}.None"/>. A member of a stored value<br/>
   /// that holds one holds no value, as a migration of the stored data compares what it rewrote with what was stored.</summary>
   internal static bool IsNone(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Option<>.None);
}
