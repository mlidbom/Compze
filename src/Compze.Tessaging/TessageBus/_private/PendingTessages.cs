using System.Globalization;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SqlLayer;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private;

static class PendingTessagesRegistrar
{
   public static IComponentRegistrar PendingTessages(this IComponentRegistrar registrar) => registrar.Register(_private.PendingTessages.RegisterWith);
}

///<summary>What an exactly-once endpoint still has to do as it starts: the tessages its outbox has yet to deliver, those its inbox has yet to<br/>
/// handle, and the tevents it has scheduled for later publication.</summary>
sealed class PendingTessages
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
      if(pending.All(it => it.Descriptions.Count == 0)) return;
      throw new InvalidOperationException(DescribeWithRemedies([..pending.Where(it => it.Descriptions.Count > 0)], await _catalog.GetDatabaseDescriptionAsync().caf()));
   }

   ///<summary>Those pending tessages of one kind whose types are gone: a line that describes each type's, and the SQL that deletes them.</summary>
   sealed class OfGoneTypes(string kind, IEnumerable<string> descriptions, IReadOnlyList<string> deletionStatements)
   {
      internal string Kind { get; } = kind;
      internal IReadOnlyList<string> Descriptions { get; } = [..descriptions.Order(StringComparer.Ordinal)];
      internal IReadOnlyList<string> DeletionStatements { get; } = deletionStatements;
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
                                         .Select(it => $"{_storedTypes.FindLastKnownName(it.Key) ?? $"The type with the type ID {it.Key}, which the earlier version's type mappings name"}: {Format(it.Count())}"),
                             _unhandledTessagesSql.DeleteWithIds(publications.Select(it => it.Id)));
   }

   static string Format(long count) => count.ToString(CultureInfo.InvariantCulture);

   string DescribeWithRemedies(IReadOnlyList<OfGoneTypes> pending, string database) =>
      $"""
       The endpoint {_configuration.Name} ({_configuration.Id}) can't start: it still has tessages to send, handle or publish whose types its code no longer has, or no longer maps.

       {string.Join($"{Environment.NewLine}{Environment.NewLine}", pending.Select(it => $"{it.Kind}:{Environment.NewLine}{string.Join(Environment.NewLine, it.Descriptions.Select(description => $"- {description}"))}"))}

       The endpoint has done nothing with them. What you can do:

       - To have them sent, handled and published, go back to the earlier version of the application, which has the types. This version can start once none of them is left. A tessage is sent only while the endpoint it goes to runs.
       - If a type was removed by mistake, put it back, or its type mapping.
       - If nobody needs the tessages any more, delete them with the SQL below, in the database {database}. First stop every process that runs the endpoint, whatever its version: one that runs has the tessages in memory, and may still send or handle them.

       {string.Join(Environment.NewLine, pending.SelectMany(it => it.DeletionStatements))}
       """.ReplaceLineEndings();
}
