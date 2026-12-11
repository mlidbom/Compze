using AccountManagement.Tapi;
using Compze.Must;

namespace AccountManagement.UserStories.Scenarios;

public abstract class ScenarioBase<TResult>
{
   protected AccountApi Api => AccountApi.Instance;

   public abstract TResult Execute();


   internal CaughtException<TException> ExecutingShouldThrow<TException>() where TException : Exception => this.Invoking(it => it.Execute()).Must().Throw<TException>();
}