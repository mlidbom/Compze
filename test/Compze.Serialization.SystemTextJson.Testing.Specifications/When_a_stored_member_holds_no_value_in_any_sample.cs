using Compze.Abstractions;
using Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications;

public class When_a_stored_member_holds_no_value_in_any_sample : Given_the_serialization_samples_of_a_consumers_stores
{
   static readonly EntityId Felix = new(Guid.Parse("c3e8f1a2-5b7d-4c9e-8a1f-2d6b9e0c4a73"));

   public class as_the_cats_nickname_is_null : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_the_cats_nickname_is_null() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: null, collar: "blue", toys: ["mouse"], livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member() => _failure.Must().Contain("Members no sample holds a value in").Contain("Snapshot stored as cat: Nickname");
   }

   public class as_the_cats_collar_is_an_option_holding_none : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_the_cats_collar_is_an_option_holding_none() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: "Fe", collar: Option.None, toys: ["mouse"], livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member() => _failure.Must().Contain("Snapshot stored as cat: Collar");
   }

   public class as_the_cats_toys_are_an_empty_list : When_a_stored_member_holds_no_value_in_any_sample
   {
      readonly string _failure;

      public as_the_cats_toys_are_an_empty_list() =>
         _failure = TheFailureOfTheCheck(cat: new CatSnapshot(Felix, "Felix", nickname: "Fe", collar: "blue", toys: [], livesLeft: 7));

      [XF] public void the_check_fails_naming_the_member() => _failure.Must().Contain("Snapshot stored as cat: Toys");
   }
}
