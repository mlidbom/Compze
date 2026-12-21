using AccountManagement.Tapi;
using AccountManagement.Domain.Registration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Compze.Tessaging.Typermedia;
using System.Diagnostics;

namespace AccountManagement.UI.MVC.Views.Register;

public class RegisterController(IRemotableTypermediaNavigator remoteApiNavigator) : ControllerBase
{
   readonly IRemotableTypermediaNavigator _bus = remoteApiNavigator;

   public IActionResult Register(AccountResource.RegisterTommand registrationTommand)
   {
      if(!ModelState.IsValid) return View("RegistrationForm");

      var result = registrationTommand.PostOn(_bus);
      switch(result.Status)
      {
         case RegistrationAttemptStatus.Successful:
            return View("ValidateYourEmail", result.RegisteredAccount);
         case RegistrationAttemptStatus.EmailAlreadyRegistered:
            ModelState.AddModelError((AccountResource.RegisterTommand model) => model.Email, "Email is already registered");
            ModelState.Remove((AccountResource.RegisterTommand model) => model.Id);
            return View("RegistrationForm", registrationTommand);
         default:
            throw new UnreachableException($"{result.Status} is not a {nameof(RegistrationAttemptStatus)}.");
      }
   }

   public IActionResult RegistrationForm() => View("RegistrationForm", Api.Accounts.Tommand.Register().NavigateOn(_bus));
}