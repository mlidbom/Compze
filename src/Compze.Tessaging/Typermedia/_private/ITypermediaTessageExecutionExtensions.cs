using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

static class ITypermediaTessageExecutionExtensions
{
   extension(ITypermediaTessage @this)
   {
      ///<summary>Asserts that <paramref name="endpoint"/> may execute the tessage: that it isn't addressed to another endpoint.</summary>
      ///<remarks>A sender routes an <see cref="IEndpointAddressedTypermediaTessage"/> to its endpoint, but the address it knew may since<br/>
      /// have been taken over by another one, which must not act on it.</remarks>
      internal void AssertAddressedTo(EndpointId endpoint)
      {
         if(@this is IEndpointAddressedTypermediaTessage addressed)
            State.Assert(addressed.Endpoint == endpoint, $"The {@this.GetType().FullName} is addressed to endpoint {addressed.Endpoint}, and arrived at endpoint {endpoint}, which must not execute it.");
      }
   }
}
