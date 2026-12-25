using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.BaseClasses.Shared;
using Compze.Teventive.Taggregates.Tevents;
using static System.Console;

#pragma warning disable // Documentation example code: a small example domain that is compiled, never run, and shown in regions.
// ReSharper disable ClassNeverInstantiated.Global
// ReSharper disable UnusedMember.Global
// ReSharper disable UnusedType.Global

// ReSharper disable once CheckNamespace
namespace Compze.Documentation.Teventive.Taggregates.SharedTomponentsAndTentities;

#region IPriceTevent
interface IPriceTevent : ITevent
{
   interface IChanged : IPriceTevent
   {
      decimal Amount { get; }
   }
}
#endregion

#region PriceTevent
abstract class PriceTevent : IPriceTevent
{
   internal class Changed(decimal amount) : PriceTevent, IPriceTevent.IChanged
   {
      public decimal Amount { get; } = amount;
   }
}
#endregion

#region Price
class Price : SharedTomponent<IPriceTevent>
{
   static readonly TeventRouting<Price, IPriceTevent> Appliers = DeclareAppliers<Price>(it => it
     .For<IPriceTevent.IChanged>(static (price, changed) => price.Amount = changed.Amount));

   protected override TeventRouting TeventAppliers => Appliers;

   public Price(BoundSharedTomponentSlot<IPriceTevent> slot) : base(slot) {}

   public decimal Amount { get; private set; }

   public void ChangeTo(decimal amount) => Publish(new PriceTevent.Changed(amount));
}
#endregion

#region IProductTevent
interface IProductTevent : ITaggregateTevent
{
   interface ICreated : IProductTevent, ITaggregateCreatedTevent
   {
      string Name { get; }
   }

   interface IRepriced : IProductTevent
   {
      #region IProductPriceTevents
      interface IListPrice<out T> : IRepriced, IPublisherTevent<T> where T : IPriceTevent;
      interface ISalePrice<out T> : IRepriced, IPublisherTevent<T> where T : IPriceTevent;
      #endregion
   }
}

interface IProductTevent<out T> : ITaggregateTevent<T> where T : IProductTevent;
#endregion

#region ProductTevent
abstract class ProductTevent : TaggregateTevent, IProductTevent
{
   protected ProductTevent() {}
   ProductTevent(EntityId taggregateId) : base(taggregateId) {}

   internal class Created(EntityId taggregateId, string name) : ProductTevent(taggregateId), IProductTevent.ICreated
   {
      public string Name { get; } = name;
   }
}

class ProductTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IProductTevent<T> where T : IProductTevent;
#endregion

#region ProductPriceTevents
class ProductListPriceTevent<T>(T tevent) : ProductTevent, IProductTevent.IRepriced.IListPrice<T> where T : IPriceTevent
{
   public T Tevent { get; } = tevent;
}

class ProductSalePriceTevent<T>(T tevent) : ProductTevent, IProductTevent.IRepriced.ISalePrice<T> where T : IPriceTevent
{
   public T Tevent { get; } = tevent;
}
#endregion

class Product : Taggregate<Product, IProductTevent, ProductTevent, IProductTevent<IProductTevent>, ProductTevent<ProductTevent>>
{
   #region ProductSlots
   static class Slots
   {
      internal static readonly SharedTomponentSlot<Product, IProductTevent, ProductTevent, IPriceTevent, IProductTevent.IRepriced.IListPrice<IPriceTevent>> ListPrice =
         new(typeof(ProductListPriceTevent<>), static product => product.ListPrice);

      internal static readonly SharedTomponentSlot<Product, IProductTevent, ProductTevent, IPriceTevent, IProductTevent.IRepriced.ISalePrice<IPriceTevent>> SalePrice =
         new(typeof(ProductSalePriceTevent<>), static product => product.SalePrice);
   }
   #endregion

   #region ProductRouting
   static readonly TeventRouting<Product, IProductTevent> Appliers = DeclareAppliers(it => it
     .For<IProductTevent.ICreated>(static (product, created) => product.Name = created.Name)
     .SharedTomponent(Slots.ListPrice)
     .SharedTomponent(Slots.SalePrice));

   protected override TeventRouting TeventAppliers => Appliers;
   #endregion

   #region ProductConstructor
   public Product(TaggregateDependencies dependencies) : base(dependencies)
   {
      ListPrice = new Price(Slots.ListPrice.BindTo(this));
      SalePrice = new Price(Slots.SalePrice.BindTo(this));
   }

   public string Name { get; private set; } = "";
   public Price ListPrice { get; }
   public Price SalePrice { get; }
   #endregion

   public void Create(string name) => Publish(new ProductTevent.Created(EntityId.New(), name));
}

class Examples
{
   public void ChangeListPrice(ITaggregateStoreUpdater taggregates)
   {
      var product = taggregates.Create<Product>();
      product.Create("Teapot");
      #region ChangeListPrice
      product.ListPrice.ChangeTo(25m);
      #endregion
   }

   public void Subscribe()
   {
      IBestEffortTeventHandlerRegistrar registrar = null!;

      #region SubscribeToListPrice
      registrar.ForTevent<IProductTevent<IProductTevent.IRepriced.IListPrice<IPriceTevent.IChanged>>>(
         changed => WriteLine($"Product {changed.Tevent.TaggregateId}: the list price is now {changed.Tevent.Tevent.Amount}"));
      #endregion

      #region SubscribeToRepricing
      registrar.ForTevent<IProductTevent.IRepriced>(repriced => WriteLine($"Product {repriced.TaggregateId} was repriced"));
      #endregion

      #region SubscribeToEveryPrice
      registrar.ForTevent<IPublisherTevent<IPublisherTevent<IPriceTevent.IChanged>>>(
         changed => WriteLine($"A price is now {changed.Tevent.Tevent.Amount}"));
      #endregion
   }
}

#region IReviewTevent
interface IReviewTevent : ISharedTentityTevent
{
   interface IWritten : IReviewTevent
   {
      int Stars { get; }
   }

   interface IAnswered : IReviewTevent
   {
      string Answer { get; }
   }
}
#endregion

#region ReviewTevent
abstract class ReviewTevent(EntityId entityId) : IReviewTevent
{
   public EntityId EntityId { get; } = entityId;

   internal class Written(EntityId entityId, int stars) : ReviewTevent(entityId), IReviewTevent.IWritten
   {
      public int Stars { get; } = stars;
   }

   internal class Answered(EntityId entityId, string answer) : ReviewTevent(entityId), IReviewTevent.IAnswered
   {
      public string Answer { get; } = answer;
   }
}
#endregion

#region Review
class Review : SharedTentity<Review, IReviewTevent, IReviewTevent.IWritten>
{
   static readonly TeventRouting<Review, IReviewTevent> Appliers = DeclareAppliers(it => it
     .For<IReviewTevent.IWritten>(static (review, written) => review.Stars = written.Stars)
     .For<IReviewTevent.IAnswered>(static (review, answered) => review.Answer = answered.Answer));

   protected override TeventRouting TeventAppliers => Appliers;

   public Review(SharedTentityCollection<Review, IReviewTevent, IReviewTevent.IWritten> reviews) : base(reviews) {}

   public int Stars { get; private set; }
   public string? Answer { get; private set; }

   public void AnswerWith(string answer) => Publish(new ReviewTevent.Answered(Id, answer));
}
#endregion

#region Bundle
interface IBundleTevent : ITaggregateTevent
{
   interface ICreated : IBundleTevent, ITaggregateCreatedTevent
   {
      string Name { get; }
   }

   interface IPrice<out T> : IBundleTevent, IPublisherTevent<T> where T : IPriceTevent;
   interface IReviews<out T> : IBundleTevent, IPublisherTevent<T> where T : IReviewTevent;
}

interface IBundleTevent<out T> : ITaggregateTevent<T> where T : IBundleTevent;

abstract class BundleTevent : TaggregateTevent, IBundleTevent
{
   protected BundleTevent() {}
   BundleTevent(EntityId taggregateId) : base(taggregateId) {}

   internal class Created(EntityId taggregateId, string name) : BundleTevent(taggregateId), IBundleTevent.ICreated
   {
      public string Name { get; } = name;
   }
}

class BundleTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IBundleTevent<T> where T : IBundleTevent;

class BundlePriceTevent<T>(T tevent) : BundleTevent, IBundleTevent.IPrice<T> where T : IPriceTevent
{
   public T Tevent { get; } = tevent;
}

class BundleReviewsTevent<T>(T tevent) : BundleTevent, IBundleTevent.IReviews<T> where T : IReviewTevent
{
   public T Tevent { get; } = tevent;
}

class Bundle : Taggregate<Bundle, IBundleTevent, BundleTevent, IBundleTevent<IBundleTevent>, BundleTevent<BundleTevent>>
{
   static class Slots
   {
      internal static readonly SharedTomponentSlot<Bundle, IBundleTevent, BundleTevent, IPriceTevent, IBundleTevent.IPrice<IPriceTevent>> Price =
         new(typeof(BundlePriceTevent<>), static bundle => bundle.Price);

      internal static readonly SharedTomponentSlot<Bundle, IBundleTevent, BundleTevent, IReviewTevent, IBundleTevent.IReviews<IReviewTevent>> Reviews =
         new(typeof(BundleReviewsTevent<>), static bundle => bundle.Reviews);
   }

   static readonly TeventRouting<Bundle, IBundleTevent> Appliers = DeclareAppliers(it => it
     .For<IBundleTevent.ICreated>(static (bundle, created) => bundle.Name = created.Name)
     .SharedTomponent(Slots.Price)
     .SharedTomponent(Slots.Reviews));

   protected override TeventRouting TeventAppliers => Appliers;

   public Bundle(TaggregateDependencies dependencies) : base(dependencies)
   {
      Price = new Price(Slots.Price.BindTo(this));
      Reviews = new SharedTentityCollection<Review, IReviewTevent, IReviewTevent.IWritten>(Slots.Reviews.BindTo(this));
   }

   public string Name { get; private set; } = "";
   public Price Price { get; }
   public SharedTentityCollection<Review, IReviewTevent, IReviewTevent.IWritten> Reviews { get; }

   public void Create(string name) => Publish(new BundleTevent.Created(EntityId.New(), name));

   public Review AddReview(int stars) => Reviews.AddByPublishing(new ReviewTevent.Written(EntityId.New(), stars));
}
#endregion
