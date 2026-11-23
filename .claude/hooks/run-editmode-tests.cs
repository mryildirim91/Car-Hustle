// Evaluated inside the running Unity Editor by compile-and-test.sh via `unity command script eval`.
// Lives outside Assets/, so Unity never compiles it into the project.
// Runs all EditMode tests synchronously and returns:
//   line 1: "finished=<bool> passed=<n> failed=<n> skipped=<n>"
//   then one line per failed test: "<FullName>: <message>"
using System.Collections.Generic;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

class Collector : ICallbacks
{
    public readonly List<string> Failures = new List<string>();
    public int Passed, Failed, Skipped;
    public bool Finished;

    public void RunStarted(ITestAdaptor testsToRun) { }
    public void TestStarted(ITestAdaptor test) { }

    public void RunFinished(ITestResultAdaptor result)
    {
        Passed = result.PassCount;
        Failed = result.FailCount;
        Skipped = result.SkipCount;
        Finished = true;
    }

    public void TestFinished(ITestResultAdaptor result)
    {
        if (!result.HasChildren && result.TestStatus == TestStatus.Failed)
            Failures.Add(result.FullName + ": " + (result.Message ?? "").Trim().Replace("\n", " "));
    }
}

var api = ScriptableObject.CreateInstance<TestRunnerApi>();
var collector = new Collector();
api.RegisterCallbacks(collector);
try
{
    // Synchronous so results exist before this eval returns. [UnityTest] coroutine tests can't run this way;
    // the conventions only use plain [Test] EditMode tests.
    api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }) { runSynchronously = true });
}
finally
{
    api.UnregisterCallbacks(collector);
    UnityEngine.Object.DestroyImmediate(api);
}

$"finished={collector.Finished.ToString().ToLower()} passed={collector.Passed} failed={collector.Failed} skipped={collector.Skipped}"
    + (collector.Failures.Count > 0 ? "\n" + string.Join("\n", collector.Failures) : "")
