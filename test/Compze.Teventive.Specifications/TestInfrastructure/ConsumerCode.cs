namespace Compze.Teventive.Specifications.TestInfrastructure;

/// <summary>Code of a consumer of Compze.Teventive's, for the specifications to compile with <see cref="ConsumerBuild"/>.</summary>
static class ConsumerCode
{
   /// <summary>
   /// A <c>User</c> taggregate with the standard structure of its tevents: its tevent hierarchy, rooted in <c>IUserTevent</c>, with<br/>
   /// each level nested in the level it extends, some of them without the <c>I</c>; the tevent classes that mirror it; its wrapper<br/>
   /// tevent; and the taggregate, publishing its tevents.
   /// </summary>
   public const string UserSource = """
                               public interface IUserTevent : ITaggregateTevent
                               {
                                  interface PropertyUpdated : IUserTevent
                                  {
                                     interface Email : PropertyUpdated
                                     {
                                        string NewEmail { get; }
                                     }
                                  }

                                  interface Registered : IUserTevent, ITaggregateCreatedTevent, PropertyUpdated.Email;
                                  interface IChangedEmail : IUserTevent, PropertyUpdated.Email;

                                  interface Profile : IUserTevent
                                  {
                                     interface Renamed : Profile
                                     {
                                        string Name { get; }
                                     }
                                  }
                               }

                               public interface IUserTevent<out T> : ITaggregateTevent<T> where T : IUserTevent;

                               public abstract class UserTevent : TaggregateTevent, IUserTevent
                               {
                                  protected UserTevent() {}
                                  protected UserTevent(EntityId userId) : base(userId) {}

                                  public class Registered(EntityId userId, string email) : UserTevent(userId), IUserTevent.Registered
                                  {
                                     public string NewEmail { get; } = email;
                                  }

                                  public class ChangedEmail(string email) : UserTevent, IUserTevent.IChangedEmail
                                  {
                                     public string NewEmail { get; } = email;
                                  }

                                  public abstract class Profile : UserTevent, IUserTevent.Profile
                                  {
                                     public class Renamed(string name) : Profile, IUserTevent.Profile.Renamed
                                     {
                                        public string Name { get; } = name;
                                     }
                                  }
                               }

                               public class UserTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IUserTevent<T> where T : IUserTevent;

                               public class User : Taggregate<User, IUserTevent, UserTevent, IUserTevent<IUserTevent>, UserTevent<UserTevent>>
                               {
                                  static readonly TeventRouting<User, IUserTevent> Appliers = DeclareAppliers(it => it
                                    .For<IUserTevent.PropertyUpdated.Email>(static (user, updated) => user.Email = updated.NewEmail)
                                    .IgnoreUnhandled<IUserTevent>());

                                  protected override TeventRouting TeventAppliers => Appliers;

                                  public User(TaggregateDependencies dependencies) : base(dependencies) {}

                                  public string Email { get; private set; } = "";

                                  public void Register(string email) => Publish(new UserTevent.Registered(EntityId.New(), email));
                                  public void ChangeEmail(string email) => Publish(new UserTevent.ChangedEmail(email));
                                  public void Rename(string name) => Publish(new UserTevent.Profile.Renamed(name));
                               }

                               """;

   /// <summary>
   /// An <c>Animal</c> taggregate, and a <c>Cat</c> that inherits it, with the standard structure of their tevents: the cat's own<br/>
   /// tevents rooted in <c>ICatTevent</c>, which extends the animal's root, <c>IAnimalTevent</c>, and each taggregate's wrapper tevent.
   /// </summary>
   public const string AnimalAndDerivedCatSource = """
                                                     public interface IAnimalTevent : ITaggregateTevent
                                                     {
                                                        interface Born : IAnimalTevent, ITaggregateCreatedTevent;
                                                     }

                                                     public interface IAnimalTevent<out T> : ITaggregateTevent<T> where T : IAnimalTevent;

                                                     public interface ICatTevent : IAnimalTevent
                                                     {
                                                        interface Meowed : ICatTevent;
                                                     }

                                                     public interface ICatTevent<out T> : IAnimalTevent<T> where T : IAnimalTevent;

                                                     public abstract class AnimalTevent : TaggregateTevent, IAnimalTevent
                                                     {
                                                        protected AnimalTevent() {}
                                                        protected AnimalTevent(EntityId animalId) : base(animalId) {}

                                                        public class Born(EntityId animalId) : AnimalTevent(animalId), IAnimalTevent.Born;
                                                     }

                                                     public abstract class CatTevent : AnimalTevent, ICatTevent
                                                     {
                                                        public class Meowed : CatTevent, ICatTevent.Meowed;
                                                     }

                                                     public class AnimalTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IAnimalTevent<T> where T : IAnimalTevent;
                                                     public class CatTevent<T>(T tevent) : AnimalTevent<T>(tevent), ICatTevent<T> where T : IAnimalTevent;

                                                     public abstract class Animal : Taggregate<Animal, IAnimalTevent, AnimalTevent, IAnimalTevent<IAnimalTevent>, AnimalTevent<AnimalTevent>>
                                                     {
                                                        protected static readonly TeventRouting<Animal, IAnimalTevent> AnimalAppliers = DeclareAppliers(it => it.IgnoreUnhandled<IAnimalTevent>());

                                                        protected Animal(TaggregateDependencies dependencies) : base(dependencies) {}

                                                        public void RegisterBirth() => Publish(new AnimalTevent.Born(EntityId.New()));
                                                     }

                                                     public class Cat : Animal
                                                     {
                                                        static readonly TeventRouting<Cat, IAnimalTevent> CatAppliers = AnimalAppliers.Extend<Cat>(_ => {});
                                                        protected override TeventRouting TeventAppliers => CatAppliers;
                                                        protected override Type WrapperTeventImplementation => typeof(CatTevent<>);

                                                        public Cat(TaggregateDependencies dependencies) : base(dependencies) {}

                                                        public void Meow() => Publish(new CatTevent.Meowed());
                                                     }

                                                     """;
}
