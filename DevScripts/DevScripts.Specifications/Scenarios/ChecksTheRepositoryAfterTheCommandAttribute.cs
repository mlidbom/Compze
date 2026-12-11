namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// Marks a scenario whose facts read what it checks after its command: what <c>C-FlexRef-Sync</c> and the csproj check then still find<br/>
/// to change, and whether the solution builds (<see cref="CommandOutcome"/>). Only a scenario so marked checks them: they cost a<br/>
/// scenario most of its processor time, the build alone some 13 s. Its nested scenarios don't inherit the mark: each is marked<br/>
/// when its own facts read them.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ChecksTheRepositoryAfterTheCommandAttribute : Attribute;
