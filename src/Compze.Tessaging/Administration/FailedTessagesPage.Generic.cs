using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>A page of the tessages an endpoint's inbox marked failed. Oldest marks come first, ties in inbox admission order.</summary>
///<remarks>A retried tessage marked failed again moves to its new mark time. A reader following <see cref="Next"/> can see it twice.</remarks>
public sealed class FailedTessagesPage<TTessage> where TTessage : ITessage
{
   internal FailedTessagesPage(IReadOnlyList<FailedTessageResource<TTessage>> failedTessages, IAdministrationTuery<FailedTessagesPage<TTessage>>? next)
   {
      FailedTessages = failedTessages;
      Next = next;
   }

   public IReadOnlyList<FailedTessageResource<TTessage>> FailedTessages { get; }

   ///<summary>The tuery of the next page: null on the last.</summary>
   public IAdministrationTuery<FailedTessagesPage<TTessage>>? Next { get; }
}
