using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>One participation handler of tevents, as the <see cref="TessageHandlerRoster"/> holds it: the handler, with the wrapper<br/>
/// routing key its subscription translates to, and how an exactly-once endpoint's inbox handles the tevents it runs it for. A<br/>
/// published tevent runs it when the tevent's wrapper type is compatible with that key.</summary>
///<remarks>Routing operates on wrapper types only, so a subscription to an inner tevent type is keyed under the wrapper type matching<br/>
/// every wrapping of it (<see cref="PublisherTevent.WrapperTypeMatchingAllWrappingsOf"/>) and receives the unwrapped tevent, while a<br/>
/// subscription to a wrapper type is keyed as it stands and receives the wrapper: publisher-conscious subscription.</remarks>
sealed class TeventHandlerRegistration
{
   readonly Type _subscribedWrapperType;

   TeventHandlerRegistration(Type subscribedTeventType, TessageHandler<ITevent, IUnitOfWorkResolver> handler, InboxHandlingChoices inboxHandling)
   {
      SubscribedTeventType = subscribedTeventType;
      _subscribedWrapperType = PublisherTevent.WrapperTypeMatchingAllWrappingsOf(subscribedTeventType);
      Handler = handler;
      InboxHandling = inboxHandling;
   }

   ///<summary>The registration of <paramref name="handler"/>, for tevents compatible with <typeparamref name="TTevent"/>.</summary>
   internal static TeventHandlerRegistration For<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, InboxHandlingChoices inboxHandling) where TTevent : ITevent
   {
      TessageInspector.AssertValidForSubscription<TTevent>();
      return new TeventHandlerRegistration(typeof(TTevent),
                                           typeof(TTevent).Is<IPublisherTevent<ITevent>>()
                                              ? handler.Taking<ITevent>(wrappedTevent => (TTevent)wrappedTevent)
                                              : handler.Taking<ITevent>(wrappedTevent => (TTevent)((IPublisherTevent<ITevent>)wrappedTevent).Tevent),
                                           inboxHandling);
   }

   ///<summary>The tevent type the handler subscribed to, as it was registered: an inner tevent type or a wrapper type.</summary>
   internal Type SubscribedTeventType { get; }

   ///<summary>The handler, run on a wrapped tevent: on the wrapper itself for a subscription to a wrapper type, and on the tevent it<br/>
   /// wraps otherwise.</summary>
   internal TessageHandler<ITevent, IUnitOfWorkResolver> Handler { get; }

   ///<summary>How the endpoint's inbox handles the tevents, as far as this handler decides: see<br/>
   /// <see cref="InboxHandlingChoices.OfATeventRunning"/>.</summary>
   internal InboxHandlingChoices InboxHandling { get; }

   ///<summary>Whether a tevent whose wrapper is of <paramref name="wrapperTeventType"/> runs this handler: whether the wrapper is<br/>
   /// compatible with the subscription's wrapper type.</summary>
   internal bool MatchesTeventsWrappedAs(Type wrapperTeventType) => _subscribedWrapperType.IsAssignableFrom(wrapperTeventType);
}
