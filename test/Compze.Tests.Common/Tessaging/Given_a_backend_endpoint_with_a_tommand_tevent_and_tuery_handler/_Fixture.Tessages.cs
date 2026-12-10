using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Typermedia;
using Compze.Tessaging.Typermedia;

// ReSharper disable ClassNeverInstantiated.Global
// ReSharper disable once UnusedAutoPropertyAccessor.Local

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724  // Type names should not match namespaces
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class MyTommandResult;

public class MyAtMostOnceTypermediaTommandWithResult : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<MyTommandResult>
{
   MyAtMostOnceTypermediaTommandWithResult() {}
   public static MyAtMostOnceTypermediaTommandWithResult Create() => new() { Id = TessageId.New() };
}

public class MyTueryResult;
public class MyTuery : Remotable.NonTransactional.Tueries.Tuery<MyTueryResult>;
///<summary>An exactly-once tevent of no taggregate's, which specifications publish through <see cref="Compze.Tessaging.TessageBus.IUnitOfWorkTeventPublisher"/><br/>
/// and <see cref="Compze.Tessaging.TessageBus.IIndependentTeventPublisher"/> themselves: only a taggregate publishes its own tevents.</summary>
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
public class MyExactlyOnceTommandHandledByTheRemoteEndpoint : Remotable.ExactlyOnce.Tommand;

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

class MyUpdateTaggregateTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
{
   [Obsolete("Used by serializer", error: true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
   // ReSharper disable once UnusedMember.Global
   public MyUpdateTaggregateTommand() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
   public EntityId TaggregateId { get; private set; }
}

public class MyCreateTaggregateTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
{
   [Obsolete("Used by serializer", error: true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
   // ReSharper disable once UnusedMember.Local
   MyCreateTaggregateTommand() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

   MyCreateTaggregateTommand(EntityId taggregateId) => TaggregateId = taggregateId;

   public static MyCreateTaggregateTommand Create() => new(EntityId.New());

   // ReSharper disable once MemberCanBeInternal — Serialized by Compze's serializer
   public EntityId TaggregateId { get; set; }
}

public sealed class MyTaggregate : Taggregate<MyTaggregate, IMyTaggregateTevent, MyTaggregateTevent, IMyTaggregateTevent<IMyTaggregateTevent>, MyTaggregateTevent<MyTaggregateTevent>>
{
   //This test taggregate maintains no state, so no tevent has an applier.
   static readonly TeventRouting<MyTaggregate, IMyTaggregateTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IMyTaggregateTevent>());

   protected override TeventRouting TeventAppliers => Appliers;

   internal MyTaggregate(TaggregateDependencies dependencies) : base(dependencies) {}

   internal void Update() => Publish(new MyTaggregateTevent.Updated());

   internal static void Create(EntityId id, ILocalTypermediaNavigatorSession bus)
   {
      var created = bus.Execute(new TeventStoreApi().Tommands.Create<MyTaggregate>());
      created.Publish(new MyTaggregateTevent.Created(id));
   }
}

public interface IMyTaggregateTevent<out T> : ITaggregateTevent<T> where T : IMyTaggregateTevent;

public interface IMyTaggregateTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
{
   public interface Created : IMyTaggregateTevent, ITaggregateCreatedTevent;
   public interface Updated : IMyTaggregateTevent;
}

public class MyTaggregateTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IMyTaggregateTevent<T> where T : IMyTaggregateTevent;

public class MyTaggregateTevent : TaggregateTeventWithIdentity, IMyTaggregateTevent
{
   MyTaggregateTevent() {}
   MyTaggregateTevent(EntityId accountId) : base(accountId) {}

   public class Created(EntityId accountId) : MyTaggregateTevent(accountId), IMyTaggregateTevent.Created;

   internal class Updated : MyTaggregateTevent, IMyTaggregateTevent.Updated;
}
