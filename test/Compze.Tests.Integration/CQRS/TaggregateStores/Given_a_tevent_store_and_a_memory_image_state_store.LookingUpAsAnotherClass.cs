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

///<summary>Looking up a taggregate by its id as another class its store persists: the user, which the tevent store persists, as a<br/>
/// <see cref="TestTaggregate"/>, and the vocab, which the memory image state store persists, as a <see cref="StoredSentence"/>. For a typed<br/>
/// lookup, the class and the id together are the key, so each lookup finds nothing, as for an id that no store holds: what tries<br/>
/// finds none, and what requires the taggregate throws an <see cref="ArgumentOutOfRangeException"/>, which names the taggregate and both<br/>
/// classes.</summary>
public partial class Given_a_tevent_store_and_a_memory_image_state_store
{
   ///<summary>Whether <paramref name="thrown"/> is the <see cref="ArgumentOutOfRangeException"/> of a lookup that finds nothing, naming the<br/>
   /// taggregate <paramref name="id"/>, the <paramref name="heldClass"/> its store holds it as, and the <paramref name="requestedClass"/>.</summary>
   static bool IsNotFoundWithIdAndBothClasses(Exception? thrown, EntityId id, Type heldClass, Type requestedClass) =>
      thrown is ArgumentOutOfRangeException && ContainsIdAndBothClasses(thrown.Message, id, heldClass, requestedClass);

   bool IsUserNotFoundWithIdAndBothClasses(Exception? thrown) => IsNotFoundWithIdAndBothClasses(thrown, _userId, typeof(User), typeof(TestTaggregate));

   bool IsVocabNotFoundWithIdAndBothClasses(Exception? thrown) => IsNotFoundWithIdAndBothClasses(thrown, _vocabId, typeof(StoredVocab), typeof(StoredSentence));

   ///<summary>The history of the taggregate <paramref name="id"/>, as <typeparamref name="TTevent"/>s, as the tevent store's typermedia API gets it.</summary>
   IReadOnlyList<ITaggregateTevent<TTevent>> GetHistoryViaTypermedia<TTevent>(EntityId id) where TTevent : class, ITaggregateTeventWithIdentity =>
      _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new TeventStoreApi().Tueries.GetHistory<TTevent>(id)).ToList());

   ///<summary>What each lookup by id found of the user as a <see cref="TestTaggregate"/>, and of the vocab as a <see cref="StoredSentence"/>,<br/>
   /// inside one unit of work: through the reader, the updater and a reference.</summary>
   sealed class ClassMismatchLookupResults
   {
      internal ClassMismatchLookupResults(Given_a_tevent_store_and_a_memory_image_state_store given, ITaggregateStoreUpdater taggregates)
      {
         IsUserFound = given.Reader.TryGet(given._userId, out TestTaggregate? _);
         UserLookupException = ExceptionBX.TryCatch(() => given.Reader.Get<TestTaggregate>(given._userId));
         UserReferenceReadException = ExceptionBX.TryCatch(() => _ = given.Reader.GetReference<TestTaggregate>(given._userId).Current);
         IsUserFoundForUpdate = taggregates.TryGetForUpdate(given._userId, out TestTaggregate? _);
         UserUpdateLookupException = ExceptionBX.TryCatch(() => taggregates.GetForUpdate<TestTaggregate>(given._userId));

         IsVocabFound = given.Reader.TryGet(given._vocabId, out StoredSentence? _);
         VocabLookupException = ExceptionBX.TryCatch(() => given.Reader.Get<StoredSentence>(given._vocabId));
         VocabReferenceReadException = ExceptionBX.TryCatch(() => _ = given.Reader.GetReference<StoredSentence>(given._vocabId).Current);
         IsVocabFoundForUpdate = taggregates.TryGetForUpdate(given._vocabId, out StoredSentence? _);
         VocabUpdateLookupException = ExceptionBX.TryCatch(() => taggregates.GetForUpdate<StoredSentence>(given._vocabId));
      }

      internal bool IsUserFound { get; }
      internal Exception? UserLookupException { get; }
      internal Exception? UserReferenceReadException { get; }
      internal bool IsUserFoundForUpdate { get; }
      internal Exception? UserUpdateLookupException { get; }

      internal bool IsVocabFound { get; }
      internal Exception? VocabLookupException { get; }
      internal Exception? VocabReferenceReadException { get; }
      internal bool IsVocabFoundForUpdate { get; }
      internal Exception? VocabUpdateLookupException { get; }
   }

   public partial class after_one_unit_of_work_adds_a_user_and_a_vocab
   {
      [PCT] public void trying_to_get_the_user_as_another_class_its_store_persists_finds_none() => Reader.TryGet(_userId, out TestTaggregate? _).Must().BeFalse();

      [PCT] public void getting_the_user_as_another_class_its_store_persists_throws_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() =>
         ExceptionBX.TryCatch(() => Reader.Get<TestTaggregate>(_userId)).Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);

      [PCT] public void the_Current_of_a_reference_to_the_user_as_another_class_its_store_persists_throws_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() =>
         ExceptionBX.TryCatch(() => _ = Reader.GetReference<TestTaggregate>(_userId).Current).Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);

      [PCT] public void the_CurrentOrNone_of_a_reference_to_the_user_as_another_class_its_store_persists_is_None() =>
         Reader.GetReference<TestTaggregate>(_userId).CurrentOrNone.Must().Satisfy(it => it is Option<TestTaggregate>.None);

      [PCT] public void getting_a_version_of_the_user_as_another_class_its_store_persists_throws_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() =>
         ExceptionBX.TryCatch(() => TeventStoreReader.GetReadOnlyCopyOfVersion<TestTaggregate>(_userId, 1)).Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);

      [PCT] public void the_typermedia_API_gets_the_history_of_the_user_as_its_own_tevents() =>
         GetHistoryViaTypermedia<IUserTevent>(_userId).Select(it => it.Tevent.GetType().Name).Must().SequenceEqual([nameof(UserRegistered)]);

      [PCT] public void the_typermedia_API_gets_no_history_of_the_user_as_the_tevents_of_another_class_its_store_persists() =>
         GetHistoryViaTypermedia<ITestTaggregateTevent>(_userId).Must().BeEmpty();

      [PCT] public void trying_to_get_the_vocab_as_another_class_its_store_persists_finds_none() => Reader.TryGet(_vocabId, out StoredSentence? _).Must().BeFalse();

      [PCT] public void getting_the_vocab_as_another_class_its_store_persists_throws_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() =>
         ExceptionBX.TryCatch(() => Reader.Get<StoredSentence>(_vocabId)).Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);

      [PCT] public void the_Current_of_a_reference_to_the_vocab_as_another_class_its_store_persists_throws_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() =>
         ExceptionBX.TryCatch(() => _ = Reader.GetReference<StoredSentence>(_vocabId).Current).Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);

      [PCT] public void the_CurrentOrNone_of_a_reference_to_the_vocab_as_another_class_its_store_persists_is_None() =>
         Reader.GetReference<StoredSentence>(_vocabId).CurrentOrNone.Must().Satisfy(it => it is Option<StoredSentence>.None);

      ///<summary>Each lookup reads what the unit of work hasn't got: the user's history, and the vocab as last committed.</summary>
      public class and_a_second_unit_of_work_looks_both_up_as_another_class_their_stores_persist : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly ClassMismatchLookupResults _found;

         public and_a_second_unit_of_work_looks_both_up_as_another_class_their_stores_persist() =>
            _found = _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => new ClassMismatchLookupResults(this, unitOfWork.TaggregateStoreUpdater()));

         [PCT] public void trying_to_get_the_user_found_none() => _found.IsUserFound.Must().BeFalse();
         [PCT] public void getting_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.UserLookupException.Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.UserReferenceReadException.Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);
         [PCT] public void trying_to_get_the_user_for_update_found_none() => _found.IsUserFoundForUpdate.Must().BeFalse();
         [PCT] public void getting_the_user_for_update_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.UserUpdateLookupException.Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);

         [PCT] public void trying_to_get_the_vocab_found_none() => _found.IsVocabFound.Must().BeFalse();
         [PCT] public void getting_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.VocabLookupException.Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.VocabReferenceReadException.Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);
         [PCT] public void trying_to_get_the_vocab_for_update_found_none() => _found.IsVocabFoundForUpdate.Must().BeFalse();
         [PCT] public void getting_the_vocab_for_update_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.VocabUpdateLookupException.Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);
      }

      ///<summary>Each lookup reads the unit of work's own instance of the user and of the vocab.</summary>
      public class and_a_second_unit_of_work_gets_both_for_update_and_then_looks_them_up_as_another_class_their_stores_persist : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly ClassMismatchLookupResults _found;

         public and_a_second_unit_of_work_gets_both_for_update_and_then_looks_them_up_as_another_class_their_stores_persist() =>
            _found = _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
            {
               var taggregates = unitOfWork.TaggregateStoreUpdater();
               taggregates.GetForUpdate<User>(_userId);
               taggregates.GetForUpdate<StoredVocab>(_vocabId);
               return new ClassMismatchLookupResults(this, taggregates);
            });

         [PCT] public void trying_to_get_the_user_found_none() => _found.IsUserFound.Must().BeFalse();
         [PCT] public void getting_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.UserLookupException.Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_user_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.UserReferenceReadException.Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);
         [PCT] public void trying_to_get_the_user_for_update_found_none() => _found.IsUserFoundForUpdate.Must().BeFalse();
         [PCT] public void getting_the_user_for_update_threw_an_ArgumentOutOfRangeException_naming_the_user_and_both_classes() => _found.UserUpdateLookupException.Must().Satisfy(IsUserNotFoundWithIdAndBothClasses);

         [PCT] public void trying_to_get_the_vocab_found_none() => _found.IsVocabFound.Must().BeFalse();
         [PCT] public void getting_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.VocabLookupException.Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);
         [PCT] public void the_Current_of_a_reference_to_the_vocab_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.VocabReferenceReadException.Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);
         [PCT] public void trying_to_get_the_vocab_for_update_found_none() => _found.IsVocabFoundForUpdate.Must().BeFalse();
         [PCT] public void getting_the_vocab_for_update_threw_an_ArgumentOutOfRangeException_naming_the_vocab_and_both_classes() => _found.VocabUpdateLookupException.Must().Satisfy(IsVocabNotFoundWithIdAndBothClasses);
      }
   }
}
