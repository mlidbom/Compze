using Compze.Internals.SystemCE.ReactiveCE;
using Compze.Must;
using Compze.Teventive;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Tests.Unit.CQRS.Taggregates.PerClassTeventRouting;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.HandingOut;

///<summary>A taggregate hands its tevents to the observers of its tevent stream once it is at rest. What an observer publishes on it<br/>
/// from inside goes out after what was handed before: never from inside the observer, and never lost.</summary>
public class Given_a_vocab_note
{
   readonly VocabNote _vocab = VocabNote.Create();
   readonly List<string> _log = [];

   public class whose_tevent_stream_an_observer_follows_that_renames_it_when_it_is_first_renamed : Given_a_vocab_note
   {
      public whose_tevent_stream_an_observer_follows_that_renames_it_when_it_is_first_renamed()
      {
         ((ITaggregate)_vocab).TeventStream.Subscribe(wrapped =>
         {
            if(wrapped.Tevent is not INoteTevent.Renamed renamed) return;
            _log.Add($"received {renamed.Name}");
            if(renamed.Name != "first") return;
            _vocab.Rename("second");
            _log.Add("the observer's rename returned");
         });
         _vocab.Rename("first");
      }

      [XF] public void the_observer_receives_each_tevent_once_the_one_it_published_after_its_own_call_returned() =>
         _log.Must().SequenceEqual(["received first", "the observer's rename returned", "received second"]);
   }
}
