- **Taggregates and tentities, shared ones included, are compared by type and id, no longer by reference.** Two instances of
  the same taggregate, such as the one last committed and a unit of work's own copy, are now equal to `Equals`, `==`, sets,
  dictionaries and `Contains`, and so are two instances of the same tentity.
  [Equality](https://compze.net/Compze/Teventive/Taggregates/_docs/taggregates.html#equality) describes it.

  ```csharp
  var user = reader.Get<User>(id);
  var userToChange = taggregates.GetForUpdate<User>(id);
  user == userToChange // was false, is now true
  ```

  - **If your code relies on two instances being different, use `ReferenceEquals`.** Equal instances can have different
    states, since each is one version of the taggregate. So a comparison doesn't tell you whether anything has changed.
  - **The type is the instance's actual type,** as `GetType()` returns it.
  - **`==` between two variables of an interface type, such as `ITaggregate`, still compares references,** as it does for every
    interface in C#. Use `Equals` there.
  - **An instance whose created tevent isn't published yet has no id, and equals only itself.** Comparing it with another
    instance of its type, getting its hash code, or adding it to a set now throws. Comparing it with `null` works.
  - **`==` gives the same answer as `Equals(object)` in a class that overrides it.** You can delete an override that compares
    type and id.
- **Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha),** whose `Entity<TEntity>` taggregates get their equality
  from.
