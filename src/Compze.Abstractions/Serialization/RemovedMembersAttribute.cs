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
   ///<summary>Names the members the type no longer has, by the names they were stored under.</summary>
   public RemovedMembersAttribute(params string[] names) => Names = names;

   ///<summary>The names the removed members were stored under.</summary>
   public IReadOnlyList<string> Names { get; }

   ///<summary>The names of the members that <paramref name="type"/> and its base types name as removed.</summary>
   internal static IReadOnlySet<string> NamesRemovedFrom(Type type) =>
      type.GetCustomAttributes<RemovedMembersAttribute>(inherit: true).SelectMany(it => it.Names).ToHashSet();

   ///<summary>Why Compze's serializers refuse to read the stored <paramref name="member"/> into a <paramref name="type"/>, which has no member of<br/>
   /// that name, and how to have it skipped instead.</summary>
   internal static string WhyAStoredMemberCantBeRead(Type type, string member) =>
      $"A {type.FullName} has no member {member}, so the stored value of {member} would be lost. If {type.Name} no longer has {member} on "
    + $"purpose, name it on the type to have it skipped: [RemovedMembers(\"{member}\")]";
}
