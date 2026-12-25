using Compze.Tessaging.TessageBus;
using Compze.Teventive.Taggregates.Tevents;
using static System.Console;

#pragma warning disable // Documentation example code: deliberately illustrative fragments (empty marker interfaces, never-instantiated examples), not production code.

// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global

namespace Compze.Documentation.Teventive.Taggregates
{
   namespace UserTeventsWithoutEmail
   {
      #region IUserCreated
      interface IUserTevent : ITaggregateTevent
      {
         interface IRegistered : IUserTevent, ITaggregateCreatedTevent;
         interface IChangedEmail : IUserTevent;
      }
      #endregion
   }

   namespace SeparateEmailProperties
   {
      #region IUserEmailTeventsNaive
      interface IUserTevent : ITaggregateTevent
      {
         interface IRegistered : IUserTevent, ITaggregateCreatedTevent
         {
            Email Email { get; }
         }

         interface IChangedEmail : IUserTevent
         {
            Email Email { get; }
         }
      }
      #endregion
   }

   namespace SharedEmailProperty
   {
      #region IUserEmailTeventsWorking
      interface IUserTevent : ITaggregateTevent
      {
         interface IPropertyUpdated : IUserTevent
         {
            interface IEmail : IPropertyUpdated
            {
               Email Email { get; }
            }
         }

         interface IRegistered : IUserTevent, ITaggregateCreatedTevent, IPropertyUpdated.IEmail;
         interface IChangedEmail : IUserTevent, IPropertyUpdated.IEmail;
      }
      #endregion

      class Examples
      {
         public void RegisterEmailUpdateHandler()
         {
            IBestEffortTeventHandlerRegistrar registrar = null!;

            #region EmailPropertyUpdatedListener
            registrar
              .ForTevent<IUserTevent.IPropertyUpdated.IEmail>(emailUpdated => WriteLine($"User: {emailUpdated.TaggregateId} Email: {emailUpdated.Email}"));
            #endregion
         }
      }
   }
}
