using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Administration._private;

///<summary>Navigates the endpoint's own administration API in its own process (<see cref="ITessagingAdministration.ThisEndpoint"/>):<br/>
/// each tuery and tommand of the API is answered or executed against <see cref="EndpointUnderAdministration"/>, with no<br/>
/// transport and no serialization. Refuses any other tuery or tommand, and, as every navigator of remote APIs does, navigating<br/>
/// within a transaction.</summary>
class ThisEndpointAdministrationNavigator(EndpointUnderAdministration endpoint) : IRemoteTypermediaNavigator
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<ThisEndpointAdministrationNavigator>()
                                  .CreatedBy((EndpointUnderAdministration endpoint) => new ThisEndpointAdministrationNavigator(endpoint)));

   readonly EndpointUnderAdministration _endpoint = endpoint;

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery)
   {
      AssertNavigable(tuery);
      return tuery switch
      {
         ICreateMyOwnResultTuery<TResult> createsItsOwnResult => createsItsOwnResult.CreateResult(),
         IAdministrationTuery<TResult> administrationTuery    => await administrationTuery.AnswerAsync(_endpoint).caf(),
         _                                                    => throw new ArgumentException($"{tuery.GetType().FullName} is a tessage of the administration API that neither creates its own result nor is answered by the endpoint.", nameof(tuery))
      };
   }

   public async Task PostAsync(IAtMostOnceTypermediaTommand tommand)
   {
      AssertNavigable(tommand);
      await ((IAdministrationTommand)tommand).ExecuteAsync(_endpoint).caf();
   }

   public Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand) =>
      throw new ArgumentException($"{typermediaTommand.GetType().FullName} is a tommand with a result, and no tommand of the administration API has one.", nameof(typermediaTommand));

   public void Post(IAtMostOnceTypermediaTommand tommand)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      PostAsync(tommand).WaitUnwrappingException();
   }

   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through ResultUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      return PostAsync(typermediaTommand).ResultUnwrappingException();
   }

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through ResultUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      return GetAsync(tuery).ResultUnwrappingException();
   }

   static void AssertNavigable(ITessage tessage)
   {
      Argument.Assert(tessage is IAdministrationTessage,
                      () => $"{nameof(ITessagingAdministration)}.{nameof(ITessagingAdministration.ThisEndpoint)} navigates only the administration API, which {tessage.GetType().FullName} is not of. Navigate the application's typermedia APIs with the {nameof(IRemoteTypermediaNavigator)} the endpoint's container has.");
      TessageValidator.AssertValidToSendRemote(tessage);
   }
}
