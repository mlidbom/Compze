namespace Compze.Tessaging.Administration;

///<summary>A page of the tessages an endpoint's inbox marked failed. No order is promised.</summary>
public sealed class FailedTessagesPage
{
   internal FailedTessagesPage(IReadOnlyCollection<FailedTessage> failedTessages, IAdministrationTuery<FailedTessagesPage>? next)
   {
      FailedTessages = failedTessages;
      Next = next;
   }

   public IReadOnlyCollection<FailedTessage> FailedTessages { get; }

   ///<summary>The tuery of the next page: null on the last.</summary>
   public IAdministrationTuery<FailedTessagesPage>? Next { get; }
}
