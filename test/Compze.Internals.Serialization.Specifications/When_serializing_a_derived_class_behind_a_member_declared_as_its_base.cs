using JetBrains.Annotations;
using static Compze.Must.MustActions;

namespace Compze.Internals.Serialization.Specifications;

///<summary>A value of a derived class behind a member declared as its base class needs its <c>$type</c> to be read back as its own type, which<br/>
/// only a mapped type can have: a mapped one is written with it, and an unmapped one is refused when written, rather than written as its base<br/>
/// class and read back as one. A value of the declared class itself is written with no <c>$type</c>.</summary>
public class When_serializing_a_derived_class_behind_a_member_declared_as_its_base : SerializerTest
{
   [XF] public void that_is_not_mapped_it_is_refused_when_written_saying_so() =>
      Invoking(() => Serializer.Serialize(new HoldsAPet { Pet = new UnmappedCat { Name = "Tama", Lives = 9 } }))
        .Must().Throw<Exception>()
        .Which.ToString().Must().Satisfy(it => it.Contains("UnmappedCat", StringComparison.Ordinal) && it.Contains("is not mapped", StringComparison.Ordinal));

   public class that_is_mapped : When_serializing_a_derived_class_behind_a_member_declared_as_its_base
   {
      const string AsWritten = """
                               {
                                 "AToy": {
                                   "Name": "Teddy"
                                 },
                                 "ABall": {
                                   "$type": "fc967965-cab8-466c-b090-b0d9b3555708, 0",
                                   "Name": "Bouncy"
                                 },
                                 "Toys": [
                                   {
                                     "Name": "Kendama"
                                   },
                                   {
                                     "$type": "fc967965-cab8-466c-b090-b0d9b3555708, 0",
                                     "Name": "Temari"
                                   }
                                 ],
                                 "ToysByOwner": {
                                   "Hanako": {
                                     "$type": "fc967965-cab8-466c-b090-b0d9b3555708, 0",
                                     "Name": "Kemari"
                                   }
                                 }
                               }
                               """;

      [XF] public void only_the_values_of_the_derived_class_are_written_with_its_type_id_also_in_collections() => Serializer.Serialize(HoldsToys.Create()).Must().Be(AsWritten);

      [XF] public void what_was_read_back_holds_what_was_written() => Serializer.Deserialize<HoldsToys>(AsWritten).Must().DeepEqual(HoldsToys.Create());
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class Pet
   {
      public string Name { get; set; } = "";
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class UnmappedCat : Pet
   {
      public int Lives { get; set; }
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class Toy
   {
      public string Name { get; set; } = "";
   }

   public class MappedBall : Toy;

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsToys
   {
      internal static HoldsToys Create() => new()
                                            {
                                               AToy = new Toy { Name = "Teddy" },
                                               ABall = new MappedBall { Name = "Bouncy" },
                                               Toys = new List<Toy> { new() { Name = "Kendama" }, new MappedBall { Name = "Temari" } },
                                               ToysByOwner = new Dictionary<string, Toy> { ["Hanako"] = new MappedBall { Name = "Kemari" } }
                                            };

      public Toy? AToy { get; set; }
      public Toy? ABall { get; set; }
      public IReadOnlyList<Toy> Toys { get; set; } = [];
      public IReadOnlyDictionary<string, Toy> ToysByOwner { get; set; } = new Dictionary<string, Toy>();
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsAPet
   {
      public Pet? Pet { get; set; }
   }
}
