using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Compze.Abstractions._private;
using Compze.Contracts;

namespace Compze.Abstractions;

///<summary>Identifies one entity: a taggregate, a tentity, an entity nested in either, or any other <see cref="IEntity"/>, by a <see cref="Guid"/><br/>
/// that is never <see cref="Guid.Empty"/>. Two are equal when their <see cref="Value"/>s are.</summary>
///<remarks>Compze's three id types, this, <c>TessageId</c> and <c>EndpointId</c>, are sealed and unrelated, so an id of one kind can't be<br/>
/// passed, compared or stored as one of another.</remarks>
///<remarks>System.Text.Json writes it as its <see cref="Guid"/>'s string, as a value and as the key of a dictionary.</remarks>
[JsonConverter(typeof(EntityIdJsonConverter))]
[TypeConverter(typeof(EntityIdTypeConverter))]
public sealed class EntityId : IEquatable<EntityId>, IParsable<EntityId>
{
   ///<summary>The id of <paramref name="value"/>, which must not be <see cref="Guid.Empty"/>.</summary>
   public EntityId(Guid value) => Value = Argument.Assert(value != Guid.Empty).__(value);

   ///<summary>A new <see cref="EntityId"/>, of a new random <see cref="Guid"/>.</summary>
   public static EntityId New() => new(Guid.NewGuid());

   ///<summary>Reads an <see cref="EntityId"/> from the text of its <see cref="Guid"/>, including the text returned by <see cref="ToString"/>.</summary>
   ///<exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
   ///<exception cref="FormatException"><paramref name="text"/> is not a <see cref="Guid"/> or represents <see cref="Guid.Empty"/>.</exception>
   public static EntityId Parse(string text)
   {
      Argument.NotNull(text);
      if(!Guid.TryParse(text, out var value)) throw new FormatException($"'{text}' is not a valid Guid.");
      if(value == Guid.Empty) throw new FormatException("An EntityId cannot be the empty Guid.");
      return new EntityId(value);
   }

   ///<summary>Reads an <see cref="EntityId"/> from the text of its <see cref="Guid"/>.<br/>
   /// Returns <see langword="false"/> and sets <paramref name="id"/> to <see langword="null"/> for missing or invalid text, or for <see cref="Guid.Empty"/>.</summary>
   public static bool TryParse([NotNullWhen(true)] string? text, [MaybeNullWhen(false)] out EntityId id)
   {
      if(Guid.TryParse(text, out var value) && value != Guid.Empty)
      {
         id = new EntityId(value);
         return true;
      }

      id = null;
      return false;
   }

   static EntityId IParsable<EntityId>.Parse(string s, IFormatProvider? provider) => Parse(s);
   static bool IParsable<EntityId>.TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, [MaybeNullWhen(false)] out EntityId result) => TryParse(s, out result);

   public Guid Value { get; }

   public bool Equals(EntityId? other) => other is not null && other.Value == Value;
   public override bool Equals(object? obj) => obj is EntityId other && Equals(other);
   public override int GetHashCode() => Value.GetHashCode();

   ///<summary>The string of the <see cref="Value"/>.</summary>
   public override string ToString() => Value.ToString();

   public static bool operator ==(EntityId? left, EntityId? right) => Equals(left, right);
   public static bool operator !=(EntityId? left, EntityId? right) => !Equals(left, right);
}
