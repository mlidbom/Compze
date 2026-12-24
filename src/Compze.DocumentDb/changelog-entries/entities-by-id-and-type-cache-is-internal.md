- **`Infrastructure.EntitiesByIdAndTypeCache` is no longer public:** it is the document db session's own cache of the documents it has
  read. It was public only for the tevent store, which no longer uses it. Code that uses it needs a dictionary of its own.
