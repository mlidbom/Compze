using Compze.Tessaging.TessageTypes;

// ReSharper disable ClassNeverInstantiated.Global

namespace Compze.Tessaging.IntegrationSpecifications.InProcess;

#pragma warning disable CA1040 // Marker interfaces used for type-routing — a tevent's interface hierarchy IS its routing
///<summary>A greeting: the tevents of its being requested.</summary>
public interface IMyGreetingTevent : ITevent
{
   ///<summary>A greeting was requested.</summary>
   interface Requested : IMyGreetingTevent;

   ///<summary>A greeting was requested in a special way: a kind of <see cref="Requested"/>, so a subscriber to that gets it too.</summary>
   interface SpeciallyRequested : Requested;
}

///<summary>The weather, which nothing about greetings relates to: what a subscriber that must not get a greeting's tevents subscribes to.</summary>
public interface IMyWeatherTevent : ITevent
{
   ///<summary>The weather changed.</summary>
   interface Changed : IMyWeatherTevent;
}
#pragma warning restore CA1040

class MySpecialGreetingRequestedTevent : IMyGreetingTevent.SpeciallyRequested;

///<summary>A number, carrying its publish's sequence number — for pinning that observation dispatch preserves publish order (per-observer FIFO).</summary>
public interface IMyNumberTevent : ITevent
{
   int SequenceNumber { get; }

   ///<summary>The specification published the number.</summary>
   interface Published : IMyNumberTevent;
}

class MyNumberedTevent(int sequenceNumber) : IMyNumberTevent.Published
{
   public int SequenceNumber { get; } = sequenceNumber;
}

public class MyGreeting
{
   public string Message { get; set; } = "";
}

public class MyStrictlyLocalGreetingTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<MyStrictlyLocalGreetingTuery, MyGreeting>
{
   public string Name { get; set; } = "";
}

public class MyStrictlyLocalRegisterGreeterTommand : StrictlyLocal.Tommands.StrictlyLocalTommand
{
   public string Name { get; set; } = "";
}

///<summary>The result-bearing strictly local tommand kind: registering the greeter returns the total number of greeters registered so far.</summary>
sealed class RegisteredGreeterCount(int value)
{
   internal int Value { get; } = value;
}

class MyStrictlyLocalRegisterGreeterReturningTotalCountTommand : StrictlyLocal.Tommands.StrictlyLocalTommand<RegisteredGreeterCount>
{
   public string Name { get; init; } = "";
}
