using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tests.AcrossMachines.Lab.AssemblyTypeMapper))]

namespace Compze.Tests.AcrossMachines.Lab;

///<summary>The identity of the lab endpoint: the endpoint the lab's program hosts over TCP in one machine<br/>
/// (<see cref="LabEndpoint"/>), for a <see cref="Conversation"/> in another machine to reach.</summary>
public sealed class LabEndpointIdentity : IEndpointIdentity
{
   public static string Name => "AcrossMachinesLabEndpoint";
   public static EndpointId Id { get; } = new(Guid.Parse("0a244dfa-1bd7-47a4-ba2a-7681427d47d4"));
}

///<summary>The identity of the conversing endpoint: the endpoint that holds a <see cref="Conversation"/> with the lab<br/>
/// endpoint after finding it through the lab registry (<see cref="ConversingEndpoint"/>).</summary>
public sealed class ConversingEndpointIdentity : IEndpointIdentity
{
   public static string Name => "AcrossMachinesLabConversingEndpoint";
   public static EndpointId Id { get; } = new(Guid.Parse("c5b7e0a3-4d19-4f6e-8a02-9e3b1d6f7c84"));
}

///<summary>Requests a response of a specified size and delay to exercise packet fragmentation<br/>
/// and connection loss while a tuery is in flight.</summary>
public class RemoteLabTuery : Remotable.NonTransactional.Tueries.Tuery<LabResponse>
{
   public RemoteLabTuery(int answerPayloadCharacters, TimeSpan answerAfter)
   {
      AnswerPayloadCharacters = answerPayloadCharacters;
      AnswerAfter = answerAfter;
   }

   ///<summary>How many characters of payload the response carries.</summary>
   public int AnswerPayloadCharacters { get; private set; }

   ///<summary>How long the lab endpoint is to wait before it responds.</summary>
   public TimeSpan AnswerAfter { get; private set; }
}

///<summary>Identifies the machine that served <see cref="RemoteLabTuery"/> and returns the requested payload.</summary>
public class LabResponse
{
   public LabResponse(string answeredByMachine, string payload)
   {
      AnsweredByMachine = answeredByMachine;
      Payload = payload;
   }

   ///<summary>The name of the machine the lab endpoint runs in.</summary>
   public string AnsweredByMachine { get; private set; }

   public string Payload { get; private set; }
}

///<summary>Maps this assembly's tessage types. Both sides map them: the lab endpoint and the pure client conversing with it.</summary>
#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<RemoteLabTuery>("69fea2cf-ce17-4e36-a460-275c17f38af1");
}
