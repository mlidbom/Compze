- **Requires Compze.Internals.Serialization 0.78.0-alpha (was 0.77.0-alpha), and Compze.SerializedData 0.1.0-alpha, a new
  dependency:** what an application declares about its serialized data. The serializer of what an endpoint sends, and
  stores in its inbox and outbox, refuses an invalid declaration, made with Compze.SerializedData's attributes, as it
  first serializes the type, with a message that says what to correct, and otherwise serializes as before: the
  declarations take effect only in a migration, which a later release brings.
