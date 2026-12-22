using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class GpuEngineLoadTests
    {
        private const string Card = "luid_0x00000000_0x0000C2F5_phys_0";

        [Test]
        public void Highest_SumsProgramsOnOneEngine_AndIgnoresTheGame()
        {
            var load = new GpuEngineLoad(new[] { 42 });
            load.Add($"pid_42_{Card}_eng_0_engtype_3D", 90d);
            load.Add($"pid_7_{Card}_eng_0_engtype_3D", 10d);
            load.Add($"pid_8_{Card}_eng_0_engtype_3D", 15d);
            load.Add($"pid_7_{Card}_eng_1_engtype_VideoDecode", 20d);

            Assert.That(load.Highest(), Is.EqualTo(0.25).Within(1e-9));
        }

        [Test]
        public void Highest_IsZeroWithoutOtherPrograms_AndNeverAboveOne()
        {
            var load = new GpuEngineLoad(new[] { 42 });
            Assert.That(load.Highest(), Is.Zero);

            load.Add($"pid_7_{Card}_eng_0_engtype_3D", 80d);
            load.Add($"pid_8_{Card}_eng_0_engtype_3D", 80d);
            Assert.That(load.Highest(), Is.EqualTo(1d));
        }

        [TestCase("")]
        [TestCase("pid_")]
        [TestCase("pid_7")]
        [TestCase("pid_x_luid_0")]
        [TestCase("_Total")]
        public void Add_RefusesAnUnknownName(string instance)
        {
            Assert.Throws<FormatException>(() => new GpuEngineLoad(Array.Empty<int>()).Add(instance, 1d));
        }
    }
}
