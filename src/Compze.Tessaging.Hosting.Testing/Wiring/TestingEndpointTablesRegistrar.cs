using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Hosting.Testing.Wiring;

///<summary>Declares the endpoint tables for standalone test containers that exercise Tessaging persistence.</summary>
public static class TestingEndpointTablesRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Gives the inbox, outbox and peer registry a table set when composing their SQL layers in a standalone test
      /// container. An endpoint already declares its own table set.</summary>
      public IComponentRegistrar TestingEndpointTables()
      {
         //review-naming: TestingEndpointTablesRegistrar.TestingEndpointTables supplies the tables that a standalone test container's endpoint would declare.
         if(!@this.IsRegistered<EndpointTableSet>())
            @this.Register(Singleton.For<EndpointTableSet>().Instance(EndpointTableSet.For(new EndpointConfiguration("TestingContainer", EndpointId.New()))));
         return @this;
      }
   }
}
