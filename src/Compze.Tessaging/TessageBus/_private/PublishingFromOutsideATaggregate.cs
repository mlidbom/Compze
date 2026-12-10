using Compze.Contracts;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

///<summary>The refusal of a taggregate's tevent where a tevent is published from outside any taggregate: by<br/>
/// <see cref="IUnitOfWorkTeventPublisher"/>, by <see cref="IIndependentTeventPublisher"/>, and in what a tommand's handler returns<br/>
/// for its completion to publish. Only the taggregate publishes its tevents. Published from anywhere else, a taggregate's tevent<br/>
/// changes no taggregate, and tells subscribers of a change that never happened.</summary>
///<remarks>Compze.Teventive's warning CompzeTeventive0007, that a taggregate's tevent is published from outside the taggregate,<br/>
/// catches the same at build time. This also catches what the warning can't see, such as a tevent held as an <see cref="ITevent"/>,<br/>
/// and code built without the analyzer.</remarks>
static class PublishingFromOutsideATaggregate
{
   ///<summary>Throws an <see cref="ArgumentException"/> if <paramref name="tevent"/>, or the tevent it wraps, is a taggregate's tevent.</summary>
   internal static void AssertIsNotATaggregatesTevent(ITevent tevent)
   {
      Argument.NotNull(tevent);
      var unwrapped = (tevent as IPublisherTevent<ITevent>)?.Tevent ?? tevent;
      Argument.Assert(!unwrapped.IsTaggregateTevent,
                      () => $"{unwrapped.GetType().FullName} is a taggregate tevent, which only its taggregate publishes. A taggregate tevent records a change of its taggregate: published from outside the taggregate, it changes no taggregate, and tells subscribers of a change that never happened. Have the taggregate publish it, or publish a plain tevent instead.");
   }
}
