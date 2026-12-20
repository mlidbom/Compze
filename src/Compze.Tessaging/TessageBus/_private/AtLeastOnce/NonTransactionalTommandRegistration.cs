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
   internal abstract int MaximumConcurrentHandlingAttempts { get; }
   internal abstract TimeSpan HandlingAttemptTimeout { get; }
   internal abstract Task<TommandHandlerResult> InvokeAsync(IAtLeastOnceTommand tommand, IScopeResolver scope, TommandHandlingAttemptLifetime lifetime);
   internal abstract ITommandRetryDecision AfterFailure(IAtLeastOnceTommand tommand, IFailedTommandHandlingAttempt failure);
   internal abstract TommandHandlerResult OnGivingUp(IAtLeastOnceTommand tommand, IGivingUpContext context);

   ///<summary>Whether to mark a permanent failure, such as an unreadable tommand, on the first handling attempt.<br/>
   /// Only <see cref="RetryPolicy.RetryForever"/> retries. A custom policy requires the deserialized tommand.</summary>
   internal abstract bool GivesUpOnPermanentFailure { get; }

   internal static NonTransactionalTommandRegistration Create<TTommand>(Func<TTommand, IScopeResolver, Func<TommandHandlerResult>> bind, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand =>
      new Registration<TTommand>(policy, (tommand, scope, lifetime) => Task.RunOnDedicatedThreadAsync(() =>
      {
         try
         {
            var handler = bind(tommand, scope);
            lifetime.StartInvocation();
            return handler();
         }
         finally { lifetime.OnInvocationEnded(); }
      }));

   internal static NonTransactionalTommandRegistration Create<TTommand>(Func<TTommand, IScopeResolver, Func<Task<TommandHandlerResult>>> bind, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand =>
      new Registration<TTommand>(policy, (tommand, scope, lifetime) => Task.Run(async () =>
      {
         try
         {
            var handler = bind(tommand, scope);
            lifetime.StartInvocation();
            return await handler().caf();
         }
         finally { lifetime.OnInvocationEnded(); }
      }));

   sealed class Registration<TTommand> : NonTransactionalTommandRegistration where TTommand : IAtLeastOnceTommand
   {
      readonly Func<TTommand, IScopeResolver, TommandHandlingAttemptLifetime, Task<TommandHandlerResult>> _invoke;
      readonly TommandExecutionPolicy<TTommand> _policy;

      internal Registration(TommandExecutionPolicy<TTommand> policy, Func<TTommand, IScopeResolver, TommandHandlingAttemptLifetime, Task<TommandHandlerResult>> invoke)
      {
         Argument.NotNull(policy);
         Argument.NotNull(policy.RetryPolicy);
         Argument.Assert(policy.MaximumConcurrentHandlingAttempts > 0 && policy.CancelHandlingAttemptAfter > TimeSpan.Zero);
         Argument.Assert(!typeof(IMustBeHandledTransactionally).IsAssignableFrom(typeof(TTommand)),
                         $"{typeof(TTommand)} requires transactional handling and cannot use a nontransactional handler.");
         _invoke = invoke;
         _policy = policy;
      }

      internal override int MaximumConcurrentHandlingAttempts => _policy.MaximumConcurrentHandlingAttempts;
      internal override TimeSpan HandlingAttemptTimeout => _policy.CancelHandlingAttemptAfter;
      internal override Task<TommandHandlerResult> InvokeAsync(IAtLeastOnceTommand tommand, IScopeResolver scope, TommandHandlingAttemptLifetime lifetime) => _invoke((TTommand)tommand, scope, lifetime);
      internal override ITommandRetryDecision AfterFailure(IAtLeastOnceTommand tommand, IFailedTommandHandlingAttempt failure) => _policy.RetryPolicy.AfterFailure((TTommand)tommand, failure);
      internal override TommandHandlerResult OnGivingUp(IAtLeastOnceTommand tommand, IGivingUpContext context)
         => _policy.OnGivingUp is {} produce ? produce((TTommand)tommand, context) : new TommandHandlerResult();

      internal override bool GivesUpOnPermanentFailure => _policy.RetryPolicy is not RetryPolicy { GivesUpOnAFailureNoTryCanMend: false };
   }
}
