using AccountManagement.Domain.Tevents;
using Compze.Abstractions;
using Compze.DocumentDb;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using JetBrains.Annotations;
using AccountLink = Compze.Teventive.TeventStore.Typermedia.TeventStoreApi.TueryApi.GetTaggregateForUpdateTuery<AccountManagement._private.Domain.Account>;

namespace AccountManagement._private.Domain;

[UsedImplicitly] class EmailToAccountMapper
{
   static DocumentDbApi DocumentDb => new();

   //An account publishes its tevents synchronously, as every taggregate does, so the handler is registered in its synchronous form, and navigates synchronously within its unit of work.
   internal static void RegisterEmailMappingUpdateHandler(IExactlyOnceTeventHandlerRegistrar registrar) => registrar.ForTevent(
      (IAccountTevent.PropertyUpdated.Email emailUpdated, ILocalTypermediaNavigatorSession navigator) =>
      {
         if(emailUpdated.TaggregateVersion > 1)
         {
            var previousAccountVersion = navigator.Execute(InternalApi.Tueries.GetReadOnlyCopyOfVersion(emailUpdated.TaggregateId, emailUpdated.TaggregateVersion - 1));
            navigator.Execute(DocumentDb.Tommands.Delete<AccountLink>(previousAccountVersion.Email.StringValue));
         }

         var newEmail = emailUpdated.Email;
         navigator.Execute(DocumentDb.Tommands.Save(newEmail.StringValue, InternalApi.Tueries.GetForUpdate(emailUpdated.TaggregateId)));
      });

   internal static void RegisterAccountLookupByEmailHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery(
      AccountLookup (InternalApi.Tuery.TryGetByEmailTuery tuery, ILocalTypermediaNavigatorSession navigator) =>
         navigator.Execute(DocumentDb.Tueries.TryGet<AccountLink>(tuery.Email.StringValue)) is Option<AccountLink>.Some accountLink
            ? new AccountLookup.Found(navigator.Execute(accountLink.Value))
            : new AccountLookup.Missing());
}