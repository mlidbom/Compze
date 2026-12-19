- A unit of work that holds a database connection and then writes the store's files is refused, as before, by a message that
  names the store's folder and `AcceptingNonAtomicCommitsWithADatabase()`, and says the transaction holds another durable
  resource, such as a database connection. When the connection joins after the files, the refusal is the connection's: the
  transaction holds a durable resource already.
