using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

// ReSharper disable MemberCanBeInternal serialization...

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>An exactly-once tommand that a <see cref="SenderAndReceiver"/>'s Sender sends to its Receiver, to measure how many<br/>
/// the two get through a second.</summary>
public class ThroughputTommand : Remotable.ExactlyOnce.Tommand;

///<summary>An exactly-once tevent that a <see cref="SenderAndReceiver"/>'s Sender publishes to its Receiver, to measure how many<br/>
/// the two get through a second.</summary>
public interface IThroughputTevent : IExactlyOnceTevent
{
   ///<summary>The Sender published it.</summary>
   interface Published : IThroughputTevent;
}

///<summary>The <see cref="IThroughputTevent.Published"/> a <see cref="SenderAndReceiver"/>'s Sender publishes.</summary>
public class ThroughputTevent : IThroughputTevent.Published
{
   public TessageId Id { get; private set; } = TessageId.New();
}
