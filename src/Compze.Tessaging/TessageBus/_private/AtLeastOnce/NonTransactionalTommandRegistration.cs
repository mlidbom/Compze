using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The method and execution policy registered for one concrete at-least-once tommand type.</summary>
abstract class NonTransactionalTommandRegistration
{
   internal abstract int MaximumConcurrentTries { get; }
   internal abstract TimeSpan CancelTryAfter { get; }
   internal abstract Task<TommandHandlerResult> InvokeAsync(IAtLeastOnceTommand tommand, IScopeResolver scope, TommandTryLifetime lifetime);
   internal abstract ITommandRetryDecision AfterFailure(IAtLeastOnceTommand tommand, IFailedTommandHandlingAttempt failure);
   internal abstract TommandHandlerResult OnGivingUp(IAtLeastOnceTommand tommand, IGivingUpContext context);

   ///<summary>Whether a tommand whose failure no try can mend, such as one the endpoint can't deserialize, is marked failed at its<br/>
   /// first try: unless the policy is <see cref="RetryPolicy.RetryForever"/>. A policy of the consumer's own can't be asked, since<br/>
   /// it takes the tommand: it gives up.</summary>
   internal abstract bool GivesUpOnAFailureNoTryCanMend { get; }

   internal static NonTransactionalTommandRegistration For<TTommand>(Func<TTommand, IScopeResolver, Func<TommandHandlerResult>> bind, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand =>
      new Registration<TTommand>(policy, (tommand, scope, lifetime) => Task.RunOnDedicatedThreadAsync(() =>
      {
         try
         {
            var handler = bind(tommand, scope);
            lifetime.BeginInvocation();
            return handler();
         }
         finally { lifetime.Returned(); }
      }));

   internal static NonTransactionalTommandRegistration For<TTommand>(Func<TTommand, IScopeResolver, Func<Task<TommandHandlerResult>>> bind, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand =>
      new Registration<TTommand>(policy, (tommand, scope, lifetime) => Task.Run(async () =>
      {
         try
         {
            var handler = bind(tommand, scope);
            lifetime.BeginInvocation();
            return await handler().caf();
         }
         finally { lifetime.Returned(); }
      }));

   sealed class Registration<TTommand> : NonTransactionalTommandRegistration where TTommand : IAtLeastOnceTommand
   {
      readonly Func<TTommand, IScopeResolver, TommandTryLifetime, Task<TommandHandlerResult>> _invoke;
      readonly TommandExecutionPolicy<TTommand> _policy;

      internal Registration(TommandExecutionPolicy<TTommand> policy, Func<TTommand, IScopeResolver, TommandTryLifetime, Task<TommandHandlerResult>> invoke)
      {
         Argument.NotNull(policy);
         Argument.NotNull(policy.RetryPolicy);
         Argument.Assert(policy.MaximumConcurrentHandlingAttempts > 0 && policy.CancelHandlingAttemptAfter > TimeSpan.Zero);
         Argument.Assert(!typeof(IMustBeHandledTransactionally).IsAssignableFrom(typeof(TTommand)),
                         $"{typeof(TTommand)} requires transactional handling and cannot use a nontransactional handler.");
         _invoke = invoke;
         _policy = policy;
      }

      internal override int MaximumConcurrentTries => _policy.MaximumConcurrentHandlingAttempts;
      internal override TimeSpan CancelTryAfter => _policy.CancelHandlingAttemptAfter;
      internal override Task<TommandHandlerResult> InvokeAsync(IAtLeastOnceTommand tommand, IScopeResolver scope, TommandTryLifetime lifetime) => _invoke((TTommand)tommand, scope, lifetime);
      internal override ITommandRetryDecision AfterFailure(IAtLeastOnceTommand tommand, IFailedTommandHandlingAttempt failure) => _policy.RetryPolicy.AfterFailure((TTommand)tommand, failure);
      internal override TommandHandlerResult OnGivingUp(IAtLeastOnceTommand tommand, IGivingUpContext context)
         => _policy.OnGivingUp is {} produce ? produce((TTommand)tommand, context) : new TommandHandlerResult();

      internal override bool GivesUpOnAFailureNoTryCanMend => _policy.RetryPolicy is not RetryPolicy { GivesUpOnAFailureNoTryCanMend: false };
   }
}
