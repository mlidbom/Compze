using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;

// ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
// ReSharper disable MemberCanBeInternal serialization...

// ReSharper disable ClassNeverInstantiated.Global
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tessaging.Specifications.Typermedia;

public class Greeting
{
   public string Message { get; set; } = "";
}

public class GreetingTuery : Remotable.NonTransactional.Tueries.Tuery<Greeting>
{
   public string Name { get; set; } = "";
}

public class GreeterRegistered
{
   public string Name { get; set; } = "";
}

public class RegisterGreeterTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<GreeterRegistered>
{
   RegisterGreeterTommand() {}
   public static RegisterGreeterTommand Create(string name) => new() { Id = TessageId.New(), Name = name };

   // ReSharper disable once MemberCanBeInternal — Serialized by Compze's serializer
   public string Name { get; set; } = "";
}

public class TueryResult
{
   public string Message { get; set; } = "";
}

public class SharedTuery : Remotable.NonTransactional.Tueries.Tuery<TueryResult>;

public class SecondEndpointOnlyTuery : Remotable.NonTransactional.Tueries.Tuery<TueryResult>;

public class LateEndpointTuery : Remotable.NonTransactional.Tueries.Tuery<TueryResult>;

public class UnhandledTuery : Remotable.NonTransactional.Tueries.Tuery<TueryResult>;

public class LoopbackTuery : Remotable.NonTransactional.Tueries.Tuery<TueryResult>;

public class LoopbackTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<NumberResource>
{
   LoopbackTommand() {}
   public static LoopbackTommand Create(int number) => new() { Id = TessageId.New(), Number = number };

   public int Number { get; set; }
}

public class RecordCallDeadlineTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;

public class ThrowingLoopbackTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;

///<summary>A tuery whose handler, or the serialization of whose result, fails as a specification chooses.</summary>
public class UnreliableTuery : Remotable.NonTransactional.Tueries.Tuery<UnreliableResult>;

///<summary>A result whose serialization fails with <see cref="SerializationFailure"/>, when it has one.</summary>
public class UnreliableResult
{
   internal InvalidOperationException? SerializationFailure { get; init; }

   public string Message
   {
      get => SerializationFailure == null ? field : throw SerializationFailure;
      set;
   } = "";
}

///<summary>A number carried back from a navigation step, so that a chain composing steps has something to pass along.</summary>
public class NumberResource
{
   public int Value { get; set; }
}

public class NumberTuery : Remotable.NonTransactional.Tueries.Tuery<NumberResource>;

public class AddTuery : Remotable.NonTransactional.Tueries.Tuery<NumberResource>
{
   public int Left { get; set; }
   public int Right { get; set; }
}

public class RecordNumberVoidTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
{
   RecordNumberVoidTommand() {}
   public static RecordNumberVoidTommand Create(int number) => new() { Id = TessageId.New(), Number = number };

   public int Number { get; set; }
}

public class RecordNumberTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<NumberResource>
{
   RecordNumberTommand() {}
   public static RecordNumberTommand Create(int number) => new() { Id = TessageId.New(), Number = number };

   public int Number { get; set; }
}

public closed class Lookup
{
   public sealed class Found(string label) : Lookup
   {
      public string Label { get; } = label;
   }

   public sealed class Missing : Lookup;

   internal static Lookup Create(bool exists) => exists ? new Found("Ada") : new Missing();
}

public class LookupTuery : Remotable.NonTransactional.Tueries.Tuery<Lookup>
{
   public bool Exists { get; init; }
}

public class LookupTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<Lookup>
{
   public bool Exists { get; init; }
}

public interface IVehicleResource
{
   string RegistrationNumber { get; }
}

public abstract class VehicleResource(string registrationNumber) : IVehicleResource
{
   public string RegistrationNumber { get; } = registrationNumber;
}

public class CarResource(string registrationNumber, int doors) : VehicleResource(registrationNumber)
{
   public int Doors { get; } = doors;
}

///<summary>A result with every kind of base type: an interface, an abstract class and a class with instances of its own.</summary>
public class TaxiResource(string registrationNumber, int doors, string driver) : CarResource(registrationNumber, doors)
{
   public string Driver { get; } = driver;
}

public class GetTaxiTuery : Remotable.NonTransactional.Tueries.Tuery<TaxiResource>;

public class ListTaxisTuery : Remotable.NonTransactional.Tueries.Tuery<IReadOnlyList<TaxiResource>>;

public class OrderTaxiTommand : Remotable.NonTransactional.Tommands.TypermediaTommand<TaxiResource>;

public class OptionalGreetingTuery : Remotable.NonTransactional.Tueries.Tuery<Option<Greeting>>
{
   public bool Exists { get; init; }
}

///<summary>What a non-transactional tommand's handler returns: the action it took outside the database.</summary>
public class ExternalActionResult
{
   public string Action { get; set; } = "";
}

///<summary>A non-transactional tommand whose handler takes <see cref="Action"/> outside the database, and returns the action.</summary>
public class ExternalActionTommand : Remotable.NonTransactional.Tommands.TypermediaTommand<ExternalActionResult>
{
   public string Action { get; set; } = "";
}

///<summary>A non-transactional tommand whose handler takes <see cref="Action"/> outside the database, and returns no result.</summary>
public class ExternalActionVoidTommand : Remotable.NonTransactional.Tommands.TypermediaTommand
{
   public string Action { get; set; } = "";
}

///<summary>A non-transactional tommand whose handler fails outside the database.</summary>
public class FailingExternalActionTommand : Remotable.NonTransactional.Tommands.TypermediaTommand;

///<summary>A non-transactional tommand whose handler acts outside the database until the call's token is cancelled.</summary>
public class CancellableExternalActionTommand : Remotable.NonTransactional.Tommands.TypermediaTommand<ExternalActionResult>;

///<summary>A non-transactional tommand whose handler records, in a unit of work of its own, that <see cref="Action"/> begins, and then<br/>
/// takes it outside the database.</summary>
public class RecordedExternalActionTommand : Remotable.NonTransactional.Tommands.TypermediaTommand
{
   public string Action { get; set; } = "";
}

///<summary>The record, committed in a unit of work, that an action outside the database begins.</summary>
public class RecordExternalActionStartTommand : StrictlyLocal.Tommands.StrictlyLocalTommand
{
   public string Action { get; set; } = "";
}

///<summary>A tommand that declares both kinds of typermedia tommand, which no handler kind can serve.</summary>
public class DualKindTypermediaTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand, INonTransactionalTypermediaTommand;
