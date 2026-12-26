- **Tentities and shared tentities are compared by their class and id, no longer by reference.** Two instances of the same
  tentity, such as the one in the taggregate as last committed and the one in a unit of work's copy, are now equal to
  `Equals`, `==`, sets, dictionaries and `Contains`. If your code relies on them being different, use `ReferenceEquals`.
  - **Equal tentities can have different states,** since each instance is one version of the tentity.
  - **A tentity equals only itself until its created tevent has given it its id.** Comparing it with another tentity of its
    class, or getting its hash code, throws. Only a tentity's own constructor, and code that constructs one itself, can meet one.
  - **A class that overrides `Equals(object)` gets the same answer from `==`.** You can delete an override that compares
    the class and the id.
