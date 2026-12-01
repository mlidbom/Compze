using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Engine.Exceptions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Executes remote tueries in isolated scopes and tommands in fresh units of work. Only a failure from the<br/>
/// handler invocation can trigger another try or a confirmed handler-failure reply.</summary>
class TypermediaHandlerExecutor
{
   readonly TessageHandlerRoster _roster;
   readonly IScopeFactory _scopeFactory;

   TypermediaHandlerExecutor(TessageHandlerRoster roster, IScopeFactory scopeFactory)
   {
      _roster = roster;
      _scopeFactory = scopeFactory;
   }

   public async Task<object> ExecuteTueryAsync(ITessage tuery, CancellationToken token)
   {
      this.Log().Debug($"Executing tuery {tuery.GetType().Name}");
      var handler = _roster.GetTueryHandler(tuery.GetType());
      return await _scopeFactory.ExecuteInIsolatedScopeAsync(scope => RunHandlerAsync(() => handler((ITuery)tuery, scope), token)).caf();
   }

   public async Task<object> ExecuteTommandWithResultAsync(ITessage tommand, CancellationToken token)
   {
      this.Log().Debug($"Executing tommand with result {tommand.GetType().Name}");
      var handler = _roster.GetTommandHandlerWithResult(tommand.GetType());
      return await ExecuteInOwnUnitOfWorkRetryingTheHandlerAsync(unitOfWork => handler((ITommand)tommand, unitOfWork), token).caf();
   }

   public async Task ExecuteVoidTommandAsync(IAtMostOnceTypermediaTommand tommand, CancellationToken token)
   {
      this.Log().Debug($"Executing void tommand {tommand.GetType().Name}");
      var handler = _roster.GetVoidTommandHandler(tommand.GetType());
      await ExecuteInOwnUnitOfWorkRetryingTheHandlerAsync<object?>(async unitOfWork =>
      {
         await handler(tommand, unitOfWork, token).caf();
         return null;
      }, token).caf();
   }

   const int MaxAttempts = 5;

   ///<summary>Runs <paramref name="handler"/> as its own unit of work, and when it throws, runs it again in a new one, up to<br/>
   /// <see cref="MaxAttempts"/> times in all.</summary>
   ///<remarks>A failure after the handler has returned is never retried: it comes from the unit of work's commit, or after it,<br/>
   /// and a commit that the database made can still fail at the caller, such as when the connection drops before the<br/>
   /// acknowledgment arrives. Running the handler again then would commit its effects a second time, and a tommand's<br/>
   /// transactional effects commit at most once for each post.</remarks>
   async Task<TResult> ExecuteInOwnUnitOfWorkRetryingTheHandlerAsync<TResult>(Func<IUnitOfWorkResolver, Task<TResult>> handler, CancellationToken token)
   {
      var remainingAttempts = MaxAttempts;
      while(true)
      {
         try
         {
            return await _scopeFactory.ExecuteUnitOfWorkAsync(unitOfWork => RunHandlerAsync(() => handler(unitOfWork), token)).caf();
         }
         catch(TypermediaHandlerFailure exception) when(!token.IsCancellationRequested && exception.InnerException is not NoHandlerException && --remainingAttempts > 0)
         {
            this.Log().Warning(exception, "Tommand handler failed. Retrying.");
         }
      }
   }

#pragma warning disable CA1031 // Carry the actual handler failure across unit-of-work disposal. A commit or rollback failure supersedes it.
   static async Task<TResult> RunHandlerAsync<TResult>(Func<Task<TResult>> handler, CancellationToken token)
   {
      token.ThrowIfCancellationRequested();
      TResult result;
      try { result = await handler().caf(); }
      catch(Exception failure) when(!token.IsCancellationRequested) { throw new TypermediaHandlerFailure(failure); }
      token.ThrowIfCancellationRequested();
      return result;
   }
#pragma warning restore CA1031

   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.For<TypermediaHandlerExecutor>()
                  .CreatedBy((TessageHandlerRoster roster, IScopeFactory scopeFactory) => new TypermediaHandlerExecutor(roster, scopeFactory)));
}
