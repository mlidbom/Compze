using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private;

///<summary>A tuery or tommand of the administration API, as a typermedia tessage: every <see cref="IAdministrationTuery{TResult}"/><br/>
/// and <see cref="IAdministrationTommand"/> is one. The application's navigator refuses one, should a cast get one to it.</summary>
interface IAdministrationTessage : ITypermediaTessage;
