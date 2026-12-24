using Compze.Tessaging;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;

// ReSharper disable ClassNeverInstantiated.Global
// ReSharper disable once UnusedAutoPropertyAccessor.Local

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724  // Type names should not match namespaces
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class MyTommandResult;

public class MyAtMostOnceTypermediaTommandWithResult : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<MyTommandResult>
{
   MyAtMostOnceTypermediaTommandWithResult() {}
   public static MyAtMostOnceTypermediaTommandWithResult Create() => new() { Id = TessageId.New() };
}

public class MyTueryResult;
public class MyTuery : Remotable.NonTransactional.Tueries.Tuery<MyTueryResult>;

///<summary>Published by the Backend's handler of <see cref="MyReceivePaymentTommand"/>, and by specifications themselves, through<br/>
/// <see cref="IUnitOfWorkTeventPublisher"/> and <see cref="IIndependentTeventPublisher"/>.</summary>
public class MyExactlyOnceTevent : IMyPaymentTevent.Received
{
   public TessageId Id { get; private set; } = TessageId.New();
}

///<summary>A payment, whose tevents are exactly-once: none may be lost or handled twice.</summary>
public interface IMyPaymentTevent : IExactlyOnceTevent
{
   ///<summary>The payment was received.</summary>
   interface Received : IMyPaymentTevent;
}
public class MyExactlyOnceTommand : Remotable.ExactlyOnce.Tommand;

///<summary>An exactly-once tommand whose handler lives on the Remote endpoint (<see cref="MyExactlyOnceTommand"/>'s lives on the<br/>
/// Backend), so specifications can send from the Backend toward a handler endpoint that may be down or replaced.</summary>
public class RemoteExactlyOnceTommand : Remotable.ExactlyOnce.Tommand;

///<summary>An exactly-once tommand no endpoint registers a handler for: sending it must fail loud — a tommand routes to<br/>
/// whichever endpoint advertises its type, and nothing advertises this one.</summary>
public class MyUnhandledExactlyOnceTommand : Remotable.ExactlyOnce.Tommand;

///<summary>A price, whose tevents are best-effort, as a stream of quotes is, where a lost quote is superseded by the next: plain<br/>
/// <see cref="IRemotableTevent"/> IS the best-effort delivery tier — best-effort across the wire, no store, no dedup, no retry<br/>
/// (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>).</summary>
public interface IMyPriceTevent : IRemotableTevent
{
   ///<summary>Which publish this was, in publish order — lets specifications assert that best-effort tevents arrive in the order they were published.</summary>
   int SequenceNumber { get; }

   ///<summary>The price was quoted.</summary>
   interface Quoted : IMyPriceTevent;
}

public class MyBestEffortTevent : IMyPriceTevent.Quoted
{
   public int SequenceNumber { get; set; }
}

///<summary>Posted by a client. The Backend's handler publishes an <see cref="IMyPaymentTevent.Received"/>, wrapped in an <see cref="IMyShopTevent{T}"/>.</summary>
public class MyReceivePaymentTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
{
   MyReceivePaymentTommand() {}
   public static MyReceivePaymentTommand Create() => new() { Id = TessageId.New() };
}

///<summary>The wrapper of a publisher that has one of its own: the shop that received the payment.</summary>
public interface IMyShopTevent<out T> : IPublisherTevent<T> where T : IMyPaymentTevent;

public class MyShopTevent<T>(T tevent) : PublisherTevent<T>(tevent), IMyShopTevent<T> where T : IMyPaymentTevent;
