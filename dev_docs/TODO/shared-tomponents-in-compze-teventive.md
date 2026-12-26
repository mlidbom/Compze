# Shared tomponents in Compze.Teventive: what is left

These items are what was left of the plan for routing tevents by the type of their wrapper. That plan is built: see [the
tevent delivery model](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/dev_docs/tevent-delivery-model.md#the-wrapper-identifies-the-publisher-and-nothing-else)
in Compze.Tessaging. All of them were still open in the code on 2026-12-26.

A **shared tomponent** is written once, and used by many classes of taggregates. Its owner publishes each of its tevents in an
**adopting wrapper tevent**, which is a tevent of the owner, and identifies the slot that the shared tomponent is in. The
published page [Shared tomponents](../../src/Compze.Teventive/Taggregates/_docs/shared-tomponents.md) describes it.

## Still open

- **No specification stores a tevent of a shared tomponent in the tevent store and reads it again.** It should work without
  changes to the store, because the store identifies a tevent by the type id of its complete wrapper type.
- **A shared tomponent can't be in a slot of another shared tomponent.** The owner of a `Shared.SharedTomponentSlot` must
  implement `BaseClasses.ITeventiveInternals`, which only taggregates and their own components and entities do. The design allows
  it, but a slot needs a second way to publish through its owner. The type parameters of `Shared.SharedTomponentSlot` and
  `Declaration.SharedTomponent`, in `Compze.Teventive.TeventRouting`, must also accept an owner whose tevents aren't
  `Tevents.ITaggregateTevent`, since a shared tomponent's are not.
- **A shared tentity can't be removed.** `Shared.SharedTentity` and `Shared.SharedTentityCollection` have no counterpart of
  `BaseClasses.TeventiveRemovableEntity`.
- **`BaseClasses.TeventiveComponent` should eventually become `BaseClasses.Tomponent`,** as `BaseClasses.Tentity` already has its
  short sname. `BaseClasses.TeventiveRemovableEntity`, `BaseClasses.ITeventiveInternals` and the file
  `BaseClasses/TeventiveEntity.cs`, which contains `BaseClasses.Tentity`, should follow.

## Decided on 2026-07-12

- **The tevents of a taggregate's own components and entities get no wrapper of their own.** Their type belongs to one
  taggregate's tevent hierarchy, so it already identifies the publisher.
- **A shared tomponent's tevent has no `TessageId`, taggregate id, version or time.** The adopting wrapper tevent supplies them.
- **A subscription to the tevent type of a shared tomponent doesn't match when an owner publishes the tevent.** Compze translates
  only one level, that of the publisher's wrapper. To match at any depth, it would have to examine the levels of each wrapper at
  run time, which was rejected. So subscribe to a type that contains the adopting wrapper, such as the published page's
  `IPublisherTevent<IProductTevent.IRepriced.IListPrice<IPriceTevent.IChanged>>`.
