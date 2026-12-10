using System.Runtime.CompilerServices;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Typermedia;

//The types that moved from this assembly to Compze.Tessaging.Abstractions, so that a contracts assembly can name them with that
//package alone. An assembly compiled against a version of Compze.Tessaging that had them, such as a released package that uses
//this one, finds them here, and the runtime follows these to where they are now.
[assembly: TypeForwardedTo(typeof(EndpointId))]
[assembly: TypeForwardedTo(typeof(IEndpointIdentity))]
[assembly: TypeForwardedTo(typeof(NavigationSpecification))]
[assembly: TypeForwardedTo(typeof(NavigationSpecification<>))]
