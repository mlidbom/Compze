namespace Compze.Must._private.Serialization;

/// <summary>
/// Thrown when serializing a value reaches one of the limits Must serializes within, which keep a value from taking the
/// test process down or stalling its failure message. Unlike an exception the value's own code throws, its message alone
/// says what went wrong.
/// </summary>
abstract class SerializationLimitReachedException(string message) : Exception(message);
