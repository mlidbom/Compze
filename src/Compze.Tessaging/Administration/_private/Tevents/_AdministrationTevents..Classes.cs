using System.Reflection;
using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private.Tevents;

class TessageHandlingAttemptFailed : ITessageHandlingAttemptFailed
{
   ///<summary>The tevent that a try of <paramref name="tessage"/> failed with <paramref name="failure"/>: typed by the tessage when a<br/>
   /// try deserialized it (see <see cref="FailingTessage.Tessage"/>).</summary>
   internal static ITessageHandlingAttemptFailed Of(EndpointId endpoint, FailingTessage tessage, Exception failure)
   {
      var untyped = new TessageHandlingAttemptFailed(endpoint, tessage, HandlingFailure.Of(failure));
      return tessage.Tessage is {} deserialized ? TypedByTheTessage.Create<ITessageHandlingAttemptFailed>(typeof(TessageHandlingAttemptFailed<>), untyped, deserialized) : untyped;
   }

   TessageHandlingAttemptFailed(EndpointId endpoint, FailingTessage tessage, HandlingFailure failure)
   {
      Endpoint = endpoint;
      TessageId = tessage.Id;
      Sender = tessage.Sender;
      TessageTypeName = tessage.TypeName;
      FailedHandlingAttempts = tessage.FailedTries;
      FailingDuration = tessage.FailingTime;
      Failure = failure;
   }

   protected TessageHandlingAttemptFailed(TessageHandlingAttemptFailed untyped)
   {
      Endpoint = untyped.Endpoint;
      TessageId = untyped.TessageId;
      Sender = untyped.Sender;
      TessageTypeName = untyped.TessageTypeName;
      FailedHandlingAttempts = untyped.FailedHandlingAttempts;
      FailingDuration = untyped.FailingDuration;
      Failure = untyped.Failure;
   }

   public EndpointId Endpoint { get; }
   public TessageId TessageId { get; }
   public EndpointId Sender { get; }
   public string TessageTypeName { get; }
   public int FailedHandlingAttempts { get; }
   public TimeSpan FailingDuration { get; }
   public HandlingFailure Failure { get; }
}

sealed class TessageHandlingAttemptFailed<TTessage> : TessageHandlingAttemptFailed, ITessageHandlingAttemptFailed<TTessage> where TTessage : ITessage
{
   internal TessageHandlingAttemptFailed(TessageHandlingAttemptFailed untyped, TTessage tessage) : base(untyped) => Tessage = tessage;

   public TTessage Tessage { get; }
}

class TessageMarkedFailed : ITessageMarkedFailed
{
   ///<summary>The tevent that <paramref name="tessage"/> was marked failed at <paramref name="markedFailedUtc"/>, its last try having<br/>
   /// failed with <paramref name="lastFailure"/>: typed by the tessage when a try deserialized it (see <see cref="FailingTessage.Tessage"/>).</summary>
   internal static ITessageMarkedFailed Of(EndpointId endpoint, FailingTessage tessage, DateTime markedFailedUtc, Exception lastFailure) =>
      Of(endpoint, tessage, markedFailedUtc, HandlingFailure.Of(lastFailure));

   ///<summary>The same, with the last failure as the record holds it.</summary>
   internal static ITessageMarkedFailed Of(EndpointId endpoint, FailingTessage tessage, DateTime markedFailedUtc, HandlingFailure lastFailure)
   {
      var untyped = new TessageMarkedFailed(endpoint, tessage, markedFailedUtc, lastFailure);
      return tessage.Tessage is {} deserialized ? TypedByTheTessage.Create<ITessageMarkedFailed>(typeof(TessageMarkedFailed<>), untyped, deserialized) : untyped;
   }

   TessageMarkedFailed(EndpointId endpoint, FailingTessage tessage, DateTime markedFailedUtc, HandlingFailure lastFailure)
   {
      Endpoint = endpoint;
      TessageId = tessage.Id;
      Sender = tessage.Sender;
      TessageTypeName = tessage.TypeName;
      FailedHandlingAttempts = tessage.FailedTries;
      FailingDuration = tessage.FailingTime;
      MarkedFailedAt = markedFailedUtc;
      LastFailure = lastFailure;
   }

   protected TessageMarkedFailed(TessageMarkedFailed untyped)
   {
      Endpoint = untyped.Endpoint;
      TessageId = untyped.TessageId;
      Sender = untyped.Sender;
      TessageTypeName = untyped.TessageTypeName;
      FailedHandlingAttempts = untyped.FailedHandlingAttempts;
      FailingDuration = untyped.FailingDuration;
      MarkedFailedAt = untyped.MarkedFailedAt;
      LastFailure = untyped.LastFailure;
   }

   public EndpointId Endpoint { get; }
   public TessageId TessageId { get; }
   public EndpointId Sender { get; }
   public string TessageTypeName { get; }
   public int FailedHandlingAttempts { get; }
   public TimeSpan FailingDuration { get; }
   public DateTimeOffset MarkedFailedAt { get; }
   public HandlingFailure LastFailure { get; }
}

sealed class TessageMarkedFailed<TTessage> : TessageMarkedFailed, ITessageMarkedFailed<TTessage> where TTessage : ITessage
{
   internal TessageMarkedFailed(TessageMarkedFailed untyped, TTessage tessage) : base(untyped) => Tessage = tessage;

   public TTessage Tessage { get; }
}

sealed class AdministrationTeventsDropped(EndpointId endpoint, DateTime readFailedTessagesFromUtc) : IAdministrationTeventsDropped
{
   public EndpointId Endpoint { get; } = endpoint;
   public DateTimeOffset EarliestDroppedAt { get; } = readFailedTessagesFromUtc;
}

///<summary>Makes the typed form of an administration tevent about a tessage: one closed over the tessage's runtime type, so that<br/>
/// through covariance it is the typed form for every type the tessage is, as Compze's wrapped tevents are.</summary>
static class TypedByTheTessage
{
   ///<summary>An instance of <paramref name="typedTeventDefinition"/>, a generic type whose one type parameter is the tessage's type,<br/>
   /// closed over the runtime type of <paramref name="tessage"/>, made from <paramref name="untyped"/> and the tessage.</summary>
   internal static TTevent Create<TTevent>(Type typedTeventDefinition, TTevent untyped, ITessage tessage) where TTevent : IAdministrationTevent =>
      (TTevent)Activator.CreateInstance(typedTeventDefinition.MakeGenericType(tessage.GetType()),
                                        BindingFlags.Instance | BindingFlags.NonPublic,
                                        binder: null,
                                        args: [untyped, tessage],
                                        culture: null)._assert().NotNull();
}
