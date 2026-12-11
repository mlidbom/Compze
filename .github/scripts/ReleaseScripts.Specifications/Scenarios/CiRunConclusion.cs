namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>How a <see cref="ScenarioCiRun"/> ended, as GitHub's API states a completed run's conclusion.</summary>
public enum CiRunConclusion
{
   /// <summary>Every job of the run succeeded: GitHub's <c>success</c>.</summary>
   Success,

   /// <summary>A job of the run failed: GitHub's <c>failure</c>.</summary>
   Failure,

   /// <summary>The run was cancelled before it ended: GitHub's <c>cancelled</c>.</summary>
   Cancelled
}
