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

public class TueryAnswer
{
   public string Message { get; set; } = "";
}

public class TueryBothEndpointsHandle : Remotable.NonTransactional.Tueries.Tuery<TueryAnswer>;

public class TueryOnlyTheSecondEndpointHandles : Remotable.NonTransactional.Tueries.Tuery<TueryAnswer>;

public class TueryServedByTheLateEndpoint : Remotable.NonTransactional.Tueries.Tuery<TueryAnswer>;

public class TueryNothingServes : Remotable.NonTransactional.Tueries.Tuery<TueryAnswer>;

public class TueryTheNavigatingEndpointServes : Remotable.NonTransactional.Tueries.Tuery<TueryAnswer>;

public class TommandTheNavigatingEndpointServes : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<NumberResource>
{
   TommandTheNavigatingEndpointServes() {}
   public static TommandTheNavigatingEndpointServes Create(int number) => new() { Id = TessageId.New(), Number = number };

   public int Number { get; set; }
}

public class RecordCallDeadlineTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;

public class ThrowingTommandTheNavigatingEndpointServes : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;

///<summary>A number carried back from a navigation step, so that a chain composing steps has something to pass along.</summary>
public class NumberResource
{
   public int Value { get; set; }
}

public class TheAnswerTuery : Remotable.NonTransactional.Tueries.Tuery<NumberResource>;

public class AddTuery : Remotable.NonTransactional.Tueries.Tuery<NumberResource>
{
   public int Left { get; set; }
   public int Right { get; set; }
}

public class RememberNumberWithoutAnsweringTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
{
   RememberNumberWithoutAnsweringTommand() {}
   public static RememberNumberWithoutAnsweringTommand Create(int number) => new() { Id = TessageId.New(), Number = number };

   public int Number { get; set; }
}

public class RememberNumberTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<NumberResource>
{
   RememberNumberTommand() {}
   public static RememberNumberTommand Create(int number) => new() { Id = TessageId.New(), Number = number };

   public int Number { get; set; }
}

public closed class Lookup
{
   public sealed class Found(string label) : Lookup
   {
      public string Label { get; } = label;
   }

   public sealed class Missing : Lookup;

   internal static Lookup Answer(bool exists) => exists ? new Found("Ada") : new Missing();
}

public class LookupTuery : Remotable.NonTransactional.Tueries.Tuery<Lookup>
{
   public bool Exists { get; init; }
}

public class LookupTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<Lookup>
{
   public bool Exists { get; init; }
}

public class OptionalGreetingTuery : Remotable.NonTransactional.Tueries.Tuery<Option<Greeting>>
{
   public bool Exists { get; init; }
}

///<summary>What a non-transactional tommand's handler answers: the action it took outside the database.</summary>
public class OutsideActionAnswer
{
   public string Action { get; set; } = "";
}

///<summary>A non-transactional tommand whose handler takes <see cref="Action"/> outside the database, and answers what it did.</summary>
public class ActOutsideTheDatabase : Remotable.NonTransactional.Tommands.TypermediaTommand<OutsideActionAnswer>
{
   public string Action { get; set; } = "";
}

///<summary>A non-transactional tommand whose handler takes <see cref="Action"/> outside the database, and answers nothing.</summary>
public class ActOutsideTheDatabaseWithoutAnswering : Remotable.NonTransactional.Tommands.TypermediaTommand
{
   public string Action { get; set; } = "";
}

///<summary>A non-transactional tommand whose handler fails outside the database.</summary>
public class FailOutsideTheDatabase : Remotable.NonTransactional.Tommands.TypermediaTommand;

///<summary>A non-transactional tommand whose handler acts outside the database until the call's token is cancelled.</summary>
public class ActOutsideTheDatabaseUntilCancelled : Remotable.NonTransactional.Tommands.TypermediaTommand<OutsideActionAnswer>;

///<summary>A non-transactional tommand whose handler records, in a unit of work of its own, that <see cref="Action"/> begins, and then<br/>
/// takes it outside the database.</summary>
public class RecordThenActOutsideTheDatabase : Remotable.NonTransactional.Tommands.TypermediaTommand
{
   public string Action { get; set; } = "";
}

///<summary>The record, committed in a unit of work, that an action outside the database begins.</summary>
public class RecordThatAnOutsideActionBegins : StrictlyLocal.Tommands.StrictlyLocalTommand
{
   public string Action { get; set; } = "";
}

///<summary>A tommand that declares both kinds of typermedia tommand, which no handler kind can serve.</summary>
public class TommandDeclaringBothKinds : Remotable.AtMostOnce.AtMostOnceTypermediaTommand, INonTransactionalTypermediaTommand;
