- **A taggregate class whose registration takes a scoped service now fails when the store first restores an instance of it,**
  with the container's own error, rather than when the container is built. So does a service that `StoredInJsonFiles`
  finds the folder with, when it is scoped. The store resolves both from the container's root, which refuses a scoped
  service.
