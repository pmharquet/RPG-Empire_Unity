using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Animation;

namespace RpgEmpire.Tests.EditMode.Sprites
{
    public sealed class SpriteAnimatorTests
    {
        private static SpriteClip Clip(string id, bool loop, params float[] durations)
        {
            var cells = Enumerable.Range(0, SpriteClip.DirectionCount)
                .Select(row => durations.Select((_, column) => new SpriteCell(row, column)).ToArray())
                .ToArray();
            return new SpriteClip(id, loop, durations, cells);
        }

        private static SpriteAnimator Animator(bool restartOnTurn = true) => new SpriteAnimator(
            new SpriteClipSet(new[]
            {
                Clip("idle", true, 1f),
                Clip("run", true, 0.08f, 0.055f, 0.115f, 0.08f, 0.055f, 0.115f),
                Clip("hit", false, 0.075f, 0.075f, 0.075f, 0.075f),
            }, restartOnTurn), "idle");

        [TestCase(0.0, 0)]
        [TestCase(0.079, 0)]
        [TestCase(0.081, 1)]
        [TestCase(0.136, 2)]
        [TestCase(0.249, 2)]
        [TestCase(0.251, 3)]
        [TestCase(0.499, 5)]
        [TestCase(0.501, 0)]
        [TestCase(5.081, 1)]
        public void FrameSuitLesDureesInegalesEtBoucle(double time, int expected)
        {
            var clip = Clip("run", true, 0.08f, 0.055f, 0.115f, 0.08f, 0.055f, 0.115f);

            Assert.That(clip.FrameIndexAt(time), Is.EqualTo(expected));
        }

        [Test]
        public void ClipNonBoucleResteSurSaDerniereFrame()
        {
            var animator = Animator();
            animator.Play("hit", SpriteDirection.Up);

            Assert.That(animator.Tick(0.2f), Is.True);
            Assert.That(animator.IsFinished, Is.False);
            animator.Tick(10f);

            Assert.That(animator.Cell, Is.EqualTo(new SpriteCell(1, 3)));
            Assert.That(animator.IsFinished, Is.True);
            Assert.That(animator.Tick(1f), Is.False);
        }

        [Test]
        public void ChangerDeClipRepartDeZero()
        {
            var animator = Animator(restartOnTurn: false);
            animator.Play("run", SpriteDirection.Down);
            animator.Tick(0.3f);

            Assert.That(animator.Play("hit", SpriteDirection.Down), Is.True);
            Assert.That(animator.Elapsed, Is.Zero);
            Assert.That(animator.FrameIndex, Is.Zero);
        }

        [TestCase(true, 0)]
        [TestCase(false, 3)]
        public void SeTournerRepartDeZeroSeulementPourLeJoueur(bool restartOnTurn, int expectedColumn)
        {
            var animator = Animator(restartOnTurn);
            animator.Play("run", SpriteDirection.Down);
            animator.Tick(0.3f);

            animator.Play("run", SpriteDirection.Right);

            Assert.That(animator.Cell, Is.EqualTo(new SpriteCell(3, expectedColumn)));
        }

        [Test]
        public void RedemanderLeClipEnCoursNeChangeRienSaufRelance()
        {
            var animator = Animator();
            animator.Play("hit", SpriteDirection.Down);
            animator.Tick(0.1f);

            Assert.That(animator.Play("hit", SpriteDirection.Down), Is.False);
            Assert.That(animator.FrameIndex, Is.EqualTo(1));
            Assert.That(animator.Play("hit", SpriteDirection.Down, restart: true), Is.True);
            Assert.That(animator.FrameIndex, Is.Zero);
        }

        [Test]
        public void PetitsPasEtGrandPasDonnentLaMemeFrame()
        {
            var small = Animator();
            var large = Animator();
            small.Play("run", SpriteDirection.Down);
            large.Play("run", SpriteDirection.Down);

            for (var i = 0; i < 64 * 60; i++)
            {
                small.Tick(1f / 64f);
            }

            large.Tick(60f);
            small.Tick(0.1f);
            large.Tick(0.1f);

            Assert.That(small.Elapsed, Is.EqualTo(large.Elapsed).Within(1e-6));
            Assert.That(small.FrameIndex, Is.EqualTo(large.FrameIndex));
        }

        [Test]
        public void OrientationAbsenteReprendLaVueDeFace()
        {
            SpriteCell[]?[] cells = { new[] { new SpriteCell(0, 0) }, null, null, null };
            var clip = new SpriteClip("idle", true, new[] { 1f }, cells);

            Assert.That(clip.CellAt(SpriteDirection.Left, 0), Is.EqualTo(new SpriteCell(0, 0)));
        }

        [Test]
        public void EntreesInvalidesRefusees()
        {
            Assert.Throws<ArgumentException>(() => Clip("vide", true));
            Assert.Throws<ArgumentException>(() => Clip("nul", true, 0.1f, 0f));
            Assert.Throws<ArgumentException>(() => Animator().Play("inconnu", SpriteDirection.Down));
            Assert.Throws<ArgumentOutOfRangeException>(() => Animator().Tick(-0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Animator().Tick(float.NaN));
        }
    }
}
