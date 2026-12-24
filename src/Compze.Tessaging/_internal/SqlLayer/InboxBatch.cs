using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>A consecutive run in one sender's delivery stream. Only its head may declare a predecessor across a hole.<br/>
/// Each later tessage must declare the one immediately before it, so a replay can only be a prefix.</summary>
sealed class InboxBatch
{
   internal IReadOnlyList<(TessageId Id, TypeId Type, string Body, DeliveryStreamPosition Position)> Rows { get; }
   internal EndpointId Sender => Rows[0].Position.SenderEndpointId;
   internal long Predecessor => Rows[0].Position.PredecessorSequenceNumber;
   internal long First => Rows[0].Position.SequenceNumber;
   internal long Last => Rows[^1].Position.SequenceNumber;

   internal InboxBatch(IReadOnlyList<(TessageId Id, TypeId Type, string Body, DeliveryStreamPosition Position)> rows)
   {
      Rows = rows;
      Argument.Assert(rows.Count > 0);
      Argument.Assert(Predecessor >= 0 && Predecessor < First);
      for(var index = 1; index < rows.Count; index++)
      {
         var position = rows[index].Position;
         Argument.Assert(position.SenderEndpointId == Sender);
         Argument.Assert(position.SequenceNumber == checked(First + index));
         Argument.Assert(position.PredecessorSequenceNumber == rows[index - 1].Position.SequenceNumber);
      }
   }

   ///<summary>Checks the database's set insert against the admission rule, one tessage at a time, before the transaction commits.<br/>
   /// A rejection must leave both the mark and every row untouched.</summary>
   internal Admission VerifyAdmission(long previousMark, int inserted)
   {
      var mark = previousMark;
      var admitted = 0;
      foreach(var row in Rows)
      {
         if(row.Position.SequenceNumber <= mark) continue;
         if(row.Position.PredecessorSequenceNumber != mark)
         {
            State.Assert(admitted == 0 && inserted == 0);
            return new Admission(0, rejectedAt: mark);
         }
         mark = row.Position.SequenceNumber;
         admitted++;
      }

      State.Assert(inserted == admitted, $"The inbox registered {inserted} of {Rows.Count} tessages from {Sender}, expected {admitted} after position {previousMark}.");
      return new Admission(admitted, rejectedAt: null);
   }

   internal sealed class Admission(int newTessages, long? rejectedAt)
   {
      internal int NewTessages { get; } = newTessages;
      internal long? RejectedAt { get; } = rejectedAt;
   }
}
