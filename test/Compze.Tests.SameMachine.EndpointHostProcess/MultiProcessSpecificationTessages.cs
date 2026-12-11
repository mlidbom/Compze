using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tests.SameMachine.EndpointHostProcess.AssemblyTypeMapper))]

#pragma warning disable CA1040 //The best-effort tevents are empty marker interfaces by design: their type IS the routed contract.

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>The identity of the endpoint the endpoint host process hosts — an <see cref="IEndpointIdentity"/> known to both<br/>
/// processes: the specification side requires it so a tevent published before the processes have discovered each other is<br/>
/// held for it and delivered on first contact, and <see cref="Program"/>'s declarations build under it. A standalone identity<br/>
/// type rather than a declaration's own identity, because the identity is shared across processes while each process declares<br/>
/// its own composition.</summary>
public sealed class EndpointHostProcessEndpointIdentity : IEndpointIdentity
{
   public static string Name => "EndpointHostProcess";
   public static EndpointId Id { get; } = new(Guid.Parse("70B8F9BE-6A66-4F8D-BD55-0C05DBCBB2C0"));
}

///<summary>The identity of the endpoint the specification process registers to converse with the endpoint host process —<br/>
/// known to both processes so the endpoint host process can require it, making the reply leg of the guarantee-free<br/>
/// conversation deterministic instead of racing discovery.</summary>
public sealed class SpecificationProcessEndpointIdentity : IEndpointIdentity
{
   public static string Name => "SpecificationEndpoint";
   public static EndpointId Id { get; } = new(Guid.Parse("3E9D47B2-6C81-4F5A-A920-8D47C1E6B053"));
}

///<summary>The tommand the specification process sends to the endpoint host process — the parent→child leg of the multi-process conversation.</summary>
public class TommandSentToTheEndpointHostProcess : Remotable.ExactlyOnce.Tommand;

///<summary>The tommand the endpoint host process sends back to the specification process's endpoint when it handles<br/>
/// <see cref="TommandSentToTheEndpointHostProcess"/> — the child→parent leg, proving the child discovered the parent through the registry.</summary>
public class TommandSentBackToTheSpecificationProcess : Remotable.ExactlyOnce.Tommand;

///<summary>What the specification process publishes in the multi-process conversation: plain <see cref="IRemotableTevent"/>s,<br/>
/// crossing the wire best-effort with no database in either process.</summary>
public interface ISpecificationProcessTevent : IRemotableTevent
{
   ///<summary>The best-effort tevent the specification process publishes — the parent→child leg of the guarantee-free<br/>
   /// multi-process conversation.</summary>
   interface Published : ISpecificationProcessTevent;
}

public class BestEffortTeventPublishedByTheSpecificationProcess : ISpecificationProcessTevent.Published;

///<summary>What the endpoint host process publishes in the multi-process conversation: plain <see cref="IRemotableTevent"/>s,<br/>
/// crossing the wire best-effort.</summary>
public interface IEndpointHostProcessTevent : IRemotableTevent
{
   ///<summary>The best-effort tevent the endpoint host process publishes when it handles <see cref="ISpecificationProcessTevent.Published"/><br/>
   /// — the child→parent leg, proving the child discovered the parent through the registry.</summary>
   interface PublishedInReply : IEndpointHostProcessTevent;

   ///<summary>A numbered best-effort tevent that the endpoint host process publishes when the specification tells it to<br/>
   /// (<see cref="Program.BestEffortPublisherComposition"/>): what a specification of a publisher handing over from one process to<br/>
   /// another orders the tevents of the two processes by.</summary>
   interface NumberPublished : IEndpointHostProcessTevent
   {
      int Number { get; }
   }
}

public class BestEffortTeventPublishedByTheEndpointHostProcess : IEndpointHostProcessTevent.PublishedInReply;

///<summary>The tuery the specification process executes against the endpoint host process — the typermedia leg of the<br/>
/// database-less multi-process conversation: the answering endpoint is found through the shared registry, never by a configured address.</summary>
public class TueryAskedByTheSpecificationProcess : Remotable.NonTransactional.Tueries.Tuery<AnswerToTheTueryAskedByTheSpecificationProcess>;

///<summary>The endpoint host process's answer to <see cref="TueryAskedByTheSpecificationProcess"/> — proof the tuery crossed the<br/>
/// process boundary and was answered there.</summary>
public class AnswerToTheTueryAskedByTheSpecificationProcess(string answeredBy)
{
   public string AnsweredBy { get; private set; } = answeredBy;
}

///<summary>The typermedia tommand with a result the specification process posts to the endpoint host process.</summary>
public class TommandWithAResultPostedByTheSpecificationProcess : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<ResultOfTheTommandPostedByTheSpecificationProcess>;

///<summary>The endpoint host process's result of <see cref="TommandWithAResultPostedByTheSpecificationProcess"/>: proof the tommand<br/>
/// crossed the process boundary and was executed there.</summary>
public class ResultOfTheTommandPostedByTheSpecificationProcess(string executedBy)
{
   public string ExecutedBy { get; private set; } = executedBy;
}

///<summary>The typermedia tommand without a result the specification process posts to the endpoint host process. The post<br/>
/// returns only once the endpoint host process has executed it.</summary>
public class VoidTommandPostedByTheSpecificationProcess : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;

///<summary>A tuery the endpoint host process never answers: its handler waits until its call ends, by its deadline or its<br/>
/// caller's cancel. What a caller's deadline and cancel are specified with.</summary>
public class TueryTheEndpointHostProcessNeverAnswers : Remotable.NonTransactional.Tueries.Tuery<AnswerToTheTueryAskedByTheSpecificationProcess>;

public class NumberedTeventPublishedByTheEndpointHostProcess(int number) : IEndpointHostProcessTevent.NumberPublished
{
   public int Number { get; private set; } = number;
}

///<summary>A tuery the specification process's endpoint answers: what the endpoint host process awaits readiness for, to know<br/>
/// that it has met that endpoint.</summary>
public class TueryTheSpecificationProcessAnswers : Remotable.NonTransactional.Tueries.Tuery<AnswerToTheTueryAskedByTheSpecificationProcess>;

///<summary>A tuery the database-less composition (<see cref="Program.DatabaselessComposition"/>) answers with which process it<br/>
/// runs in (<see cref="Program.AnsweredByTheProcess"/>): what tells apart two processes running the same endpoint.</summary>
public class TueryAskingWhichProcessAnswers : Remotable.NonTransactional.Tueries.Tuery<AnswerToTheTueryAskedByTheSpecificationProcess>;

///<summary>Maps this assembly's tessage types. Both sides of the multi-process conversation register these — the specification's endpoint<br/>
/// and the endpoint host process — via <c>MapTypesFromAssemblyContaining</c>.</summary>
#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<TommandSentToTheEndpointHostProcess>("6f6a2f4e-90a2-40ec-a9c9-3f5b9d0d13c8")
         .Map<TommandSentBackToTheSpecificationProcess>("2c19b90b-93cd-4a0a-a4bd-4a19a11c7d29")
         .Map<ExternalStepInTheHostProcess>("3369020e-f5db-4a63-ad74-606c2baf4ac6")
         .Map<ScheduleDeadline>("9e1d114e-4824-4bd0-8784-0f5557e44c92")
         .Map<IDeadlineTevent>("9dc77ea8-3629-45d9-bbf3-705cc68eaeaf")
         .Map<IDeadlineTevent.Elapsed>("3d19854e-9951-46cf-aedf-bd086f8f97fa")
         .Map<ScheduledDeadline>("0fae4a0f-711a-4cdc-918e-dbb56dc91f34")
         .Map<ISpecificationProcessTevent>("a7ad0a87-74f9-4299-9911-33835c59f9eb")
         .Map<ISpecificationProcessTevent.Published>("9e4f6c1d-2a8b-4b53-8f6a-71d90c24e5b7")
         .Map<BestEffortTeventPublishedByTheSpecificationProcess>("d17b3e58-4c96-4f02-9d3b-8a65f1c40e29")
         .Map<IEndpointHostProcessTevent>("039e537c-194f-4cd8-b055-6f7fa9c7ffa1")
         .Map<IEndpointHostProcessTevent.PublishedInReply>("4b82d9f6-7e15-4a6c-b0d8-3c59e21a7f84")
         .Map<BestEffortTeventPublishedByTheEndpointHostProcess>("f3a61c07-95d4-4e38-a2b7-60c8d51e94f3")
         .Map<TueryAskedByTheSpecificationProcess>("8c5e02d9-46b7-4f1a-9e83-27d1b60c48f5")
         .Map<TommandWithAResultPostedByTheSpecificationProcess>("edbc4e7f-8523-475c-badf-29092049773f")
         .Map<VoidTommandPostedByTheSpecificationProcess>("e05edacc-a613-4442-bc71-39af2e6b4a0a")
         .Map<TueryTheEndpointHostProcessNeverAnswers>("9605d94a-961f-4204-b2cb-2ae37b9b9763")
         .Map<IEndpointHostProcessTevent.NumberPublished>("5c1e7a93-2f48-4d6b-9e0a-8b37f6d21c45")
         .Map<NumberedTeventPublishedByTheEndpointHostProcess>("e8b4d2f1-6a39-4c57-b1e0-93f7a2c58d16")
         .Map<TueryTheSpecificationProcessAnswers>("1d9f6b3e-8c24-4a71-a5e8-6f02b9d47c3a")
         .Map<TueryAskingWhichProcessAnswers>("b6e1f4a8-3d27-4c95-8a0e-52c7d9f16e3b");
}
