using static Compze.Must.MustActions;

namespace Compze.Internals.SystemCE.Tests;

public class When_disposing_all_of_three_disposables
{
   readonly List<string> _disposed = [];

   IDisposable Named(string name) => new Disposable(() => _disposed.Add(name));

   IDisposable NamedAndThrowing(string name) => new Disposable(() =>
   {
      _disposed.Add(name);
      throw new InvalidOperationException(name);
   });

   public class and_the_middle_one_throws : When_disposing_all_of_three_disposables
   {
      readonly InvalidOperationException _failure;

      public and_the_middle_one_throws() =>
         _failure = Invoking(() => new[] { Named("first"), NamedAndThrowing("second"), Named("third") }.DisposeAll())
                   .Must().Throw<InvalidOperationException>().Which;

      [XF] public void all_three_are_disposed() => _disposed.Must().SequenceEqual(["first", "second", "third"]);

      [XF] public void the_failure_is_thrown_as_itself() => _failure.Message.Must().Be("second");
   }

   public class and_the_first_and_the_last_throw : When_disposing_all_of_three_disposables
   {
      readonly AggregateException _failures;

      public and_the_first_and_the_last_throw() =>
         _failures = Invoking(() => new[] { NamedAndThrowing("first"), Named("second"), NamedAndThrowing("third") }.DisposeAll())
                    .Must().Throw<AggregateException>().Which;

      [XF] public void all_three_are_disposed() => _disposed.Must().SequenceEqual(["first", "second", "third"]);

      [XF] public void both_failures_are_thrown_in_the_order_they_were_thrown() =>
         _failures.InnerExceptions.Select(it => it.Message).Must().SequenceEqual(["first", "third"]);
   }
}
