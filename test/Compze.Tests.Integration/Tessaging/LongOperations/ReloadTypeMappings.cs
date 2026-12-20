using Compze.TypeIdentifiers;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

static class ReloadTypeMappings
{
   internal static void Declare(IAssemblyTypeMappingRegistrar map) =>
      map.Map<Reload>("79f81019-d8a6-4188-864f-882a83a5827f")
         .Map<IReloadTevent>("40100835-7d51-4492-be04-4b2b3f524358")
         .Map<IReloadTevent.IAwaitingStart>("8cb13dbf-97e8-42ae-bb33-7a51a2dfa354")
         .Map<IReloadTevent.IBegun>("d814a216-2cc3-4c56-8fd1-7efb43e90608")
         .Map<IReloadTevent.IResumed>("2529647c-bf40-43b4-be26-8fd7046a8643")
         .Map<IReloadTevent.IStopped>("31e4360e-3064-416f-beec-5115c3be988a")
         .Map<IReloadTevent.ICompleted>("946912be-d721-447d-aea3-8a0ac6ead995")
         .Map<ReloadTevent>("143a1089-5c81-4e8c-a435-38bab410d57a")
         .Map<ReloadTevent.Begun>("8814474e-edfb-4509-88bf-c2ae80b62525")
         .Map<ReloadTevent.Resumed>("54cfc5d5-2bcc-4466-bd42-9dcaa93e38ae")
         .Map<ReloadTevent.Stopped>("b06b0ec6-24bc-4c39-a7a6-76e3a30ef82b")
         .Map<ReloadTevent.Completed>("f0da6715-b6bd-4e7a-bb68-e2bbc23de3c2")
         .Map<StartReloadTommand>("a6c4f91a-fb99-47a6-9e60-2da7cecc0af5")
         .Map<IReloadStartTevent>("f8cdd619-7e3b-41e1-9af9-bc42360ddab6")
         .Map<IReloadStartTevent.Confirmed>("a8c3f93f-7d15-46fe-be58-b98811bbbc88")
         .Map<IReloadStartTevent.Unconfirmed>("8ac3fe8d-b235-439e-b5c0-ac0d15db98ba")
         .Map<IReloadStartTevent.DeadlineElapsed>("f128ee77-7610-4765-8ac6-e1bf3cbb13ca")
         .Map<ReloadStartTevent>("e6889f69-91c4-4703-806b-49c30d5ea284")
         .Map<ReloadStartTevent.Confirmed>("91fd509c-7c1c-4ccc-a5a1-ae82963da9f4")
         .Map<ReloadStartTevent.Unconfirmed>("04a67e6e-0db3-40f5-8747-b5ccfc0fa26b")
         .Map<ReloadStartTevent.DeadlineElapsed>("c7c467bf-8590-464a-a9bb-ec3f952fa853")
         .MapOpenGeneric(typeof(IReloadTevent<>), "048468e0-06a7-48b5-9244-f92a32ce161c")
         .MapOpenGeneric(typeof(ReloadTevent<>), "5077e102-a2cd-4432-a91d-3744f235a4ed");
}
