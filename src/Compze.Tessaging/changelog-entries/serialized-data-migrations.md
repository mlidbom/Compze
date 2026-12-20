- **The Tessaging SQL layers work in a container that hosts no endpoint,** such as the one an application's migration of
  its serialized data runs in: an exactly-once endpoint now contributes its tables to the domain database's schema only in
  its own container.
