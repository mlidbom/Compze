using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Typermedia;
using Compze.Tests.Common;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Infrastructure.SystemBX;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>Looking up a taggregate by its id as another class its store keeps: the user, which the tevent store keeps, as a<br/>
/// <see cref="TestTaggregate"/>, and the vocab, which the memory image state store keeps, as a <see cref="StoredSentence"/>. For a typed<br/>
/// lookup, the class and the id together are the key, so each lookup finds nothing, as for an id that no store holds: what tries<br/>
/// finds none, and what requires the taggregate throws an <see cref="ArgumentOutOfRangeException"/>, which names the taggregate and both<br/>
/// classes.</summary>
public partial class Given_a_tevent_store_and_a_memory_image_state_store
{
   ///<summary>Whether <paramref name="thrown"/> is the <see cref="ArgumentOutOfRangeException"/> of a lookup that finds nothing, naming the<br/>
   /// taggregate <paramref name="id"/>, the <paramref name="heldClass"/> its store holds it as, and the <paramref name="requestedClass"/>.</summary>
   static bool IsTheNotFoundNamingTheTaggregateAndBothClasses(Exception? thrown, EntityId id, Type heldClass, Type requestedClass) =>
      thrown is ArgumentOutOfRangeException && NamesTheTaggregateAndBothClasses(thrown.Message, id, heldClass, requestedClass);

   bool IsTheNotFoundNamingTheUserAndBothClasses(Exception? thrown) => IsTheNotFoundNamingTheTaggregateAndBothClasses(thrown, _userId, typeof(User), typeof(TestTaggregate));

   bool IsTheNotFoundNamingTheVocabAndBothClasses(Exception? thrown) => IsTheNotFoundNamingTheTaggregateAndBothClasses(thrown, _vocabId, typeof(StoredVocab), typeof(StoredSentence));

   ///<summary>The history of the taggregate <paramref name="id"/>, as <typeparamref name="TTevent"/>s, as the tevent store's typermedia API gets it.</summary>
   IReadOnlyList<ITaggregateTevent<TTevent>> HistoryThroughTheTypermediaApi<TTevent>(EntityId id) where TTevent : class, ITaggregateTeventWithIdentity =>
      _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new TeventStoreApi().Tueries.GetHistory<TTevent>(id)).ToList());

   ///<summary>What each lookup by id found of the user as a <see cref="TestTaggregate"/>, and of the vocab as a <see cref="StoredSentence"/>,<br/>
   /// inside one unit of work: through the reader, the updater and a reference.</summary>
   sealed class WhatLookingUpBothAsAnotherClassFound
   {
      internal WhatLookingUpBothAsAnotherClassFound(Given_a_tevent_store_and_a_memory_image_state_store given, ITaggregateStoreUpdater taggregates)
      {
         TryingToGetTheUserFoundOne = given.Reader.TryGet(given._userId, out TestTaggregate? _);
         ThrownGettingTheUser = ExceptionBX.TryCatch(() => given.Reader.Get<TestTaggregate>(given._userId));
         ThrownReadingTheCurrentOfAReferenceToTheUser = ExceptionBX.TryCatch(() => _ = given.Reader.Reference<TestTaggregate>(given._userId).Current);
         TryingToGetTheUserForUpdateFoundOne = taggregates.TryGetForUpdate(given._userId, out TestTaggregate? _);
         ThrownGettingTheUserForUpdate = ExceptionBX.TryCatch(() => taggregates.GetForUpdate<TestTaggregate>(given._userId));

         TryingToGetTheVocabFoundOne = given.Reader.TryGet(given._vocabId, out StoredSentence? _);
         ThrownGettingTheVocab = ExceptionBX.TryCatch(() => given.Reader.Get<StoredSentence>(given._vocabId));
         ThrownReadingTheCurrentOfAReferenceToTheVocab = ExceptionBX.TryCatch(() => _ = given.Reader.Reference<StoredSentence>(given._vocabId).Current);
         TryingToGetTheVocabForUpdateFoundOne = taggregates.TryGetForUpdate(given._vocabId, out StoredSentence? _);
         ThrownGettingTheVocabForUpdate = ExceptionBX.TryCatch(() => taggregates.GetForUpdate<StoredSentence>(given._vocabId));
      }

      internal bool TryingToGetTheUserFoundOne { get; }
      internal Exception? ThrownGettingTheUser { get; }
      internal Exception? ThrownReadingTheCurrentOfAReferenceToTheUser { get; }
      internal bool TryingToGetTheUserForUpdateFoundOne { get; }
      internal Exception? ThrownGettingTheUserForUpdate { get; }

      internal bool TryingToGetTheVocabFoundOne { get; }
      internal Exception? ThrownGettingTheVocab { get; }
      internal Exception? ThrownReadingTheCurrentOfAReferenceToTheVocab { get; }
      internal bool TryingToGetTheVocabForUpdateFoundOne { get; }
      internal Exception? ThrownGettingTheVocabForUpdate { get; }
   }

   public partial class after_one_unit_of_work_adds_a_user_and_a_vocab
   {
      [PCT] public void trying_to_get_the_user_as_another_class_its_store_keeps_finds_none() => Reader.TryGet(_userId, out TestTaggregate? _).Must().BeFalse();

      [PCT] public void getting_the_user_as_another_class_its_store_keeps_throws_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() =>
         ExceptionBX.TryCatch(() => Reader.Get<TestTaggregate>(_userId)).Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);

      [PCT] public void the_Current_of_a_reference_to_the_user_as_another_class_its_store_keeps_throws_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() =>
         ExceptionBX.TryCatch(() => _ = Reader.Reference<TestTaggregate>(_userId).Current).Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);

      [PCT] public void the_CurrentIfPresent_of_a_reference_to_the_user_as_another_class_its_store_keeps_is_None() =>
         Reader.Reference<TestTaggregate>(_userId).CurrentIfPresent.Must().Satisfy(it => it is Option<TestTaggregate>.None);

      [PCT] public void getting_a_version_of_the_user_as_another_class_its_store_keeps_throws_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() =>
         ExceptionBX.TryCatch(() => TeventStoreReader.GetReadonlyCopyOfVersion<TestTaggregate>(_userId, 1)).Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);

      [PCT] public void the_typermedia_API_gets_the_history_of_the_user_as_its_own_tevents() =>
         HistoryThroughTheTypermediaApi<IUserTevent>(_userId).Select(it => it.Tevent.GetType().Name).Must().SequenceEqual([nameof(UserRegistered)]);

      [PCT] public void the_typermedia_API_gets_no_history_of_the_user_as_the_tevents_of_another_class_its_store_keeps() =>
         HistoryThroughTheTypermediaApi<ITestTaggregateTevent>(_userId).Must().BeEmpty();

      [PCT] public void trying_to_get_the_vocab_as_another_class_its_store_keeps_finds_none() => Reader.TryGet(_vocabId, out StoredSentence? _).Must().BeFalse();

      [PCT] public void getting_the_vocab_as_another_class_its_store_keeps_throws_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() =>
         ExceptionBX.TryCatch(() => Reader.Get<StoredSentence>(_vocabId)).Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);

      [PCT] public void the_Current_of_a_reference_to_the_vocab_as_another_class_its_store_keeps_throws_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() =>
         ExceptionBX.TryCatch(() => _ = Reader.Reference<StoredSentence>(_vocabId).Current).Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);

      [PCT] public void the_CurrentIfPresent_of_a_reference_to_the_vocab_as_another_class_its_store_keeps_is_None() =>
         Reader.Reference<StoredSentence>(_vocabId).CurrentIfPresent.Must().Satisfy(it => it is Option<StoredSentence>.None);

      ///<summary>Each lookup reads what the unit of work hasn't got: the user's history, and the vocab as last committed.</summary>
      public class and_a_second_unit_of_work_looks_both_up_as_another_class_their_stores_keep : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly WhatLookingUpBothAsAnotherClassFound _found;

         public and_a_second_unit_of_work_looks_both_up_as_another_class_their_stores_keep() =>
            _found = _container.ExecuteUnitOfWork(unitOfWork => new WhatLookingUpBothAsAnotherClassFound(this, unitOfWork.TaggregateStoreUpdater()));

         [PCT] public void trying_to_get_the_user_found_none() => _found.TryingToGetTheUserFoundOne.Must().BeFalse();
         [PCT] public void getting_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.ThrownGettingTheUser.Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.ThrownReadingTheCurrentOfAReferenceToTheUser.Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);
         [PCT] public void trying_to_get_the_user_for_update_found_none() => _found.TryingToGetTheUserForUpdateFoundOne.Must().BeFalse();
         [PCT] public void getting_the_user_for_update_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.ThrownGettingTheUserForUpdate.Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);

         [PCT] public void trying_to_get_the_vocab_found_none() => _found.TryingToGetTheVocabFoundOne.Must().BeFalse();
         [PCT] public void getting_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.ThrownGettingTheVocab.Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.ThrownReadingTheCurrentOfAReferenceToTheVocab.Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);
         [PCT] public void trying_to_get_the_vocab_for_update_found_none() => _found.TryingToGetTheVocabForUpdateFoundOne.Must().BeFalse();
         [PCT] public void getting_the_vocab_for_update_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.ThrownGettingTheVocabForUpdate.Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);
      }

      ///<summary>Each lookup reads the unit of work's own instance of the user and of the vocab.</summary>
      public class and_a_second_unit_of_work_gets_both_for_update_and_then_looks_them_up_as_another_class_their_stores_keep : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly WhatLookingUpBothAsAnotherClassFound _found;

         public and_a_second_unit_of_work_gets_both_for_update_and_then_looks_them_up_as_another_class_their_stores_keep() =>
            _found = _container.ExecuteUnitOfWork(unitOfWork =>
            {
               var taggregates = unitOfWork.TaggregateStoreUpdater();
               taggregates.GetForUpdate<User>(_userId);
               taggregates.GetForUpdate<StoredVocab>(_vocabId);
               return new WhatLookingUpBothAsAnotherClassFound(this, taggregates);
            });

         [PCT] public void trying_to_get_the_user_found_none() => _found.TryingToGetTheUserFoundOne.Must().BeFalse();
         [PCT] public void getting_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.ThrownGettingTheUser.Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.ThrownReadingTheCurrentOfAReferenceToTheUser.Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);
         [PCT] public void trying_to_get_the_user_for_update_found_none() => _found.TryingToGetTheUserForUpdateFoundOne.Must().BeFalse();
         [PCT] public void getting_the_user_for_update_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.ThrownGettingTheUserForUpdate.Must().Satisfy(IsTheNotFoundNamingTheUserAndBothClasses);

         [PCT] public void trying_to_get_the_vocab_found_none() => _found.TryingToGetTheVocabFoundOne.Must().BeFalse();
         [PCT] public void getting_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.ThrownGettingTheVocab.Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.ThrownReadingTheCurrentOfAReferenceToTheVocab.Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);
         [PCT] public void trying_to_get_the_vocab_for_update_found_none() => _found.TryingToGetTheVocabForUpdateFoundOne.Must().BeFalse();
         [PCT] public void getting_the_vocab_for_update_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.ThrownGettingTheVocabForUpdate.Must().Satisfy(IsTheNotFoundNamingTheVocabAndBothClasses);
      }
   }
}
