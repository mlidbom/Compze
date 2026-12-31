using Compze.Tessaging.TessageTypes;

namespace AccountManagement.Tapi._private;

/// <summary>
/// This class provides the ability to use type safe navigation of the AccountManagement tapi from a type that does not run on .Net. For instance via Typescript in browser.
/// We generate typescript interfaces for each of the resources exposed via the Tueries and tommands ultimately reachable through the Start Tuery.
/// A generic browser type can then be used to navigate the whole tapi remotely.
/// For .Net clients <see cref="AccountApi"/> is a far more convenient way to consume the tapi.
/// </summary>
static class AccountWebClientApi
{
   public static Remotable.NonTransactional.Tueries.NewableResultLink<StartResource> Start => new();
}
