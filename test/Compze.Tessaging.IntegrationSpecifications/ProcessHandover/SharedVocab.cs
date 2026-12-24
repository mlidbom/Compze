using Compze.DependencyInjection.Abstractions;
using Compze.Threading;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.ProcessHandover;

///<summary>The vocab every instance of the <see cref="VocabEndpoint"/> endpoint works on, in memory. A change takes effect once its unit of<br/>
/// work has committed, as in the domain database the instances share.</summary>
sealed class SharedVocab
{
   readonly IMonitor _monitor = IMonitor.New();
   string _meaning = "";

   internal string Meaning => _monitor.Locked(() => _meaning);

   internal void ChangeMeaning(string meaning, IUnitOfWorkResolver unitOfWork) => ChangeOnCommit(_ => meaning, unitOfWork);

   internal void AppendToMeaning(int number, IUnitOfWorkResolver unitOfWork) => ChangeOnCommit(meaning => meaning + number, unitOfWork);

   void ChangeOnCommit(Func<string, string> change, IUnitOfWorkResolver unitOfWork) =>
      unitOfWork.OnCommittedSuccessfully(() => _monitor.Locked(() => { _meaning = change(_meaning); }));
}
