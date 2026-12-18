using Compze.Abstractions;
using Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications;

public class When_a_stored_member_holds_no_value_in_any_sample : Given_the_serialization_samples_of_a_consumers_stores
{
   static readonly EntityId Felix = new(Guid.Parse("c3e8f1a2-5b7d-4c9e-8a1f-2d6b9e0c4a73"));
   static readonly Toy AToy = new("yarn", squeak: "eek");

   public class as_the_cats_nickname_is_null : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_the_cats_nickname_is_null() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: null, collar: "blue", toys: [AToy], favourite: AToy, livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member() => _failure.Must().Contain("Members no sample holds a value in").Contain("CatSnapshot.Nickname: at Nickname of the Snapshot stored as cat");
   }

   public class as_the_cats_collar_is_an_option_holding_none : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_the_cats_collar_is_an_option_holding_none() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: "Fe", collar: Option.None, toys: [AToy], favourite: AToy, livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member() => _failure.Must().Contain("CatSnapshot.Collar: at Collar");
   }

   public class as_the_cats_toys_are_an_empty_list : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_the_cats_toys_are_an_empty_list() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: "Fe", collar: "blue", toys: [], favourite: AToy, livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member() => _failure.Must().Contain("CatSnapshot.Toys: at Toys");
   }

   public class as_a_toys_squeak_is_filled_in_the_list_of_toys_alone : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_a_toys_squeak_is_filled_in_the_list_of_toys_alone() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: "Fe", collar: "blue", toys: [AToy], favourite: new Toy("bone", squeak: null), livesLeft: 7));

      [XF] public void the_check_counts_the_member_of_the_toy_as_holding_a_value_wherever_a_toy_sits() =>
         _failure.Must().NotContain("Members no sample holds a value in");
   }

   public class as_no_toy_squeaks_anywhere : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_no_toy_squeaks_anywhere() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: "Fe", collar: "blue", toys: [new Toy("yarn", squeak: null)], favourite: new Toy("bone", squeak: null), livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member_of_the_toy() => _failure.Must().Contain("Toy.Squeak: at ");
   }
}
