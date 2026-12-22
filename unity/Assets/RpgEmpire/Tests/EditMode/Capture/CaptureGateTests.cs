using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Capture;
using UnityEditor.TestTools.TestRunner.Api;

namespace RpgEmpire.Tests.EditMode.Capture
{
    public sealed class CaptureGateTests
    {
        private static readonly (string, TestStatus)[] Results =
        {
            ("N.Import.Map", TestStatus.Passed),
            ("N.Import.Sizes(48)", TestStatus.Passed),
            ("N.Import.Sizes(24)", TestStatus.Failed),
            ("N.ImportLater.Map", TestStatus.Passed),
            ("N.Clips.All", TestStatus.Skipped),
        };

        [TestCase("N.Import.Map; N.ImportLater", "N.Import.Sizes(24)")]
        [TestCase("N.Import.Sizes", "N.Import.Sizes(24)")]
        [TestCase("N.Imp", "N.Imp,N.Import.Sizes(24)")]
        [TestCase("N.Clips.All", "N.Clips.All,N.Import.Sizes(24)")]
        public void Refusals_NameWhatDidNotPass(string names, string refused)
        {
            string[] found = CaptureGate.Refusals(CaptureGate.Split(names), Results)
                .Select(refusal => refusal.Split(' ')[0]).ToArray();

            Assert.That(string.Join(",", found), Is.EqualTo(refused));
        }

        [Test]
        public void EverythingPassed_LetsTheCapturesStart()
        {
            (string, TestStatus)[] passed = Results.Where(result => result.Item2 == TestStatus.Passed).ToArray();

            Assert.That(CaptureGate.Refusals(CaptureGate.Split("N.Import;N.ImportLater.Map;"), passed), Is.Empty);
        }
    }
}
