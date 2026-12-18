using System.Text.Json.Serialization;
using Compze.Abstractions;
using Compze.Abstractions.Serialization;
using JetBrains.Annotations;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

///<summary>A <see cref="Cat"/>'s whole state, as a memory image state store keeps it. It no longer has the colour it once stored, keeps<br/>
/// <see cref="LivesLeft"/> under the name it had when it was stored, and computes <see cref="NameLength"/>, which it once stored.</summary>
[RemovedMembers("Colour"), UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class CatSnapshot(EntityId id, string name, string? nickname, Option<string> collar, IReadOnlyList<Toy> toys, Toy? favourite, int livesLeft)
{
   public EntityId Id { get; } = id;
   public string Name { get; } = name;
   public string? Nickname { get; } = nickname;
   public Option<string> Collar { get; } = collar;
   public IReadOnlyList<Toy> Toys { get; } = toys;
   public Toy? Favourite { get; } = favourite;
   [JsonPropertyName("Lives")] public int LivesLeft { get; } = livesLeft;
   public int NameLength => Name.Length;
}
