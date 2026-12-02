using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A struct whose values are kept in a private setter and a get-only auto-property reads back whole: each value is set in the<br/>
/// struct read, not in a copy of it.</summary>
public class When_serializing_a_struct_kept_in_private_members : SerializerTest
{
   [PCTSerializer] public void every_value_reads_back() =>
      DocumentSerializer.Deserialize<HoldsAStruct>(DocumentSerializer.Serialize(new HoldsAStruct(new KeptInPrivateMembers("食べる", 3))))
                        .Value.Must().Be(new KeptInPrivateMembers("食べる", 3));

   class HoldsAStruct(KeptInPrivateMembers value)
   {
      public KeptInPrivateMembers Value { get; } = value;
   }

   struct KeptInPrivateMembers
   {
      public KeptInPrivateMembers(string name, int count)
      {
         Name = name;
         Count = count;
      }

      public string Name { get; private set; }
      public int Count { get; }
   }
}
