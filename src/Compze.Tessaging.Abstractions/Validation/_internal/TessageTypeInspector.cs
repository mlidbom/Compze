using System.Reflection;
using Compze.Internals.SystemBX.CollectionsBX.GenericBX;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;

using Compze.Tessaging.Validation._private;

namespace Compze.Tessaging.Validation._internal;

static class TessageTypeInspector
{
   static readonly TessageTypeDesignRule[] TessageTypeDesignRules =
   [
      new TessageInterfaceRequirement(),
      new TommandTeventExclusion(),
      new TommandTueryExclusion(),
      new TeventTueryExclusion(),
      new RemotableStrictlyLocalExclusion(),
      new TransactionalSenderConflictRule(),
      new GenericWrapperTeventCovarianceRule()
   ];

   static readonly IMonitor Monitor = IMonitor.New();

   static IReadOnlySet<Type> _successfullyInspectedSubscribableTypes = new HashSet<Type>();
   public static void AssertValidForSubscription(Type type)
   {
      if(_successfullyInspectedSubscribableTypes.Contains(type)) return;

      Monitor.Locked(() =>
      {
         if(!type.Is<ITevent>()) throw new Exception($"You can only subscribe to subtypes of {typeof(ITevent).GetFullNameCompilable()}");
         if(!type.IsInterface) throw new Exception($"{type.GetFullNameCompilable()} is not an interface. You can only subscribe to tevent interfaces because as soon as you subscribe to classes you lose the guarantees of semantic routing since classes do not support multiple inheritance.");
         AssertDesignRules(type);
         Interlocked.Exchange(ref _successfullyInspectedSubscribableTypes, _successfullyInspectedSubscribableTypes.AddToCopy(type));
      });
   }

   static IReadOnlySet<Type> _successfullyInspectedTypes = new HashSet<Type>();
   public static void AssertValid(Type type)
   {
      if(_successfullyInspectedTypes.Contains(type)) return;

      Monitor.Locked(() =>
      {
         if(_successfullyInspectedTypes.Contains(type)) return;

         AssertDesignRules(type);

         Interlocked.Exchange(ref _successfullyInspectedTypes, _successfullyInspectedTypes.AddToCopy(type));
      });
   }

   static void AssertDesignRules(Type type)
   {
      foreach(var rule in TessageTypeDesignRules) rule.AssertFulfilledBy(type);
   }

   abstract class TessageTypeDesignRule
   {
      internal abstract void AssertFulfilledBy(Type type);
   }

   abstract class SimpleTessageTypeDesignRule : TessageTypeDesignRule
   {
      protected abstract bool IsInvalid(Type type);
      protected abstract string GetViolationMessage(Type type);

      internal override void AssertFulfilledBy(Type type)
      {
         if(IsInvalid(type))
         {
            throw new TessageTypeDesignViolationException(GetViolationMessage(type));
         }
      }
   }

   class TessageInterfaceRequirement : SimpleTessageTypeDesignRule
   {
      protected override bool IsInvalid(Type type) => !type.Implements<ITessage>();
      protected override string GetViolationMessage(Type type) => $"{type.GetFullNameCompilable()} does not implement {typeof(ITessage).GetFullNameCompilable()}";
   }

   class MutuallyExclusiveInterfaces<TInterface1, TInterface2> : SimpleTessageTypeDesignRule
   {
      protected override bool IsInvalid(Type type) => typeof(TInterface1).IsAssignableFrom(type) && typeof(TInterface2).IsAssignableFrom(type);
      protected override string GetViolationMessage(Type type) => $"{type.GetFullNameCompilable()} implements both {typeof(TInterface1).GetFullNameCompilable()} and {typeof(TInterface2).GetFullNameCompilable()}";
   }

   class TommandTeventExclusion : MutuallyExclusiveInterfaces<ITommand, ITevent>;

   class TommandTueryExclusion : MutuallyExclusiveInterfaces<ITommand, ITuery<object>>;

   class TeventTueryExclusion : MutuallyExclusiveInterfaces<ITevent, ITuery<object>>;

   class RemotableStrictlyLocalExclusion : MutuallyExclusiveInterfaces<IRemotableTessage, IStrictlyLocalTessage>;

   //Todo: Resolve the contradiction in the transaction markers. The explicit local exemption is temporary.
   //   A strictly local tessage can require a transactional sender because it can never be sent remotely.
   class TransactionalSenderConflictRule : SimpleTessageTypeDesignRule
   {
      protected override bool IsInvalid(Type type) => type.Is<IMustBeSentTransactionally>()
                                                   && type.Is<ICannotBeSentRemotelyFromWithinTransaction>()
                                                   && !type.Is<IStrictlyLocalTessage>();

      protected override string GetViolationMessage(Type type) =>
         $"{type.GetFullNameCompilable()} implements both {typeof(IMustBeSentTransactionally).GetFullNameCompilable()} and {typeof(ICannotBeSentRemotelyFromWithinTransaction).GetFullNameCompilable()} without implementing {typeof(IStrictlyLocalTessage).GetFullNameCompilable()}. For a tessage that may be sent remotely that is a contradiction: it must be sent from within a transaction, yet may never be sent remotely from within one. Declare the tessage {typeof(IStrictlyLocalTessage).GetFullNameCompilable()} if it never travels remotely, or drop one of the two transactional markers.";
   }

   class GenericWrapperTeventCovarianceRule : TessageTypeDesignRule
   {
      internal override void AssertFulfilledBy(Type type)
      {
         if(type.Is<IPublisherTevent<ITevent>>())
         {
            var allInterfaces = type.GetInterfaces().ToList();
            if(type.IsInterface) allInterfaces.Add(type);

            var wrapperInterfaces = allInterfaces.Where(@interface => @interface.Is<IPublisherTevent<ITevent>>()).ToArray();
            var nonGeneric = wrapperInterfaces.FirstOrDefault(@interface => !@interface.IsGenericType);
            if(nonGeneric != null) throw new TessageTypeDesignViolationException($"{nonGeneric.GetFullNameCompilable()} implements {typeof(IPublisherTevent<>).GetFullNameCompilable()} but is not generic. This means that routing based on the covariance of the wrapping type is impossible and thus semantic routing breaks down.");

            var nonCovariantWrapper = wrapperInterfaces.FirstOrDefault(@interface => !@interface.GetGenericTypeDefinition().GetGenericArguments()[0].GenericParameterAttributes.HasFlag(GenericParameterAttributes.Covariant));
            if(nonCovariantWrapper != null) throw new TessageTypeDesignViolationException($"{nonCovariantWrapper.GetFullNameCompilable()} implements {typeof(IPublisherTevent<>).GetFullNameCompilable()} but does not declare the type parameter as covariant(out). If the type parameter is not covariant routing to derived types does not work because they are not assignable to the base interface type");
         }
      }
   }
}
