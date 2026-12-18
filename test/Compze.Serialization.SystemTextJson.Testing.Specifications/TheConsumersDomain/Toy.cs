using JetBrains.Annotations;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

///<summary>A cat's toy: a type that sits in two places in a <see cref="CatSnapshot"/>, in its list of toys and as its favourite.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class Toy(string name, string? squeak)
{
   public string Name { get; } = name;
   public string? Squeak { get; } = squeak;
}
