- **No longer depends on Compze.DocumentDb,** of which it used one small cache. An application that uses the document db, and got its
  package only through this one, must reference Compze.DocumentDb itself.
- **Fixed: `QueryModelGeneratingQueryModelReader` threw when a query model was requested a second time as a base class of its class.**
  It now returns the model it generated the first time, as it does for a model requested as its own class.
