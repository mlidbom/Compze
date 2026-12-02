using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions.Serialization;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Refuses a stored member that the type has no member for, so that what it holds is never lost without a word. The failure names<br/>
/// the member, the type, and the <see cref="RemovedMembersAttribute"/> that would have it skipped.</summary>
///<remarks>System.Text.Json's own refusal, <c>JsonUnmappedMemberHandling.Disallow</c>, names neither the attribute nor any way around it. So<br/>
/// each object contract gets an extension data property, which System.Text.Json hands each member it can't map, of a dictionary that refuses<br/>
/// every member added to it. A type with an extension data property of its own keeps it, and takes in what it doesn't have.</remarks>
static class RefuseMembersTheTypeDoesntHave
{
   const string NameNoStoredMemberHas = "Compze: the members this type doesn't have";

   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object || typeInfo.Properties.Any(it => it.IsExtensionData)) return;

      var membersRefused = typeof(MembersRefused<>).MakeGenericType(typeInfo.Type);
      var theRefusal = membersRefused.GetField(nameof(MembersRefused<>.OfTheType), BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null);
      var refusal = typeInfo.CreateJsonPropertyInfo(membersRefused, NameNoStoredMemberHas);
      refusal.IsExtensionData = true;
      refusal.Get = _ => theRefusal;
      refusal.Set = (_, _) => {};
      typeInfo.Properties.Add(refusal);
   }

   ///<summary>Refuses each member System.Text.Json adds to it, as one that <typeparamref name="TType"/> doesn't have. System.Text.Json adds<br/>
   /// to <see cref="OfTheType"/> for an object it builds before reading its members, and to one it makes itself for an object it reads<br/>
   /// through its constructor.</summary>
   sealed class MembersRefused<TType> : Dictionary<string, JsonElement>, IDictionary<string, JsonElement>
   {
      internal static readonly MembersRefused<TType> OfTheType = new();

      JsonElement IDictionary<string, JsonElement>.this[string member] { get => this[member]; set => throw Refused(member); }

      void IDictionary<string, JsonElement>.Add(string member, JsonElement value) => throw Refused(member);

      static JsonException Refused(string member) => new(RemovedMembersAttribute.WhyAStoredMemberCantBeRead(typeof(TType), member));
   }
}
