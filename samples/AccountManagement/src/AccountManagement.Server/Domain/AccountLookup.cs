namespace AccountManagement.Domain;

closed class AccountLookup
{
   public sealed class Found(Account account) : AccountLookup
   {
      public Account Account { get; } = account;
   }

   public sealed class Missing : AccountLookup;
}
