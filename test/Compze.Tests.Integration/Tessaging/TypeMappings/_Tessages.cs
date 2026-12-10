using Compze.Tessaging.TessageTypes;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

// ReSharper disable UnusedTypeParameter The variance of the type parameter is what the specifications are about.
#pragma warning disable CA1040 // Marker interfaces used for type-routing — a tevent's interface hierarchy IS its routing

namespace Compze.Tests.Integration.Tessaging.TypeMappings;

///<summary>A best-effort tevent subscription in this test assembly: an endpoint that requires only the common test type<br/>
/// mappings doesn't map it.</summary>
public interface IBestEffortTeventOfTheIntegrationTests : IRemotableTevent;

///<summary>A tevent of a type in this test assembly that is also an <see cref="IMyPriceTevent.Quoted"/>, of the common test<br/>
/// assembly: what a newer version of a contract assembly adds, and an endpoint subscribing to <see cref="IMyPriceTevent.Quoted"/><br/>
/// with only the common test type mappings, like one running the older version, lacks.</summary>
public class BestEffortTeventOfTheIntegrationTests : IMyPriceTevent.Quoted, IBestEffortTeventOfTheIntegrationTests
{
   public int SequenceNumber { get; set; }
}

///<summary>A tuery in this test assembly: a client that requires only the common test type mappings doesn't map it.</summary>
public class TueryOfTheIntegrationTests : Remotable.NonTransactional.Tueries.Tuery<string>;

///<summary>A tevent interface that no type mapper maps.</summary>
public interface ITeventInterfaceNoTypeMapperMaps : IRemotableTevent;

///<summary>A tevent, mapped itself, one of whose supertypes no type mapper maps.</summary>
public class TeventWithASupertypeNoTypeMapperMaps : ITeventInterfaceNoTypeMapperMaps;

///<summary>A tevent interface with a contravariant type parameter.</summary>
public interface IContravariantTevent<in TSomething> : IRemotableTevent;

///<summary>A tevent whose type-closure has a contravariant type parameter: a subscription to<br/>
/// <c>IContravariantTevent</c> of any <see cref="IMyPriceTevent.Quoted"/>, in any assembly, matches it.</summary>
public class ContravariantTevent : IContravariantTevent<IMyPriceTevent.Quoted>;
