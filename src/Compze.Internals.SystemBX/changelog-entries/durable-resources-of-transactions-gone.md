- **Breaking.** `DurableResource` and `DurableResourcesOfTransactions` are gone. A database connection of Compze's and a memory
  image state store's files are still refused together in one transaction: .NET refuses a transaction's second durable
  participant.
