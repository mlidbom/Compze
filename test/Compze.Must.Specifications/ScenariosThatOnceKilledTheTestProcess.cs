using System.Reflection;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedAutoPropertyAccessor.Local

namespace Compze.Must.Specifications;

/// <summary>
/// Failing assertions on values whose serialization once killed the test process, or hung it. Each is explicit, so no
/// ordinary test run runs it: <see cref="When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process"/> runs
/// each through <see cref="ExplicitTestInAChildProcess"/>, so that a regression fails a specification instead of killing the run.
/// </summary>
public class ScenariosThatOnceKilledTheTestProcess
{
   static string MessageOf(Action failingAssertion) => Invoking(failingAssertion).Must().Throw<AssertionFailedException>().Which.Message;

   [XF(Explicit = true)] public void a_value_holding_a_delegate() =>
      MessageOf(() => new HoldsADelegate().Must().Satisfy(_ => false)).Must().Contain("(delegate System.Func<System.Int32> calling ");

   [XF(Explicit = true)] public void a_value_holding_a_method() =>
      MessageOf(() => new HoldsAMethod().Must().Satisfy(_ => false)).Must().Contain($"(Method {typeof(object).FullName}.{nameof(ToString)})");

   [XF(Explicit = true)] public void a_value_holding_a_task_that_never_completes() =>
      MessageOf(() => new HoldsATaskThatNeverCompletes().Must().Satisfy(_ => false)).Must().Contain("\"Status\": \"WaitingForActivation\"");

   ///<summary>A thread's members lead into its execution context, and from there into whatever code put in an AsyncLocal,<br/>
   /// such as the test framework's machinery: serializing one ran for over ten minutes.</summary>
   [XF(Explicit = true)] public void a_value_holding_a_thread()
   {
      var holdsAThread = new HoldsAThread();
      MessageOf(() => holdsAThread.Must().Satisfy(_ => false)).Must().Contain($"\"Thread\": \"(thread {holdsAThread.Thread.ManagedThreadId} named 'A thread a value holds': ");
   }

   ///<summary>Must writes an object each time it reaches it, by every path that leads to it, so the JSON of a graph whose objects<br/>
   /// are shared doubles with each level that shares them: 60 levels would never be written.</summary>
   [XF(Explicit = true)] public void a_value_whose_shared_objects_make_its_JSON_immense() =>
      MessageOf(() => SharedNode.TwiceSharedChainOfLength(60).Must().Satisfy(_ => false)).Must().Contain("The value's JSON grows longer than Must serializes");

   ///<summary>DeepEqual compared all of both values, however long their JSON: on such a graph it would never have finished.</summary>
   [XF(Explicit = true)] public void DeepEqual_on_two_values_whose_shared_objects_make_their_JSON_immense()
   {
      var actual = SharedNode.TwiceSharedChainOfLength(60);
      var expected = SharedNode.TwiceSharedChainOfLength(60);
      MessageOf(() => actual.Must().DeepEqual(expected))
        .Must().Contain("DeepEqual could not compare the values, because Must could not serialize them both.")
        .Contain($"actual could not be serialized:{Environment.NewLine}")
        .Contain($"expected could not be serialized:{Environment.NewLine}")
        .Contain("The value's JSON grows longer than Must serializes");
   }

   ///<summary>Once the JSON was too long, Must refused each object after it, and Newtonsoft went on to the next: that took<br/>
   /// over seven minutes for a million.</summary>
   [XF(Explicit = true)] public void a_list_of_a_million_objects() =>
      MessageOf(() => 1.Through(1_000_000).Select(it => new Numbered(it)).ToList().Must().Satisfy(_ => false))
        .Must().Contain("The value's JSON grows longer than Must serializes");

   [XF(Explicit = true)] public void a_value_nested_deeper_than_Must_serializes() =>
      MessageOf(() => Link.ChainOfLength(100_000).Must().Satisfy(_ => false)).Must().Contain("The object graph nests deeper than Must serializes");

   ///<summary>The deeper a thread's stack lets serialization go, the more memory the indented JSON takes: it grows with the square<br/>
   /// of the depth. On a large stack, stopping only where the stack runs out let it outgrow memory, and the exception that<br/>
   /// followed overflowed the stack, as on the Linux CI runners.</summary>
   [XF(Explicit = true)] public void a_value_nested_deeper_than_Must_serializes_on_a_thread_with_a_64_megabyte_stack()
   {
      string? message = null;
      var thread = new Thread(() => message = MessageOf(() => Link.ChainOfLength(100_000).Must().Satisfy(_ => false)), maxStackSize: 64 * 1024 * 1024);
      thread.Start();
      thread.Join();

      message.Must().NotBeNull().Contain("The object graph nests deeper than Must serializes");
   }

   [XF(Explicit = true)] public void a_value_with_a_getter_that_throws_800_levels_down() =>
      MessageOf(() => Link.ChainOfLength(800, theLastOneThrows: true).Must().Satisfy(_ => false)).Must().Contain("thrown 800 levels down");

   class HoldsADelegate
   {
      public Func<int> Callback { get; } = () => 42;
   }

   class HoldsAMethod
   {
      public MethodInfo Method { get; } = typeof(object).GetMethod(nameof(ToString))!;
   }

   class HoldsATaskThatNeverCompletes
   {
      public Task<int> Task { get; } = new TaskCompletionSource<int>().Task;
   }

   class HoldsAThread
   {
      public Thread Thread { get; } = AStartedThreadThatNeverEnds();

      static Thread AStartedThreadThatNeverEnds()
      {
         var thread = new Thread(() => Thread.Sleep(Timeout.Infinite)) { Name = "A thread a value holds", IsBackground = true };
         thread.Start();
         return thread;
      }
   }

   class Numbered(int number)
   {
      public int Number { get; } = number;
   }

   class SharedNode
   {
      SharedNode(SharedNode? next)
      {
         Left = next;
         Right = next;
      }

      public SharedNode? Left { get; }
      public SharedNode? Right { get; }

      public static SharedNode TwiceSharedChainOfLength(int length)
      {
         var first = new SharedNode(null);
         for(var position = 2; position <= length; position++)
         {
            first = new SharedNode(first);
         }

         return first;
      }
   }

   class Link
   {
      readonly bool _throws;

      Link(bool throws) => _throws = throws;

      public Link? Next { get; private set; }

      public string Value => _throws ? throw new InvalidOperationException("thrown 800 levels down") : "value";

      public static Link ChainOfLength(int length, bool theLastOneThrows = false)
      {
         var first = new Link(throws: theLastOneThrows && length == 1);
         var last = first;
         for(var position = 2; position <= length; position++)
         {
            last = last.Next = new Link(throws: theLastOneThrows && position == length);
         }

         return first;
      }
   }
}
