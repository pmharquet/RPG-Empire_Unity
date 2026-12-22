using NUnit.Framework.Interfaces;
using RpgEmpire.Tests.PlayMode;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(TestLog))]

namespace RpgEmpire.Tests.PlayMode
{
    /// <summary>
    /// Nomme au journal chaque test qui commence et qui finit, en EditMode comme en PlayMode. Unity ne coupe pas un test
    /// synchrone qui boucle : unity-session.ps1 lit ces lignes pour fermer l'éditeur et nommer le coupable.
    /// </summary>
    public sealed class TestLog : ITestRunCallback
    {
        public void RunStarted(ITest testsToRun)
        {
        }

        public void RunFinished(ITestResult testResults)
        {
        }

        public void TestStarted(ITest test)
        {
            if (!test.IsSuite)
            {
                Write($"[Test] DEBUT {test.FullName}");
            }
        }

        public void TestFinished(ITestResult result)
        {
            if (!result.Test.IsSuite)
            {
                Write($"[Test] FIN {result.Test.FullName} {result.ResultState.Status}");
            }
        }

        private static void Write(string line) =>
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);
    }
}
