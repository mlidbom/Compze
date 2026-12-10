using Compze.Tessaging.Typermedia;

namespace Compze.Tests.AbstractionsOnlyContract;

///<summary>The navigations the greeter publishes for its clients to navigate.</summary>
public static class GreeterApi
{
   ///<summary>Gets the greeter's start, follows its link to the <see cref="Greeting"/> of <paramref name="name"/>, and takes<br/>
   /// the greeting's <see cref="Greeting.Text"/>.</summary>
   public static NavigationSpecification<string> GreetingTextFor(string name) =>
      NavigationSpecification.Get(new GreeterStartTuery())
                             .Get(start => start.GreetingOf(name))
                             .Select(greeting => greeting.Text);
}
