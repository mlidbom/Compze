using Compze.Abstractions;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using static System.Console;

#pragma warning disable // Documentation example code: deliberately illustrative fragments (empty marker interfaces, never-instantiated examples), not production code.

namespace Compze.Documentation.Teventive.Taggregates
{
   #region IUserTevent
   interface IUserTevent : ITaggregateTevent
   {
      interface ICreated : IUserTevent, ITaggregateCreatedTevent;
      interface IRegistered : ICreated;
      interface IImported : IRegistered;
   }
   #endregion

   namespace Introduction
   {
      //Copies of Compze's own declarations, without their documentation comments, for the page to show: keep them the same as
      //   Compze.Tessaging.TessageTypes.ITevent, Compze.Teventive.Taggregates.Tevents.ITaggregateTevent and ITaggregateCreatedTevent.
      namespace TeventInterfaceDeclarations
      {
         #region ITevent
         public interface ITevent : ITessage;
         #endregion

         #region ITaggregateTevent
         public interface ITaggregateTevent : ITevent
         {
            int TaggregateVersion { get; }
            EntityId TaggregateId { get; }
            DateTimeOffset UtcTimeStamp { get; }
         }
         #endregion

         #region ITaggregateCreatedTevent
         public interface ITaggregateCreatedTevent : ITaggregateTevent;
         #endregion
      }

      class Examples
      {
         public void RegisterUserTeventHandlers()
         {
            IBestEffortTeventHandlerRegistrar registrar = null!;

            #region UserTeventRegistration
            registrar
              .ForTevent<IUserTevent>(userTevent => WriteLine($"User: {userTevent.TaggregateId} something happened"))
              .ForTevent<IUserTevent.IRegistered>(registered => WriteLine($"User: {registered.TaggregateId} registered"))
              .ForTevent<IUserTevent.IImported>(imported => WriteLine($"User: {imported.TaggregateId} imported"));
            #endregion
         }
      }
   }
}
