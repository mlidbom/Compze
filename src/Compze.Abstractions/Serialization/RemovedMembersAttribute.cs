using System.Reflection;

namespace Compze.Abstractions.Serialization;

///<summary>Names the members a type no longer has, which what Compze stored of it may still hold. Compze's serializers skip a stored member<br/>
/// of such a name when they read the type, where they would otherwise refuse it.</summary>
///<remarks>Compze's serializers read strictly: a stored member that the type has no member for fails the read, naming it. So data is never<br/>
/// lost without a word, as it would be if a member were stored under a name the type misspells, or in another letter case. Removing a member<br/>
/// from a type whose instances are stored is the one case where such members are expected: name them with this attribute.<br/>
/// <c>[RemovedMembers("Discount")] public class OrderSnapshot { … }</c></remarks>
///<remarks>A type also skips the members its base types name as removed. Naming a member the type still has fails, the first time Compze's<br/>
/// serializer meets the type.</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true)]
public sealed class RemovedMembersAttribute : Attribute
{
   //review-naming: RemovedMembers, the working name Magnus agreed to on topic 7 (2026-12-01), for a public type of an alpha package.

   ///<summary>Names the members the type no longer has, by the names they were stored under.</summary>
   public RemovedMembersAttribute(params string[] names) => Names = names;

   ///<summary>The names the removed members were stored under.</summary>
   public IReadOnlyList<string> Names { get; }

   ///<summary>The names of the members that <paramref name="type"/> and its base types name as removed.</summary>
   internal static IReadOnlySet<string> NamesRemovedFrom(Type type) =>
      type.GetCustomAttributes<RemovedMembersAttribute>(inherit: true).SelectMany(it => it.Names).ToHashSet();
}
