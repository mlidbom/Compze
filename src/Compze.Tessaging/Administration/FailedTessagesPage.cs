using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>A page of the tessages an endpoint's inbox marked failed. No order is promised.</summary>
public sealed class FailedTessagesPage
{
   internal FailedTessagesPage(IReadOnlyCollection<FailedTessage> failedTessages, IRemotableTuery<FailedTessagesPage>? next)
   {
      FailedTessages = failedTessages;
      Next = next;
   }

   public IReadOnlyCollection<FailedTessage> FailedTessages { get; }

   ///<summary>The link to the next page: null on the last.</summary>
   public IRemotableTuery<FailedTessagesPage>? Next { get; }
}
