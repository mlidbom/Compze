using System.Text.Json.Serialization.Metadata;
using Compze.Internals.Serialization._private;
using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization;

///<summary>Compze's serializer: writes a consumer's types as JSON, and reads them back, as everything Compze keeps or sends of them is written.<br/>
/// A Compze component that keeps or sends a consumer's types, such as a store, builds its serializer on it.</summary>
///<remarks>What it gives that System.Text.Json alone doesn't:<br/>
/// <b>Free renames:</b> a value written where a base type or an interface is declared is written with its <c>$type</c>: the <see cref="TypeId"/><br/>
/// the <see cref="ITypeMap"/> gives its type, never its .NET name.<br/>
/// <b>Domain types as they are:</b> private setters, get-only auto-properties and non-public constructors, with no attributes on the types.<br/>
/// <b>Nothing lost without a word:</b> a stored member the type has no member for fails the read, naming it, unless the type names it as<br/>
/// removed with <see cref="RemovedMembersAttribute"/>.</remarks>
///<remarks>What a serializer builds for a type, its contract, is built once for each <see cref="ITypeMap"/> and set of rules, and shared by<br/>
/// every serializer of them, for as long as the type map is used.</remarks>
public interface ICompzeSerializer
{
   //review-naming: ICompzeSerializer, "Compze's serializer" in the docs. Not a bare ISerializer, which consumers' code is full of.

   ///<summary>A serializer of <paramref name="typeMap"/>'s types.</summary>
   ///<param name="typeMap">The types' identities, which a value written with its <c>$type</c> is written and read by.</param>
   ///<param name="rules">Changes a component makes to the contract of each type it writes, applied after the rules that leave members out<br/>
   /// and before those that bind what is left, as the tevent store leaves out what it keeps in columns of its own. A rule is the same as<br/>
   /// another when it is the same method of the same object, so that serializers with the same rules share what they build.</param>
   static ICompzeSerializer For(ITypeMap typeMap, params Action<JsonTypeInfo>[] rules) => new CompzesSystemTextJsonSerializer(typeMap, rules);

   ///<summary>A serializer of <paramref name="typeMap"/>'s types that skips a stored member the type doesn't have, where <see cref="For"/>'s<br/>
   /// refuses it: for what another process may have written with a newer version of a type, such as a tevent it published.</summary>
   static ICompzeSerializer SkippingUnknownMembers(ITypeMap typeMap) => CompzesSystemTextJsonSerializer.SkippingUnknownMembers(typeMap);

   ///<summary>The JSON of <paramref name="value"/>, written as its own type.</summary>
   string Serialize(object value);

   ///<summary>The JSON of <paramref name="value"/>, written as a <paramref name="declaredType"/>: with its <c>$type</c> when it is of a type<br/>
   /// derived from it.</summary>
   string Serialize(object value, Type declaredType);

   ///<summary>What <see cref="Serialize(object,Type)"/> writes, in UTF-8 without a byte order mark, with no .NET string between the<br/>
   /// serializer and the bytes.</summary>
   byte[] SerializeToUtf8(object value, Type declaredType);

   ///<summary>The <paramref name="type"/> that <paramref name="json"/> holds, or null for JSON that holds null.</summary>
   object? Deserialize(Type type, string json);

   ///<summary>The <typeparamref name="TValue"/> that <paramref name="json"/> holds.</summary>
   TValue Deserialize<TValue>(string json) => (TValue)Deserialize(typeof(TValue), json)!;

   ///<summary>The <paramref name="type"/> that <paramref name="utf8"/>, JSON in UTF-8 without a byte order mark, holds, or null for JSON that<br/>
   /// holds null.</summary>
   object? DeserializeFromUtf8(Type type, ReadOnlySpan<byte> utf8);
}
