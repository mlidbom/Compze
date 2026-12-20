using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Specifications.ExactlyOnce;

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once tommand whose handler waits for its cancellation token to be canceled.</summary>
public class CancellationWaitingTommand : Remotable.ExactlyOnce.Tommand;

#pragma warning disable CA1040 // Marker interfaces used for type-routing — a tevent's interface hierarchy IS its routing
///<summary>The tevents of the specifications of a handler waiting for its cancellation token to be canceled.</summary>
public interface ICancellationTevent : ITevent
{
   ///<summary>A tevent whose handler waits for its cancellation token to be canceled.</summary>
   interface WithCancellationWaitingHandler : ICancellationTevent;
}
#pragma warning restore CA1040

public class CancellationWaitingTevent : ICancellationTevent.WithCancellationWaitingHandler;

///<summary>An exactly-once tommand no endpoint handles: a send of it waits for a receiver to bind it to.</summary>
public class UnhandledTommand : Remotable.ExactlyOnce.Tommand;

///<summary>An exactly-once tommand whose handler is on the endpoint that sends it, not deferred: a send of it runs the handler inline,<br/>
/// in the sender's unit of work.</summary>
public class InlineTommand : Remotable.ExactlyOnce.Tommand;

///<summary>A step of a flow, handled by a deferred handler: its number, and how many steps its handler sends after it, one at<br/>
/// a time, each to the endpoint itself.</summary>
public class DeferredStep : Remotable.ExactlyOnce.Tommand
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public DeferredStep() {}
   public DeferredStep(int number, int stepsAfterIt = 0)
   {
      Number = number;
      StepsAfterIt = stepsAfterIt;
   }

   // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
   public int Number { get; set; }
   public int StepsAfterIt { get; set; }
   // ReSharper restore PropertyCanBeMadeInitOnly.Global
}

///<summary>A tessage of the handling order's specifications, numbered in the order the specification sends or publishes it.</summary>
public interface INumberedTessage
{
   int Number { get; }
}

///<summary>A step whose deferred handler is unordered.</summary>
public class UnorderedStep : Remotable.ExactlyOnce.Tommand, INumberedTessage
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public UnorderedStep() {}
   public UnorderedStep(int number) => Number = number;

   // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
   public int Number { get; set; }
}

///<summary>A step whose deferred handler is ordered.</summary>
public class OrderedStep : Remotable.ExactlyOnce.Tommand, INumberedTessage
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public OrderedStep() {}
   public OrderedStep(int number) => Number = number;

   // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
   public int Number { get; set; }
}

///<summary>A step of the ordering partitions' specifications: numbered in the order the specification sends it, with the key of<br/>
/// the thing it concerns, which the endpoint's ordering partitioner uses as the partition key, or no key, for which it returns null. One made<br/>
/// by <see cref="CreateUndeserializable"/> fails every deserialization, as a body that the receiving endpoint's version of<br/>
/// the step's type can't read would.</summary>
public class KeyedStep : Remotable.ExactlyOnce.Tommand, INumberedTessage
{
   bool _failDeserialization;

   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public KeyedStep() {}
   public KeyedStep(int number, string? key)
   {
      Number = number;
      Key = key;
   }

   ///<summary>A step numbered <paramref name="number"/>, of <paramref name="key"/>, that no endpoint can deserialize: each<br/>
   /// deserialization fails with an <see cref="IntentionalDeserializationFailureException"/>.</summary>
   public static KeyedStep CreateUndeserializable(int number, string key) => new(number, key) { _failDeserialization = true };

   // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
   public int Number { get; set; }
   public string? Key { get; set; }
   // ReSharper restore PropertyCanBeMadeInitOnly.Global

   ///<summary>Whether no endpoint can deserialize the step. Deserializing sets it, which is where such a step fails.</summary>
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public bool NoEndpointCanDeserializeIt
   {
      get => _failDeserialization;
      set => _failDeserialization = value ? throw IntentionalDeserializationFailureException.CreateForUndeserializableTommand() : value;
   }
}

///<summary>An at-least-once tommand of the ordering partitions' specifications, for a step outside the domain database: numbered in<br/>
/// the order the specification sends it, with the key of the thing it concerns, which the endpoint's ordering partitioner names its<br/>
/// partition by, or no key, for which it returns null.</summary>
public sealed class KeyedOutsideStep(int number, string? key) : IAtLeastOnceTommand, INumberedTessage
{
   public int Number { get; } = number;
   public string? Key { get; } = key;
   public TessageId Id { get; } = TessageId.New();
}

///<summary>An exactly-once tommand whose handler, which isn't deferred, is unordered.</summary>
public class UnorderedTommand : Remotable.ExactlyOnce.Tommand, INumberedTessage
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public UnorderedTommand() {}
   public UnorderedTommand(int number) => Number = number;

   // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
   public int Number { get; set; }
}

///<summary>The exactly-once tevents of the handling order's specifications, numbered in the order the specification publishes them.</summary>
public interface IHandlingOrderTevent : IExactlyOnceTevent, INumberedTessage
{
   ///<summary>An exactly-once tevent every handler of which is unordered.</summary>
   interface Unordered : IHandlingOrderTevent;

   ///<summary>An exactly-once tevent one of whose handlers is ordered, and the other is unordered.</summary>
   interface WithOrderedHandler : IHandlingOrderTevent;
}

public class UnorderedTevent : IHandlingOrderTevent.Unordered
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public UnorderedTevent() {}
   public UnorderedTevent(int number) => Number = number;

   // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
   public TessageId Id { get; set; } = TessageId.New();
   public int Number { get; set; }
   // ReSharper restore PropertyCanBeMadeInitOnly.Global
}

public class TeventWithOrderedHandler : IHandlingOrderTevent.WithOrderedHandler
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public TeventWithOrderedHandler() {}
   public TeventWithOrderedHandler(int number) => Number = number;

   // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
   public TessageId Id { get; set; } = TessageId.New();
   public int Number { get; set; }
   // ReSharper restore PropertyCanBeMadeInitOnly.Global
}

///<summary>A tessage of the transaction timeout's specifications, named by the specification so that its handler can determine how<br/>
/// many handling attempts it has made.</summary>
public interface INamedTessage
{
   string Name { get; }
}

///<summary>A step whose deferred handler's registration chooses a transaction timeout of a second.</summary>
public class OneSecondTransactionTimeoutStep : Remotable.ExactlyOnce.Tommand, INamedTessage
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public OneSecondTransactionTimeoutStep() {}
   public OneSecondTransactionTimeoutStep(string name) => Name = name;

   // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
   public string Name { get; set; } = "";
}

///<summary>An exactly-once tommand whose handler, which isn't deferred, has a registration that chooses a transaction timeout<br/>
/// of a second.</summary>
public class OneSecondTransactionTimeoutTommand : Remotable.ExactlyOnce.Tommand, INamedTessage
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public OneSecondTransactionTimeoutTommand() {}
   public OneSecondTransactionTimeoutTommand(string name) => Name = name;

   // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
   public string Name { get; set; } = "";
}

///<summary>The exactly-once tevents of the transaction timeout's specifications, named by the specification.</summary>
public interface ITransactionTimeoutTevent : IExactlyOnceTevent, INamedTessage
{
   ///<summary>An exactly-once tevent every handler of which has a registration that chooses a transaction timeout of a second.</summary>
   interface WithOneSecondTimeoutForAllHandlers : ITransactionTimeoutTevent;

   ///<summary>An exactly-once tevent one of whose handlers has a registration that chooses a transaction timeout of a second, and<br/>
   /// the other a registration that chooses none.</summary>
   interface WithOneSecondTimeoutForOneHandler : ITransactionTimeoutTevent;
}

public class OneSecondTransactionTimeoutTevent : ITransactionTimeoutTevent.WithOneSecondTimeoutForAllHandlers
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public OneSecondTransactionTimeoutTevent() {}
   public OneSecondTransactionTimeoutTevent(string name) => Name = name;

   // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
   // ReSharper restore PropertyCanBeMadeInitOnly.Global
}

public class TeventWithOneSecondTimeoutHandler : ITransactionTimeoutTevent.WithOneSecondTimeoutForOneHandler
{
   // ReSharper disable once UnusedMember.Global Used by the serializer.
   public TeventWithOneSecondTimeoutHandler() {}
   public TeventWithOneSecondTimeoutHandler(string name) => Name = name;

   // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
   // ReSharper restore PropertyCanBeMadeInitOnly.Global
}

///<summary>A step whose deferred handler completes its task on a thread of its own.</summary>
public class DedicatedThreadCompletionStep : Remotable.ExactlyOnce.Tommand;

///<summary>The exactly-once tevents of the specifications of handlers that complete their tasks on threads of their own.</summary>
public interface ITaskCompletionTevent : IExactlyOnceTevent
{
   ///<summary>An exactly-once tevent whose first handler completes its task on a thread of its own.</summary>
   interface WithFirstHandlerCompletingOnDedicatedThread : ITaskCompletionTevent;
}

public class DedicatedThreadFirstHandlerCompletionTevent : ITaskCompletionTevent.WithFirstHandlerCompletingOnDedicatedThread
{
   // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
   public TessageId Id { get; set; } = TessageId.New();
}
