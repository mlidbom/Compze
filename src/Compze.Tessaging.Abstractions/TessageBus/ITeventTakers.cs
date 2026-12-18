using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Tells whether a tevent published now would reach anyone: a handler or an observer, in this endpoint or in another.<br/>
/// For a publisher whose tevents cost work to build, such as one that compares states to find what changed: it can skip<br/>
/// that work while no one would take what it publishes. Resolved from the container, as the publishers are.</summary>
///<remarks>A taker is whatever a publication of the tevent would reach:<br/>
/// <list type="bullet">
/// <item>in this endpoint, a handler, a composed observer, or a dynamic observer while it observes;</item>
/// <item>in another endpoint, a subscription the publisher would deliver to, or keep the tevent for: one the other endpoint<br/>
/// subscribes to from its start, kept for it while it is away unless it is a peer the publisher doesn't queue for, and one it<br/>
/// subscribes to only while a dynamic observer of it observes, which takes tevents only while that endpoint is connected.</item>
/// </list>
/// The answer is of this moment, and a taker can appear right after it. A best-effort subscriber that reads the publisher's<br/>
/// state when delivery to it starts, as <c>IBestEffortSubscriptionNotifications</c> tells it, misses nothing the publisher<br/>
/// skipped before: its first read sees the state those tevents would have told it of.</remarks>
public interface ITeventTakers
{
   //review-naming: ITeventTakers.AnyFor, after "No taker, no serialization", the best-effort leg's rule for a publication no one takes.

   ///<summary>Whether a tevent of <typeparamref name="TTevent"/>, published now, would reach any taker.</summary>
   ///<typeparam name="TTevent">The class of the tevent that would be published, as its publisher would publish it: the tevent's<br/>
   /// own class, or the class of the wrapper tevent (<see cref="IPublisherTevent{TTevent}"/>) it would be published in. Not an<br/>
   /// interface nor an abstract class: which subscriptions a tevent matches depends on its class.</typeparam>
   ///<exception cref="ArgumentException"><typeparamref name="TTevent"/> is an interface or an abstract class, or a taggregate's<br/>
   /// tevent, which only its taggregate publishes.</exception>
   bool AnyFor<TTevent>() where TTevent : class, ITevent;
}
