using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private;

///<summary>A tuery or tommand of the administration API. Only an administration navigator, such as<br/>
/// <see cref="ThisEndpointAdministrationNavigator"/>, takes one: the application's navigator refuses it.</summary>
interface IAdministrationTessage : ITypermediaTessage;

///<summary>A tuery of the administration API that the administered endpoint answers.</summary>
interface IAdministrationTuery<TResult> : IAdministrationTessage, IRemotableTuery<TResult>
{
   Task<TResult> AnswerAsync(EndpointUnderAdministration endpoint);
}

///<summary>A tommand of the administration API: an act on the administered endpoint.</summary>
interface IAdministrationTommand : IAdministrationTessage, IAtMostOnceTypermediaTommand
{
   Task ExecuteAsync(EndpointUnderAdministration endpoint);
}
