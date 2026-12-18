using Compze.Contracts;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

partial class BestEffortTeventDeliveryLeg
{
   ///<summary>One best-effort tevent a unit of work publishes: its envelope, and the subscribers' queues that reserved a slot for it.</summary>
   sealed class Publication
   {
      internal Publication(TransportTessage.OutGoing envelope, IReadOnlyList<BestEffortTeventQueues.PeerQueue> reservations, long attachmentNumber, Type wrapperType)
      {
         Envelope = envelope;
         ReservationsYetToTakeTheirPlaces = new Queue<BestEffortTeventQueues.PeerQueue>(reservations);
         AttachmentNumber = attachmentNumber;
         WrapperType = wrapperType;
      }

      internal TransportTessage.OutGoing Envelope { get; }

      ///<summary>The subscribers' queues whose reservation for the tevent has yet to become its place in the queue.</summary>
      internal Queue<BestEffortTeventQueues.PeerQueue> ReservationsYetToTakeTheirPlaces { get; }

      ///<summary>The number of the attachments when the tevent was published, and its wrapper's type, for the check, as the unit of<br/>
      /// work commits, for subscribers that attached meanwhile (<see cref="BestEffortAttachments.CheckNewSubscribersOnCommit"/>).</summary>
      internal long AttachmentNumber { get; }

      internal Type WrapperType { get; }
   }

   ///<summary>The best-effort tevents one unit of work publishes, in the order published, which take their places in their<br/>
   /// subscribers' queues as it prepares to commit.</summary>
   sealed class PublicationsOfAUnitOfWork : PublicationsInCommitOrder
   {
      readonly BestEffortTeventDeliveryLeg _leg;
      readonly string _unitOfWork;
      readonly List<Publication> _publications;
      readonly List<(BestEffortTeventQueues.PeerQueue Queue, QueueInCommitOrder<TransportTessage.OutGoing>.Place Place)> _places = [];
      bool _hasTakenItsPlaces;

      internal PublicationsOfAUnitOfWork(BestEffortTeventDeliveryLeg leg, string unitOfWork, Publication firstPublication)
      {
         _leg = leg;
         _unitOfWork = unitOfWork;
         _publications = [firstPublication];
      }

      ///<summary>Adds <paramref name="publication"/>, published in the unit of work after those before it. Called within the leg's<br/>
      /// lock of its uncommitted units of work, as <see cref="TakeThePlaces"/> reads them.</summary>
      internal void Add(Publication publication)
      {
         State.Assert(!_hasTakenItsPlaces, $"Best-effort tevent {publication.Envelope.TessageId} was published in a unit of work that had prepared to commit: its tevents had taken their places in their subscribers' queues, so this one could be delivered only out of order. Publish before the unit of work commits.");
         _publications.Add(publication);
      }

      protected override void TakeThePlaces()
      {
         var publications = _leg._uncommittedUnitsOfWork.Locked(_ =>
         {
            _hasTakenItsPlaces = true;
            return _publications.ToList();
         });
         foreach(var publication in publications)
            while(publication.ReservationsYetToTakeTheirPlaces.TryDequeue(out var queue))
            {
               _leg._tessagesInFlightTracker.QueuedForBestEffortDelivery(publication.Envelope, queue.PeerId);
               if(queue.TakeAPlace(publication.Envelope) is {} place) _places.Add((queue, place));
               else _leg._tessagesInFlightTracker.BestEffortDeliveryEnded(publication.Envelope, queue.PeerId);
            }
      }

      protected override void Committed()
      {
         try
         {
            //A place the queue dropped was reported dropped by whoever emptied the queue.
            foreach(var (queue, place) in _places) queue.Commit(place);
            foreach(var publication in _publications) _leg._attachments.CheckNewSubscribersOnCommit(publication.AttachmentNumber, publication.WrapperType);
         }
         finally { Leave(); }
      }

      protected override void DidNotCommit()
      {
         try
         {
            foreach(var (queue, place) in _places)
               foreach(var withdrawn in queue.Withdraw(place))
                  _leg._tessagesInFlightTracker.BestEffortDeliveryEnded(withdrawn, queue.PeerId);
            foreach(var publication in _publications)
               while(publication.ReservationsYetToTakeTheirPlaces.TryDequeue(out var queue))
                  queue.ReleaseReservation();
         }
         finally { Leave(); }
      }

      void Leave() => _leg._uncommittedUnitsOfWork.Locked(it => it.Remove(_unitOfWork));
   }
}
