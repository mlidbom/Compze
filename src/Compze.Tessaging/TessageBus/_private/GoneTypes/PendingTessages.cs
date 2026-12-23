using System.Globalization;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging._private.SqlLayer;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private.GoneTypes;

static class PendingTessagesRegistrar
{
   public static IComponentRegistrar PendingTessages(this IComponentRegistrar registrar) => registrar.Register(GoneTypes.PendingTessages.RegisterWith);
}

///<summary>What an exactly-once endpoint still has to do as it starts: the tessages its outbox has yet to deliver, those its inbox has yet to<br/>
/// handle, and the tevents it has scheduled for later publication.</summary>
sealed partial class PendingTessages
{
   internal static void RegisterWith(IComponentRegistrar registrar) => registrar.Register(
      Singleton.For<PendingTessages>()
               .CreatedBy((ITessagingSqlLayer.IOutboxSqlLayer outbox, ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog, StoredTypes storedTypes, ITypeMap typeMap, TessagingSerializer serializer, EndpointTableSet tables, EndpointConfiguration configuration)
                             => new PendingTessages(outbox, catalog, storedTypes, typeMap, serializer, new UnhandledTessagesSql(tables), configuration)));

   readonly ITessagingSqlLayer.IOutboxSqlLayer _outbox;
   readonly ITessagingSqlLayer.IEndpointCatalogSqlLayer _catalog;
   readonly StoredTypes _storedTypes;
   readonly ITypeMap _typeMap;
   readonly TessagingSerializer _serializer;
   readonly UnhandledTessagesSql _unhandledTessagesSql;
   readonly EndpointConfiguration _configuration;

   PendingTessages(ITessagingSqlLayer.IOutboxSqlLayer outbox, ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog, StoredTypes storedTypes, ITypeMap typeMap, TessagingSerializer serializer, UnhandledTessagesSql unhandledTessagesSql, EndpointConfiguration configuration)
   {
      _outbox = outbox;
      _catalog = catalog;
      _storedTypes = storedTypes;
      _typeMap = typeMap;
      _serializer = serializer;
      _unhandledTessagesSql = unhandledTessagesSql;
      _configuration = configuration;
   }

   ///<summary>Throws if the type of any of them is gone from the endpoint's code, since the endpoint could then never send, handle or publish it:<br/>
   /// it would start, and stop itself once it came to that tessage. The message names each such type, and says what can be done.</summary>
   ///<param name="unhandled">The tessages the inbox has yet to handle, the scheduled tevents among them.</param>
   ///<param name="cancellationToken">Cancels the reading of the database.</param>
   internal async Task AssertNoTypeIsGoneAsync(IReadOnlyList<ITessagingSqlLayer.UnhandledTessage> unhandled, CancellationToken cancellationToken)
   {
      IReadOnlyList<OfGoneTypes> pending = [await FindTessagesToSendAsync(cancellationToken).caf(), FindTessagesToHandle(unhandled), FindTeventsToPublish(unhandled)];
      if(pending.All(it => it.IsEmpty)) return;
      throw new InvalidOperationException(new EndpointStartRefusal(_configuration, await _catalog.GetDatabaseDescriptionAsync().caf(), [..pending.Where(it => !it.IsEmpty)]).Message);
   }

   async Task<OfGoneTypes> FindTessagesToSendAsync(CancellationToken cancellationToken)
   {
      var undelivered = await _outbox.GetUndeliveredTessagesOfGoneTypesAsync(cancellationToken).caf();
      var endpointNames = undelivered.Counts.Count == 0 ? [] : (await _catalog.GetEntriesAsync().caf()).ToDictionary(it => it.EndpointId, it => it.EndpointName);
      return new OfGoneTypes("Tessages to send",
                             undelivered.Counts.Select(it => $"{it.Type.Name}: {Format(it.Count)} to the endpoint {endpointNames.GetValueOrDefault(it.ReceiverId) ?? it.ReceiverId.ToString()}"),
                             undelivered.DeletionStatements);
   }

   OfGoneTypes FindTessagesToHandle(IReadOnlyList<ITessagingSqlLayer.UnhandledTessage> unhandled)
   {
      var tessagesByType = unhandled.Where(it => it.Type.IsGone).GroupBy(it => it.Type.GoneType.InternedId, it => it.Type.GoneType).ToList();
      return new OfGoneTypes("Received tessages to handle",
                             tessagesByType.Select(it => $"{it.First().Name}: {Format(it.Count())}"),
                             tessagesByType.Count == 0 ? [] : [_unhandledTessagesSql.DeleteOfTypes(tessagesByType.Select(it => it.First()))]);
   }

   OfGoneTypes FindTeventsToPublish(IReadOnlyList<ITessagingSqlLayer.UnhandledTessage> unhandled)
   {
      var publications = unhandled.Where(it => !it.Type.IsGone && it.Type.StoredType.Type == typeof(ScheduledTeventPublication))
                                  .Select(it => (ScheduledTeventPublication)_serializer.DeserializeTessage(typeof(ScheduledTeventPublication), it.SerializedTessage))
                                  .Where(it => !_typeMap.TryGetId(it.TeventTypeId, out _))
                                  .ToList();
      return new OfGoneTypes("Scheduled tevents to publish",
                             publications.GroupBy(it => it.TeventTypeId)
                                         .Select(it => $"{_storedTypes.FindLastKnownName(it.Key) ?? $"The type that the earlier version's type mappings map to the ID '{it.Key}'"}: {Format(it.Count())}"),
                             _unhandledTessagesSql.DeleteWithIds(publications.Select(it => it.Id)));
   }

   static string Format(long count) => count.ToString(CultureInfo.InvariantCulture);
}
