using Compze.Contracts;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Routing;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._private.Transport.Advertisement;

///<summary>An endpoint's advertisement (<see cref="EndpointInformation.HandledTessageTypes"/>) as this process's<br/>
/// <see cref="ITypeMap"/> resolves it, sorted by how each kind is routed. A tevent subscription is a wrapper type that<br/>
/// matches every tevent assignable to it. An exactly-once tommand, a typermedia tommand or a tuery has one handler, and<br/>
/// matches only its own type.</summary>
///<remarks>An advertisement lists every type its endpoint handles, its subscriptions to other endpoints' tevents included,<br/>
/// so it names types this process need not map. Those are left out, and get no route. By construction, that loses nothing:<br/>
/// <list type="bullet">
/// <item>A single-handler type matches only itself. Whatever this process sends, it maps, as it needs the type's id to<br/>
/// serialize it, and a mapping is one-to-one, so a type id it can't resolve names nothing it sends.</item>
/// <item>A tevent subscription matches by assignability. Publishing a tevent asserts that this process maps the tevent's<br/>
/// whole type-closure (<see cref="TeventTypeClosures"/>), which holds every type a subscription matching the tevent can be<br/>
/// built from, so a subscription it can't resolve matches nothing it publishes.</item>
/// </list></remarks>
class ResolvedAdvertisement
{
   readonly List<Type> _teventSubscriptions = [];
   readonly HashSet<Type> _exactlyOnceTommands = [];
   readonly HashSet<Type> _typermediaTommands = [];
   readonly HashSet<Type> _tueries = [];

   internal ResolvedAdvertisement(EndpointInformation advertisement, ITypeMap typeMap) : this(advertisement.Id, advertisement.HandledTessageTypes, typeMap) {}

   internal ResolvedAdvertisement(EndpointId advertiser, IEnumerable<string> advertisedTypeIdStrings, ITypeMap typeMap)
   {
      foreach(var typeIdString in advertisedTypeIdStrings)
      {
         if(!typeMap.TryGetId(typeIdString, out var typeId)) continue;

         var tessageType = typeId.Type;
         if(tessageType.Is<ITevent>())
         {
            //Covariance answers whether the tevents a subscription matches may travel remotely at all. Which delivery leg a
            //matching tevent travels is not routing's concern: the published tevent's own type decides that (see IUnitOfWorkTeventPublisher).
            State.Assert(tessageType.Is<IPublisherTevent<IRemotableTevent>>(),
                         () => $"Endpoint {advertiser} advertises the tevent subscription {tessageType.FullName}, which no route can serve: an advertised tevent subscription is the wrapper type matching every wrapping of a remotable tevent type ({nameof(IPublisherTevent<>)}<{nameof(IRemotableTevent)}>). Every advertised type must get a route — a subscription must never be silently dropped.");
            _teventSubscriptions.Add(tessageType);
         } else if(tessageType.Is<IAtMostOnceTypermediaTommand>())
         {
            _typermediaTommands.Add(tessageType);
         } else if(tessageType.Is<IRemotableTuery<object>>())
         {
            _tueries.Add(tessageType);
         } else
         {
            State.Assert(tessageType.Is<IAtLeastOnceTommand>(),
                         () => $"Endpoint {advertiser} advertises the tessage type {tessageType.FullName}, which no route can serve: TessageBus tommands require durable delivery ({nameof(IAtLeastOnceTommand)} — see src/Compze.Tessaging/dev_docs/tevent-delivery-model.md). Every advertised type must get a route — a subscription must never be silently dropped.");
            _exactlyOnceTommands.Add(tessageType);
         }
      }
   }

   ///<summary>The advertised tevent subscriptions this process maps: wrapper types, each matching every published wrapper assignable to it.</summary>
   internal IReadOnlyList<Type> TeventSubscriptions => _teventSubscriptions;

   ///<summary>The advertised exactly-once tommand types this process maps.</summary>
   internal IReadOnlySet<Type> ExactlyOnceTommands => _exactlyOnceTommands;

   ///<summary>The advertised typermedia tommand types this process maps.</summary>
   internal IReadOnlySet<Type> TypermediaTommands => _typermediaTommands;

   ///<summary>The advertised tuery types this process maps.</summary>
   internal IReadOnlySet<Type> Tueries => _tueries;

   ///<summary>Whether any advertised tevent subscription matches tevents published in a wrapper of <paramref name="publishedWrapperType"/>.</summary>
   internal bool SubscribesToTeventsOf(Type publishedWrapperType) => _teventSubscriptions.Any(subscription => subscription.IsAssignableFrom(publishedWrapperType));

   ///<summary>Whether the advertisement handles the single-handler type <paramref name="tessageType"/>: an exactly-once tommand,<br/>
   /// a typermedia tommand or a tuery, matched exactly.</summary>
   internal bool HandlesSingleHandlerType(Type tessageType) =>
      _exactlyOnceTommands.Contains(tessageType) || _typermediaTommands.Contains(tessageType) || _tueries.Contains(tessageType);
}
