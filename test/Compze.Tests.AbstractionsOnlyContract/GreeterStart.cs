namespace Compze.Tests.AbstractionsOnlyContract;

///<summary>Where navigating the greeter starts: links to the greeting of anyone.</summary>
public class GreeterStart
{
   ///<summary>The link to the <see cref="Greeting"/> of <paramref name="name"/>.</summary>
   public GreetingTuery GreetingOf(string name) => new() { Name = name };
}
