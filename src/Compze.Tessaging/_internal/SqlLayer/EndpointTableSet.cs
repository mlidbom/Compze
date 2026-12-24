using Compze.Tessaging.Endpoints;
using Compze.Internals.Contracts;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The endpoint's prefixed table-set: the names of the tables an exactly-once endpoint's durable vertical owns in the<br/>
/// domain database it joins — its inbox, its outbox and outbox dispatching, and its stored known peers — each prefixed with<br/>
/// the endpoint's name, or, in a database a test database pool sets up, with its number there (<see cref="FromNumber"/>).<br/>
/// The prefix is what lets any number of endpoints store side by side in one domain database; the<br/>
/// domain-level tables (the type-id interner, the tevent store, the document db) are deliberately unprefixed — they are the<br/>
/// domain's data, shared by every endpoint that joins the database.</summary>
///<remarks>The prefix makes an exactly-once endpoint's name identifier material: a letter followed by letters, digits, or<br/>
/// underscores, at most <see cref="MaximumEndpointNameLength"/> characters — asserted loud at composition, never sanitized<br/>
/// silently. The cap derives from PostgreSQL's 63-byte identifier limit and the longest identifiers the schemas generate<br/>
/// (<c>IX_«name»_OutboxTessages_Unique_TessageId</c>, and PostgreSQL's auto-named <c>«name»_InboxDeliveryStreamAdmissions_pkey</c> —<br/>
/// both 35 characters beyond the name); whoever adds a longer generated identifier re-derives it.</remarks>
class EndpointTableSet
{
   ///<summary>The endpoint-name length cap: PostgreSQL's 63-byte identifier limit minus the longest identifier the schemas<br/>
   /// generate beyond the name (see the class remarks).</summary>
   const int MaximumEndpointNameLength = 28;

   ///<summary>The prefix every table in the set carries: the endpoint's name, or its number. Schemas also brand generated constraint names with it<br/>
   /// directly when branding them with a full table name would overrun PostgreSQL's 63-byte identifier limit.</summary>
   public string Prefix { get; }

   public string InboxTessages { get; }
   public string TommandRunnerOwnership { get; }
   public string InboxDeliveryStreamAdmissions { get; }
   public string OutboxTessages { get; }
   public string OutboxTessageDispatching { get; }
   public string OutboxDeliveryStreamCounters { get; }
   public string OutboxHeldTevents { get; }
   public string OutboxHeldTeventTypeClosures { get; }
   public string Peers { get; }
   public string PeerHandledTessageTypes { get; }

   EndpointTableSet(string prefix)
   {
      Prefix = prefix;
      TommandRunnerOwnership = $"{prefix}_TommandRunnerOwnership";
      InboxTessages = $"{prefix}_InboxTessages";
      InboxDeliveryStreamAdmissions = $"{prefix}_InboxDeliveryStreamAdmissions";
      OutboxTessages = $"{prefix}_OutboxTessages";
      OutboxTessageDispatching = $"{prefix}_OutboxTessageDispatching";
      OutboxDeliveryStreamCounters = $"{prefix}_OutboxDeliveryStreamCounters";
      OutboxHeldTevents = $"{prefix}_OutboxHeldTevents";
      OutboxHeldTeventTypeClosures = $"{prefix}_OutboxHeldTeventTypeClosures";
      Peers = $"{prefix}_Peers";
      PeerHandledTessageTypes = $"{prefix}_PeerHandledTessageTypes";
   }

   ///<summary>The table-set <paramref name="endpoint"/> owns in the domain database it joins. Asserts that the endpoint's<br/>
   /// name is identifier material within the length cap — the storage constraint an exactly-once endpoint's name carries.</summary>
   public static EndpointTableSet FromEndpoint(EndpointConfiguration endpoint) => FromName(endpoint.Name);

   ///<summary>As <see cref="FromEndpoint"/>, for the endpoint named <paramref name="endpointName"/>.</summary>
   internal static EndpointTableSet FromName(string endpointName)
   {
      AssertValidTablePrefix(endpointName);
      return new EndpointTableSet(endpointName);
   }

   ///<summary>The table-set the endpoint named <paramref name="endpointName"/> owns in a domain database a test database pool sets up, prefixed<br/>
   /// with its <paramref name="number"/> among the endpoints that join that database, such as <c>E1</c>, rather than its name: so the<br/>
   /// endpoints of many tests have tables of the same names, whatever theirs. Asserts the name as <see cref="FromEndpoint"/> does, so that a<br/>
   /// test accepts no endpoint name that production rejects.</summary>
   internal static EndpointTableSet FromNumber(string endpointName, int number)
   {
      AssertValidTablePrefix(endpointName);
      return new EndpointTableSet($"E{number}");
   }

   static void AssertValidTablePrefix(string name)
   {
      State.Assert(IsValidTablePrefixSyntax(name),
                   $"Endpoint name '{name}' cannot prefix the endpoint's table-set in the domain database it joins: an exactly-once endpoint's name is identifier material — a letter followed by letters, digits, or underscores.");
      State.Assert(name.Length <= MaximumEndpointNameLength,
                   $"Endpoint name '{name}' is {name.Length} characters; the cap is {MaximumEndpointNameLength}, so that every identifier the endpoint's table-set generates fits PostgreSQL's 63-byte identifier limit.");
   }

   static bool IsValidTablePrefixSyntax(string name) =>
      name.Length > 0 && char.IsAsciiLetter(name[0]) && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
}
