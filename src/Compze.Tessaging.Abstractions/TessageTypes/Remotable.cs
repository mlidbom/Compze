using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;

// ReSharper disable RedundantNameQualifier
// ReSharper disable UnusedTypeParameter
// ReSharper disable MemberHidesStaticFromOuterClass
// ReSharper disable once PropertyCanBeMadeInitOnly.Global serializers need setters.

namespace Compze.Tessaging.TessageTypes;

public static class Remotable
{
   public static class AtMostOnce
   {
      //Todo:review: How can we prevent UI's from just defaulting to using a constructor that creates a new guid?
      public class AtMostOnceTypermediaTommand : IAtMostOnceTypermediaTommand
      {
         public TessageId Id { get; protected set; } = TessageId.New();
      }

      public class AtMostOnceTypermediaTommand<TResult> : AtMostOnceTypermediaTommand, IAtMostOnceTypermediaTommand<TResult> where TResult : class
      {
         protected AtMostOnceTypermediaTommand() {}
      }

      ///<summary>The base class of an <see cref="IAtMostOnceTypermediaTommand"/> addressed to one particular endpoint:<br/>
      /// see <see cref="IEndpointAddressedTypermediaTessage"/>.</summary>
      public abstract class EndpointAddressedTypermediaTommand : AtMostOnceTypermediaTommand, IEndpointAddressedTypermediaTommand
      {
         ///<summary>A tommand that only <paramref name="endpoint"/> executes.</summary>
         protected EndpointAddressedTypermediaTommand(EndpointId endpoint)
         {
            Argument.NotNull(endpoint);
            Endpoint = endpoint;
         }

         ///<inheritdoc/>
         public EndpointId Endpoint { get; }
      }

      ///<summary>The base class of an <see cref="IAtMostOnceTypermediaTommand{TResult}"/> addressed to one particular endpoint, whose<br/>
      /// handler returns a <typeparamref name="TResult"/> to its caller: see <see cref="IEndpointAddressedTypermediaTessage"/>.</summary>
      public abstract class EndpointAddressedTypermediaTommand<TResult> : EndpointAddressedTypermediaTommand, IAtMostOnceTypermediaTommand<TResult>, IEndpointAddressedTypermediaTommand<TResult> where TResult : class
      {
         ///<summary>A tommand that only <paramref name="endpoint"/> executes.</summary>
         protected EndpointAddressedTypermediaTommand(EndpointId endpoint) : base(endpoint) {}
      }
   }

   public static class NonTransactional
   {
      public static class Tueries
      {
#pragma warning disable CA1724 //Class name conflicts with namespace name.
         public abstract class Tuery<TResult> : IRemotableTuery<TResult> where TResult : class;
#pragma warning restore CA1724 //Class name conflicts with namespace name.

         ///<summary>The base class of an <see cref="IRemotableTuery{TResult}"/> addressed to one particular endpoint:<br/>
         /// see <see cref="IEndpointAddressedTypermediaTessage"/>.</summary>
         public abstract class EndpointAddressedTuery<TResult> : Tuery<TResult>, IEndpointAddressedTuery<TResult> where TResult : class
         {
            ///<summary>A tuery that only <paramref name="endpoint"/> executes.</summary>
            protected EndpointAddressedTuery(EndpointId endpoint)
            {
               Argument.NotNull(endpoint);
               Endpoint = endpoint;
            }

            ///<inheritdoc/>
            public EndpointId Endpoint { get; }
         }

         public class TaggregateLink<TResult> : Remotable.NonTransactional.Tueries.Tuery<TResult> where TResult : class
         {
            [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
            // ReSharper disable once UnusedMember.Global
            public TaggregateLink() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
            public TaggregateLink(EntityId taggregateId) => TaggregateId = taggregateId;
            public EntityId TaggregateId { get; private set; }
         }

         /// <summary>Implements <see cref="IRemotableResultCreatingTuery{TResult}"/> by calling the default constructor on <typeparamref name="TResult"/></summary>
         public class NewableResultLink<TResult> : Tuery<TResult>, IRemotableResultCreatingTuery<TResult> where TResult : class
         {
            static readonly Func<TResult> Constructor = Internals.SystemBX.ReflectionBX.Constructor.For<TResult>.DefaultConstructor.Instance;
            public TResult CreateResult() => Constructor();
         }
      }

      public static class Tommands
      {
         ///<summary>The base class of an <see cref="INonTransactionalTypermediaTommand"/>: a tommand whose handler runs outside any<br/>
         /// transaction or unit of work, and responds to its caller when it returns.</summary>
         public abstract class TypermediaTommand : INonTransactionalTypermediaTommand
         {
            //review-naming: Remotable.NonTransactional.Tommands.TypermediaTommand, beside Remotable.NonTransactional.Tueries.Tuery (Claude, 2026-12-11).
         }

         ///<summary>The base class of an <see cref="INonTransactionalTypermediaTommand{TResult}"/>, whose handler returns<br/>
         /// a <typeparamref name="TResult"/> to its caller.</summary>
         public abstract class TypermediaTommand<TResult> : TypermediaTommand, INonTransactionalTypermediaTommand<TResult> where TResult : class;

         ///<summary>The base class of an <see cref="INonTransactionalTypermediaTommand"/> addressed to one particular endpoint:<br/>
         /// see <see cref="IEndpointAddressedTypermediaTessage"/>.</summary>
         public abstract class EndpointAddressedTypermediaTommand : TypermediaTommand, IEndpointAddressedTypermediaTommand
         {
            ///<summary>A tommand that only <paramref name="endpoint"/> executes.</summary>
            protected EndpointAddressedTypermediaTommand(EndpointId endpoint)
            {
               Argument.NotNull(endpoint);
               Endpoint = endpoint;
            }

            ///<inheritdoc/>
            public EndpointId Endpoint { get; }
         }

         ///<summary>The base class of an <see cref="INonTransactionalTypermediaTommand{TResult}"/> addressed to one particular endpoint,<br/>
         /// whose handler returns a <typeparamref name="TResult"/> to its caller: see <see cref="IEndpointAddressedTypermediaTessage"/>.</summary>
         public abstract class EndpointAddressedTypermediaTommand<TResult> : EndpointAddressedTypermediaTommand, INonTransactionalTypermediaTommand<TResult>, IEndpointAddressedTypermediaTommand<TResult> where TResult : class
         {
            ///<summary>A tommand that only <paramref name="endpoint"/> executes.</summary>
            protected EndpointAddressedTypermediaTommand(EndpointId endpoint) : base(endpoint) {}
         }
      }
   }

   public static class ExactlyOnce
   {
      public class Tommand : IExactlyOnceTommand
      {
         public TessageId Id { get; private set; }

         protected Tommand()
            : this(Guid.CreateVersion7()) {}

         Tommand(Guid id) => Id = new TessageId(id);
      }
   }
}
