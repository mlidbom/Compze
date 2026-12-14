using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>An at-least-once tommand for a step outside the domain database, numbered as the specification sends them. One made by<br/>
/// <see cref="WhichNoEndpointCanDeserialize"/> fails every deserialization, as a body that the receiving endpoint's version of the<br/>
/// tommand's type can't read would.</summary>
public sealed class OutsideStep(int number) : IAtLeastOnceTommand
{
   bool _noEndpointCanDeserializeIt;

   ///<summary>A step numbered <paramref name="number"/> that no endpoint can deserialize: each deserialization fails with an<br/>
   /// <see cref="IntentionalDeserializationFailureException"/>.</summary>
   public static OutsideStep WhichNoEndpointCanDeserialize(int number) => new(number) { _noEndpointCanDeserializeIt = true };

   public int Number { get; } = number;
   public TessageId Id { get; } = TessageId.New();

   ///<summary>Whether no endpoint can deserialize the step. Deserializing sets it, which is where such a step fails.</summary>
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public bool NoEndpointCanDeserializeIt
   {
      get => _noEndpointCanDeserializeIt;
      set => _noEndpointCanDeserializeIt = value ? throw IntentionalDeserializationFailureException.OfATommandNoEndpointCanDeserialize() : value;
   }
}
