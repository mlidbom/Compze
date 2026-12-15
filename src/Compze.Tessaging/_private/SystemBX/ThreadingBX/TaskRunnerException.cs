namespace Compze.Tessaging._private.SystemBX.ThreadingBX;

class TaskRunnerException(Exception exception, string message) : Exception(message, exception);
