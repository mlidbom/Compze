using AccountManagement.Tapi;
using AccountManagement.Domain;
using AccountManagement.Domain.Tevents;
using AccountManagement.Domain.Passwords;
using AccountManagement.Domain.Registration;
using AccountManagement._private.Domain;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using System.Diagnostics;

namespace AccountManagement._private.UI;

static class AccountUIAdapter
{
   public static void Login(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand(
      (AccountResource.LogInTommand logIn, ILocalTypermediaNavigatorSession navigator) =>
      {
         var email = Email.Parse(logIn.Email);

         if(navigator.Execute(InternalApi.Tueries.TryGetByEmail(email)) is AccountLookup.Found found)
         {
            return found.Account.Login(logIn.Password) switch
            {
               IAccountTevent.LoggedIn loggedIn => AccountResource.LogInTommand.LoginAttemptResource.Success(loggedIn.AuthenticationToken),
               IAccountTevent.LoginFailed       => AccountResource.LogInTommand.LoginAttemptResource.Failure(),
               _                                => throw new UnreachableException("Logging in raises either LoggedIn or LoginFailed.")
            };
         } else
         {
            return AccountResource.LogInTommand.LoginAttemptResource.Failure();
         }
      });

   internal static void ChangePassword(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand(
      (AccountResource.ChangePasswordTommand tommand, ILocalTypermediaNavigatorSession navigator) =>
         navigator.Execute(InternalApi.Tueries.GetForUpdate(tommand.AccountId)).ChangePassword(tommand.OldPassword, new Password(tommand.NewPassword)));

   internal static void ChangeEmail(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand(
      (AccountResource.ChangeEmailTommand tommand, ILocalTypermediaNavigatorSession navigator) =>
         navigator.Execute(InternalApi.Tueries.GetForUpdate(tommand.AccountId)).ChangeEmail(Email.Parse(tommand.Email)));

   internal static void Register(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand(
      (AccountResource.RegisterTommand tommand, ILocalTypermediaNavigatorSession bus) =>
      {
         var (status, account) = Account.Register(tommand.AccountId, Email.Parse(tommand.Email), new Password(tommand.Password), bus);
         return status switch
         {
            RegistrationAttemptStatus.Successful => new AccountResource.RegisterTommand.RegistrationAttemptResource(status, new AccountResource(account!)),
            RegistrationAttemptStatus.EmailAlreadyRegistered => new AccountResource.RegisterTommand.RegistrationAttemptResource(status, null),
            _ => throw new UnreachableException($"{status} is not a {nameof(RegistrationAttemptStatus)}.")
         };
      });

   internal static void GetById(ITueryHandlerRegistrar registrar) => registrar.ForTuery(
      (Remotable.NonTransactional.Tueries.TaggregateLink<AccountResource> accountTuery, ILocalTypermediaNavigatorSession navigator)
         => new AccountResource(navigator.Execute(InternalApi.AccountQueryModel.Tueries.Get(accountTuery.TaggregateId))));
}