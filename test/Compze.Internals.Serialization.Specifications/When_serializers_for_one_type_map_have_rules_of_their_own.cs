using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using JetBrains.Annotations;

namespace Compze.Internals.Serialization.Specifications;

///<summary>Serializers for one type map share what they build for it, such as their System.Text.Json options, and still each writes by<br/>
/// its own rules: a value one serializer has written with no rules of its own is then written by another, whose rule leaves a member out.</summary>
public class When_serializers_for_one_type_map_have_rules_of_their_own : SerializerTest
{
   readonly string _byTheSerializerWithNoRulesOfItsOwn;
   readonly string _byTheSerializerThatLeavesOutTheVersion;

   public When_serializers_for_one_type_map_have_rules_of_their_own()
   {
      var parcel = new VersionedParcel { Contents = "books", Version = 2 };
      _byTheSerializerWithNoRulesOfItsOwn = Serializer.Serialize(parcel);
      _byTheSerializerThatLeavesOutTheVersion = ICompzeSerializer.For(TypeMap, LeaveOutTheVersion).Serialize(parcel);
   }

   [XF] public void the_serializer_with_no_rules_of_its_own_writes_the_version() => _byTheSerializerWithNoRulesOfItsOwn.Must().Contain("\"Version\": 2");

   [XF] public void the_serializer_whose_rule_leaves_it_out_leaves_it_out() =>
      _byTheSerializerThatLeavesOutTheVersion.Must().Satisfy(it => !it.Contains("Version", StringComparison.Ordinal) && it.Contains("books", StringComparison.Ordinal));

   static void LeaveOutTheVersion(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;

      for(var index = typeInfo.Properties.Count - 1; index >= 0; index--)
         if(typeInfo.Properties[index].AttributeProvider is MemberInfo { Name: nameof(VersionedParcel.Version) })
            typeInfo.Properties.RemoveAt(index);
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class VersionedParcel
   {
      public string Contents { get; set; } = "";
      public int Version { get; set; }
   }
}
