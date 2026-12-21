

// ReSharper disable MemberCanBeInternal

using Compze.Tessaging.Endpoints;

#pragma warning disable CA1040 //We define a number of empty marker interfaces here that are vital for framework functionality
// ReSharper disable UnusedTypeParameter

namespace Compze.Tessaging.TessageTypes;

///<summary>A message routed by type</summary>
public interface ITessage;

///<summary>A type routed message that informs that something happened.</summary>
public interface ITevent : ITessage
{
   ///<summary>Whether this is a taggregate's tevent: one that records a change of a taggregate, which only that taggregate publishes.<br/>
   /// Compze.Teventive's taggregate tevents say yes.</summary>
   internal bool IsTaggregateTevent => false;
}

public interface IExactlyOneReceiverTessage : ITessage;

///<summary>A type routed message that instructs the receiver to do something.</summary>
public interface ITommand : IExactlyOneReceiverTessage;

//todo:review: Should the commented out type below exist?
//public interface IFireAndForgetTommand : ITommand;

//Transactional behavior marker interfaces
public interface IMustBeSentTransactionally : ITessage;
public interface IMustBeHandledTransactionally : ITessage;
public interface IMustBeSentAndHandledTransactionally : IMustBeSentTransactionally, IMustBeHandledTransactionally;
public interface ICannotBeSentRemotelyFromWithinTransaction : ITessage;

//Typermedia
//todo:review: should the version without a type parameter remain? Could ITypermediaTessage<object> replace what it does today?
public interface ITypermediaTessage : ICannotBeSentRemotelyFromWithinTransaction, IExactlyOneReceiverTessage;
///<summary>A typermedia tessage whose handler must return a non-null instance of <typeparamref name="TResult"/>.</summary>
public interface ITypermediaTessage<out TResult> : ITypermediaTessage where TResult : class
{
   ///<summary>The result type the tessage declares, including when accessed through a covariant interface.</summary>
   internal Type ResultType
   {
      //review-naming: ResultType refers to the declaration on the tessage.
      get => typeof(TResult);
   }
}
public interface ITommand<out TResult> : ITommand, ITypermediaTessage<TResult> where TResult : class;

//todo:review: should the version without a type parameter remain? Could ITuery<object> replace what it does today?
public interface ITuery : ITypermediaTessage;
public interface ITuery<out TResult> : ITuery, ITypermediaTessage<TResult> where TResult : class;

///<summary>Many resources in a hypermedia API do not actually need access to backend data. The data in the tuery is sufficient to create the result. For such tueries implement this interface. That way no network roundtrip is required to perform the tuery.</summary>
public interface IResultCreatingTuery<out TResult> : ITuery<TResult> where TResult : class
{
   TResult CreateResult();
}

//Note that when you look at a strictly local tessage you have guarantees about its behavior that you don't have looking at just tessage with the absence of an explicit IRemotable declaration.
//The concrete types implementing the interfaces might have been remotable, making for lost guarantees.
//With the strictly local message types we can implement behavioral guarantees in frameworks, forbidding nonsensical combinations.
public interface IStrictlyLocalTessage;


//todo:review: Should the commented out type below exist?
//public interface IStrictlyLocalTevent : ITevent, IStrictlyLocalTessage;
//todo:review: should this inherit IMustBeSentTransactionally?
public interface IStrictlyLocalTommand : ITommand, IMustBeSentTransactionally, IStrictlyLocalTessage;
public interface IStrictlyLocalTommand<out TResult> : ITommand<TResult>, IStrictlyLocalTommand where TResult : class;
public interface IStrictlyLocalTuery<TTuery, out TResult> : ITuery<TResult>, IStrictlyLocalTessage where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class;
public interface IRemotableTessage : ITessage;
public interface IRemotableTevent : ITevent, IRemotableTessage;
public interface IRemotableTommand : ITommand, IRemotableTessage;
public interface IRemotableTommand<out TResult> : ITommand<TResult>, IRemotableTommand where TResult : class;
public interface IRemotableTuery<out TResult> : ITuery<TResult>, IRemotableTessage where TResult : class;

//Clients that are not .NET types need to send the query to the closest .NET endpoint before that will bounce the result back.
public interface IRemotableResultCreatingTuery<out TResult> : IRemotableTuery<TResult>, IResultCreatingTuery<TResult> where TResult : class;

public interface ITessageWithIdentity : ITessage
{
   ///<summary>Uniquely identifies exactly one <see cref="ITessageWithIdentity"/> Must be generated when the tessage is created and then never modified. Used by the infrastructure to implement delivery guarantees such as at-[most|least] once.</summary>
   TessageId Id { get; }
}

///<summary>A tessage that is delivered until it arrives, and whose handling is retried while it fails: for as long as the<br/>
/// receiving endpoint's retry policy allows, giving up after 5 minutes unless it declares otherwise. Then the tessage is<br/>
/// marked failed and not handled again until an administrator retries it.</summary>
public interface IAtLeastOnceTessage : ITessageWithIdentity, IRemotableTessage;

///<summary>A tessage whose handler's transactional effects commit no more than once each time it is sent.<br/>
/// A handler that throws may be run again, in a new transaction, so what it does outside its transaction can happen more than once.</summary>
///<remarks>Guaranteed by transactions, and by nothing handling the tessage again once its handling has committed:<br/>
/// an <see cref="IExactlyOnceTessage"/> is deduplicated by its <see cref="ITessageWithIdentity.Id"/>, and an<br/>
/// <see cref="IAtMostOnceTypermediaTommand"/> is never sent again.</remarks>
public interface IAtMostOnceTessage : ITessageWithIdentity, IRemotableTessage, IMustBeHandledTransactionally;

///<summary>A tommand that a caller posts through a typermedia navigator, waiting for its handler's result or failure, and that any<br/>
/// endpoint may serve: either an <see cref="IAtMostOnceTypermediaTommand"/>, whose handler runs in a unit of work of its own, or an<br/>
/// <see cref="INonTransactionalTypermediaTommand"/>, whose handler runs outside any. A tommand declares one of the two: a type<br/>
/// that is only this has no handler kind to serve it.</summary>
public interface IRemotableTypermediaTommand : IRemotableTommand, ITypermediaTessage
{
   //review-naming: IRemotableTypermediaTommand, the common base of the two kinds of tommand a typermedia navigator posts (Claude, 2026-12-11).
}

///<summary>An <see cref="IRemotableTypermediaTommand"/> whose handler returns a <typeparamref name="TResult"/> to its caller.</summary>
public interface IRemotableTypermediaTommand<out TResult> : IRemotableTypermediaTommand, IRemotableTommand<TResult> where TResult : class;

//todo:review: should the version without a type parameter remain?
public interface IAtMostOnceTypermediaTommand : IAtMostOnceTessage, IRemotableTypermediaTommand;
public interface IAtMostOnceTypermediaTommand<out TResult> : IAtMostOnceTypermediaTommand, IRemotableTypermediaTommand<TResult> where TResult : class;

///<summary>A typermedia tommand whose handler runs outside any transaction or unit of work, as a tuery's handler does: for a tommand<br/>
/// that acts outside the database, such as typing into another program, starting a process or running Git. Its caller gets the<br/>
/// handler's result when the handler returns, and its failure when it throws.</summary>
///<remarks>The handler runs once for each post and is never run again, so a failure leaves done what it did before it threw:<br/>
/// unlike an <see cref="IAtMostOnceTypermediaTommand"/>, whose unit of work rolls its transactional effects back. Nothing limits how<br/>
/// long it runs but the call's deadline, which cancels the token it is passed.</remarks>
public interface INonTransactionalTypermediaTommand : IRemotableTypermediaTommand
{
   //review-naming: INonTransactionalTypermediaTommand, after the NonTransactional of the tueries' base classes and of the
   //   at-least-once tommands' handlers (Claude, 2026-12-11).
}

///<summary>An <see cref="INonTransactionalTypermediaTommand"/> whose handler returns a <typeparamref name="TResult"/> to its caller.</summary>
public interface INonTransactionalTypermediaTommand<out TResult> : INonTransactionalTypermediaTommand, IRemotableTypermediaTommand<TResult> where TResult : class;

///<summary>A tuery or typermedia tommand addressed to one particular endpoint. The navigator sends it to <see cref="Endpoint"/>,<br/>
/// however many endpoints handle its type. For an API that several endpoints serve, such as each running instance of an application.<br/>
/// Every other remotable typermedia tessage goes to the one endpoint that handles its type.</summary>
///<remarks>The address is part of the tessage, as the host is part of a URL. The API that creates a tuery or tommand sets it, as it sets<br/>
/// any other value the tessage carries, and it never changes. So code that navigates the API takes the tuery or tommand from the<br/>
/// resource it holds, and never needs to know which endpoint serves it.</remarks>
public interface IEndpointAddressedTypermediaTessage : ITypermediaTessage, IRemotableTessage
{
   //review-naming: IEndpointAddressedTypermediaTessage, and IEndpointAddressedTuery, IEndpointAddressedTypermediaTommand and the
   //   EndpointAddressed... base classes in Remotable after it (Claude, 2026-12-21).

   ///<summary>The only endpoint that executes the tessage. It is set when the tessage is created and never changes.</summary>
   EndpointId Endpoint { get; }
}

///<summary>An <see cref="IRemotableTuery{TResult}"/> addressed to one particular endpoint: see <see cref="IEndpointAddressedTypermediaTessage"/>.</summary>
public interface IEndpointAddressedTuery<out TResult> : IEndpointAddressedTypermediaTessage, IRemotableTuery<TResult> where TResult : class;

///<summary>An <see cref="IRemotableTypermediaTommand"/> addressed to one particular endpoint: see <see cref="IEndpointAddressedTypermediaTessage"/>.<br/>
/// Like any typermedia tommand it also declares its kind, <see cref="IAtMostOnceTypermediaTommand"/> or<br/>
/// <see cref="INonTransactionalTypermediaTommand"/>.</summary>
public interface IEndpointAddressedTypermediaTommand : IEndpointAddressedTypermediaTessage, IRemotableTypermediaTommand;

///<summary>An <see cref="IEndpointAddressedTypermediaTommand"/> whose handler returns a <typeparamref name="TResult"/> to its caller.</summary>
public interface IEndpointAddressedTypermediaTommand<out TResult> : IEndpointAddressedTypermediaTommand, IRemotableTypermediaTommand<TResult> where TResult : class;

///<summary>A tessage whose handler's transactional effects commit exactly once, in the order it was sent in: guaranteed by<br/>
/// infrastructure through deduplication, retries and transactions, for as long as the receiving endpoint's retry policy allows.<br/>
/// A tessage it marks failed leaves the order. A handler that throws is run again, in a new transaction, so what<br/>
/// it does outside its transaction can happen more than once.</summary>
public interface IExactlyOnceTessage : IMustBeSentAndHandledTransactionally, IAtMostOnceTessage, IAtLeastOnceTessage;

public interface IExactlyOnceTevent : IRemotableTevent, IExactlyOnceTessage;
///<summary>A tommand delivered durably to one receiver. Its handler may run again after an interrupted handling attempt.
/// Its transactional result commits once.</summary>
public interface IAtLeastOnceTommand : IRemotableTommand, IAtLeastOnceTessage, IMustBeSentTransactionally;

public interface IExactlyOnceTommand : IAtLeastOnceTommand, IExactlyOnceTessage;

///<summary>
/// Distinguishes tevents from each other by who published them.
/// These are needed because when a raw tevent of the same type is published by more than one publisher* they cannot be distinguished from each other by type
/// and thus cannot be subscribed to precisely.
///
/// To fix this, different publishers should wrap the tevents in another tevent that identifies the publisher by its type.
/// For example,
/// 
/// <code>
/// <![CDATA[
///   IAnimalTevent<out T> : IPublisherTevent<T> {} //Make sure to use your own base type so that you cann subscribe to the whole hierarchy
///   IMammalTevent<out T> : IAnimalTevent<T> {}
///   IZebraTevent<out T> : IMammalTevent<T> {}
///   ITigerTevent<out T> : IMammalTevent<T> {}
/// ]]>
/// </code>
/// 
/// The built-in taggregate and teventive base classes already do this automatically.
/// 
/// * For example, when teventives inherit, or compose, each other.
/// </summary>
public interface IPublisherTevent<out TTevent> : ITevent
   where TTevent : ITevent
{
   TTevent Tevent { get; }
}
