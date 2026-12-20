using Compze.Contracts;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

///<summary>Rejects taggregate tevents published outside their taggregate. Only the taggregate can make the change<br/>
/// that its tevent reports. This runtime check also covers code compiled without the analyzer and tevents<br/>
/// passed through the general <see cref="ITevent"/> interface.</summary>
static class TaggregateTeventPublicationGuard
{
   ///<summary>Throws an <see cref="ArgumentException"/> if <paramref name="tevent"/>, or the tevent it wraps, is a taggregate's tevent.</summary>
   internal static void AssertNotTaggregateTevent(ITevent tevent)
   {
      Argument.NotNull(tevent);
      var unwrapped = (tevent as IPublisherTevent<ITevent>)?.Tevent ?? tevent;
      Argument.Assert(!unwrapped.IsTaggregateTevent,
                      $"{unwrapped.GetType().FullName} is a taggregate tevent, which only its taggregate publishes. A taggregate tevent records a change of its taggregate: published from outside the taggregate, it changes no taggregate, and notifies subscribers of a change that never happened. Have the taggregate publish it, or publish a plain tevent instead.");
   }
}
