using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class BlockPlanTests
    {
        private static readonly MachineLoad Quiet = new MachineLoad(0.02, 0.05, 0.01);
        private static readonly MachineLoad Busy = new MachineLoad(0.5, 0.9, 0.01);

        [Test]
        public void QuietMachine_MeasuresEveryFrameOnce()
        {
            var plan = new BlockPlan(700);
            while (!plan.IsDone)
            {
                Assert.That(plan.Judge(Quiet), Is.True);
            }

            Assert.That(plan.Blocks.Select(block => block.FirstFrame), Is.EqualTo(new[] { 0, 300, 600 }));
            Assert.That(plan.Blocks.Select(block => block.Frames), Is.EqualTo(new[] { 300, 300, 100 }));
            Assert.That(plan.IsDisturbed, Is.False);
        }

        [Test]
        public void DisturbedBlock_IsMeasuredAgainAtTheSamePlace()
        {
            var plan = new BlockPlan(600);
            plan.Judge(Quiet);

            Assert.That(plan.Judge(Busy), Is.False);

            Assert.That(plan.First, Is.EqualTo(300));
            Assert.That(plan.IsDone, Is.False);
            Assert.That(plan.Judge(Quiet), Is.True);
            Assert.That(plan.IsDone, Is.True);
            Assert.That(plan.Blocks.Select(block => block.IsKept), Is.EqualTo(new[] { true, false, true }));
            Assert.That(plan.IsDisturbed, Is.False, "l'essai gêné ne compte pas");
        }

        [TestCase(0.10, 0.25, 0.05, true)]
        [TestCase(0.11, 0.25, 0.05, false)]
        [TestCase(0.02, 0.26, 0.05, false, Description = "pic court que la moyenne cache")]
        [TestCase(0.02, 0.05, 0.06, false)]
        [TestCase(0.02, 0.05, null, true, Description = "charge graphique inconnue")]
        [TestCase(0.11, 0.25, null, false)]
        public void Judge_AcceptsTheLimitsThemselves(double cpu, double peak, double? gpu, bool expected)
        {
            Assert.That(new BlockPlan(300).Judge(new MachineLoad(cpu, peak, gpu)), Is.EqualTo(expected));
        }

        [Test]
        public void MachineThatNeverRests_KeepsTheLeastDisturbedTry()
        {
            var plan = new BlockPlan(600);
            var settled = new List<bool>();
            var best = new List<bool>();
            foreach (double cpu in new[] { 0.9, 0.3, 0.6, 0.4 })
            {
                settled.Add(plan.Judge(new MachineLoad(cpu, cpu, 0.01)));
                best.Add(plan.IsLastBest);
            }

            Assert.That(settled, Is.EqualTo(new[] { false, false, false, true }));
            Assert.That(best, Is.EqualTo(new[] { true, true, false, false }));
            Assert.That(plan.Blocks.Single(block => block.IsKept).OtherCpu, Is.EqualTo(0.3));
            Assert.That(plan.IsDisturbed, Is.True);
            Assert.That(plan.First, Is.EqualTo(300));

            // Le bloc suivant repart de zéro : un essai plus gêné y est de nouveau le meilleur.
            plan.Judge(Busy);
            Assert.That(plan.IsLastBest, Is.True);
        }

        [Test]
        public void LeastDisturbed_ComparesEachLoadToItsOwnLimit()
        {
            // 8 % de la carte graphique dépassent moins leur limite de 5 % que 20 % du processeur la leur de 10 %.
            var plan = new BlockPlan(300);
            plan.Judge(new MachineLoad(0.20, 0.20, 0.01));
            plan.Judge(new MachineLoad(0.02, 0.05, 0.08));

            Assert.That(plan.IsLastBest, Is.True);
        }

        [Test]
        public void NoTimeLeft_SettlesABlockAtOnce()
        {
            var plan = new BlockPlan(300);

            Assert.That(plan.Judge(Busy, canRetry: false), Is.True);
            Assert.That(plan.IsDone, Is.True);
            Assert.That(plan.IsDisturbed, Is.True);
        }

        [Test]
        public void Judge_RefusesABlockAfterTheEnd()
        {
            var plan = new BlockPlan(300);
            plan.Judge(Quiet);

            Assert.Throws<InvalidOperationException>(() => plan.Judge(Quiet));
        }
    }
}
