namespace Compze.Tests.Infrastructure;

///<summary>Thrown on purpose by code a specification passes to the code under specification, such as a condition or an action, so the specification<br/>
/// can distinguish the failure it caused from any other.</summary>
public class IntentionalSpecificationException() : Exception("Thrown on purpose by the specification.");
