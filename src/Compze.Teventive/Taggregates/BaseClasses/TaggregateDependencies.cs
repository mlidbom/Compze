namespace Compze.Teventive.Taggregates.BaseClasses;

///<summary>What Compze hands every taggregate it builds, such as the clock that stamps the taggregate's tevents. The taggregate base<br/>
/// class's constructor takes it, and each taggregate class's constructor takes it and passes it on: <c>public User(TaggregateDependencies dependencies) : base(dependencies) {}</c></summary>
///<remarks>Only Compze makes one, from the container that builds the taggregate, so a taggregate's tevents are stamped by that<br/>
/// container's <see cref="TimeProvider"/>. A store builds each taggregate by the factory or registration it is declared with, handing it<br/>
/// the container's <see cref="TaggregateDependencies"/>; <see cref="TaggregateStores.ITaggregateInstantiator"/> does the same for a<br/>
/// taggregate in no store. A registration resolves it from the container as any other service.</remarks>
///<remarks>What Compze needs of a taggregate later becomes a member of this class, so no taggregate's constructor changes for it.</remarks>
public sealed class TaggregateDependencies
{
   //review-naming: TaggregateDependencies, the design's working name for what Compze hands every taggregate it builds
   //   (compze-clock-is-timeprovider, 2026-12-08).
   internal TaggregateDependencies(TimeProvider clock) => Clock = clock;

   ///<summary>The container's clock, which stamps the taggregate's tevents.</summary>
   internal TimeProvider Clock { get; }
}
