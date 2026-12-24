using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing.Specifications.TheConsumersStores;

namespace Compze.Serialization.Testing.Specifications;

///<summary>What the check does when the stores that the specification declares aren't those its samples and its listed values are of.</summary>
public class When_the_declared_stores_are_not_those_of_the_samples : Given_the_serialization_samples_of_a_consumers_stores
{
   [XF] public void declaring_no_store_is_rejected() =>
      Invoking(() => CreateSamplesOf(_ => {})).Must().Throw<ArgumentException>().Which.Message.Must().Contain("No store is declared");

   [XF] public void declaring_a_store_twice_is_rejected_naming_its_kind_of_sample() =>
      Invoking(() => CreateSamplesOf(stores => stores.ChoreQueue().ChoreQueue())).Must().Throw<ArgumentException>().Which.Message.Must().Contain("Chore");

   [XF] public void listing_a_value_of_a_store_that_is_not_declared_is_rejected_naming_its_kind_of_sample() =>
      Invoking(() => CreateSamplesOf(stores => stores.CatStore()).Chore(FeedingTomFish))
        .Must().Throw<ArgumentException>().Which.Message.Must().Contain("no store of Chores is declared");

   public class after_the_samples_of_every_store_are_stored : When_the_declared_stores_are_not_those_of_the_samples
   {
      public after_the_samples_of_every_store_are_stored() => GetCheckFailureMessage();

      public class and_only_the_cat_store_is_declared : after_the_samples_of_every_store_are_stored
      {
         readonly string _failure;

         public and_only_the_cat_store_is_declared() =>
            _failure = Invoking(() => CreateSamplesOf(stores => stores.CatStore()).Cat("cat", TomsSnapshot).AssertEachReadsBack())
                      .Must().Throw<Exception>().Which.Message;

         [XF] public void the_check_fails_naming_each_sample_of_a_store_that_is_not_declared() =>
            _failure.Must().Contain("Chores/FeedTheCat.").Contain("Chores/TakeTheCatToTheVet.").Contain("no store of Chores is declared");

         [XF] public void the_snapshots_sample_reads_back() => _failure.Must().NotContain("Snapshots/cat.");

         [XF] public void no_value_is_required_of_a_class_that_only_the_other_stores_persist() =>
            _failure.Must().NotContain("with no value listed");
      }
   }

   public class and_a_store_is_declared_of_whose_classes_no_value_is_listed : When_the_declared_stores_are_not_those_of_the_samples
   {
      readonly string _failure;

      public and_a_store_is_declared_of_whose_classes_no_value_is_listed() =>
         _failure = Invoking(() => CreateSamplesOf(stores => stores.ChoreQueue()).AssertEachReadsBack())
                   .Must().Throw<Exception>().Which.Message;

      [XF] public void the_check_fails_naming_each_class_with_the_kind_of_sample_it_lacks() =>
         _failure.Must().Contain($"{typeof(FeedTheCat).FullName}, as a Chore").Contain($"{typeof(TakeTheCatToTheVet).FullName}, as a Chore");

      [XF] public void it_requires_no_value_of_the_class_of_a_store_that_is_not_declared() => _failure.Must().NotContain(typeof(Cat).FullName!);
   }
}
