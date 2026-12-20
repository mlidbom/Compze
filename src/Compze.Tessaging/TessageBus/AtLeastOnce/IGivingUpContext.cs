using Compze.Tessaging.Administration;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>What <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/> is passed besides the tommand, when the endpoint gives up<br/>
/// on it: the failure of its last attempt, and the endpoint's clock.</summary>
///<remarks>Only Compze implements it, so it may give more later without breaking the code that reads it.</remarks>
public interface IGivingUpContext
{
   //review-naming: IGivingUpContext, with its members Failure and TimeProvider. The sname follows .NET's HttpContext and
   //   ValidationContext; compze-owner-rep proposed it, and Magnus suggested the interface, on topic 61f82ed008984e5a90b37b0b431c883f.

   ///<summary>What the last attempt to handle the tommand failed with.</summary>
   HandlingFailure Failure { get; }

   ///<summary>The endpoint's clock, the <see cref="System.TimeProvider"/> its container registers, by which the inbox times the<br/>
   /// tommand's attempts and retries: "now" for a time the result records, such as when to retry. A test that registers a fake<br/>
   /// <see cref="System.TimeProvider"/> moves it.</summary>
   TimeProvider TimeProvider { get; }
}
