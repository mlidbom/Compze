using Compze.Internals.Serialization._private;
using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization;

///<summary>JSON that Compze's serializer wrote of a type map's types, read for what it holds: for checking that what an earlier build stored<br/>
/// still reads back with nothing lost, as Compze's serialization samples check it.</summary>
public interface IStoredJson
{
   //review-naming: IStoredJson, and its members WhatTheRewriteLost and MembersIn.

   ///<summary>The stored JSON of <paramref name="typeMap"/>'s types.</summary>
   ///<param name="typeMap">The types' identities, which the <c>$type</c>s of the JSON name.</param>
   ///<param name="isAnAbsenceOfAValue">Whether a value of a type, which its <c>$type</c> names, is an absence of a value, as Compze's<br/>
   /// <c>Option&lt;T&gt;.None</c> is: a member that holds one holds no value.</param>
   static IStoredJson Of(ITypeMap typeMap, Func<Type, bool> isAnAbsenceOfAValue) => new StoredJson(typeMap, isAnAbsenceOfAValue);

   ///<summary>A line for each member of <paramref name="stored"/>, JSON of a <paramref name="type"/>, that <paramref name="rewritten"/>, the<br/>
   /// JSON written again of what was read of it, lost: with what was stored and what came back.</summary>
   ///<remarks>No loss: member order and formatting; members stored as null; members only the rewritten JSON holds; and members the type of<br/>
   /// their object names as removed with <see cref="RemovedMembersAttribute"/>, which the reader skips on purpose. Items of arrays are<br/>
   /// compared in order, numbers by their value, and the <c>$type</c>s by the types they resolve to, so that a retired type id and the id of<br/>
   /// the type it is read as are the same.</remarks>
   IReadOnlyList<string> WhatTheRewriteLost(Type type, string stored, string rewritten);

   ///<summary>Each member <paramref name="json"/>, kept as a <paramref name="type"/>, holds, of the type it is a member of, wherever that type<br/>
   /// sits in it: as a member, in a collection, or behind an interface. A dictionary's keys are its data, not members.</summary>
   IReadOnlyList<StoredMember> MembersIn(Type type, string json);
}
