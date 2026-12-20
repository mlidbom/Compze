namespace Compze.Tests.Infrastructure.Processes;

///<summary>Reads what a child process of a specification writes to its console, a line at a time, with blocking reads on a thread of<br/>
/// its own: never on the thread pool.</summary>
///<remarks>Not with <see cref="System.Diagnostics.Process.BeginOutputReadLine"/>, whose reads complete on this process's thread pool.<br/>
/// While a specification holds or floods that pool, the child's output would go unread, its writes to its console would block once<br/>
/// the pipe is full, and whatever it was doing with them: a stall of the harness's own, not of what is specified.</remarks>
public static class ChildProcessConsole
{
   ///<summary>Passes each line <paramref name="stream"/> carries to <paramref name="onLine"/>, on a thread of its own named<br/>
   /// <paramref name="threadName"/>, until the stream ends, as it does when the child process exits. The task it returns completes once<br/>
   /// the stream has ended and its last line has been passed to the callback: the child's exit alone doesn't mean that what it wrote last has been read.</summary>
   public static Task ReadOnDedicatedThreadAsync(StreamReader stream, string threadName, Action<string> onLine)
   {
      var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      new Thread(() =>
      {
         while(stream.ReadLine() is {} line) onLine(line);
         ended.SetResult();
      }) { IsBackground = true, Name = threadName }.Start();
      return ended.Task;
   }
}
