#nullable enable

using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    public sealed class InteractionControllerTests
    {
        private static readonly MapPosition Here = new MapPosition(0f, 0f);

        private static InteractionController Create() => new InteractionController(new InteractionSelector(new[]
        {
            new InteractionTarget("a", InteractionKind.QuestBoard, Here, 1f, 1f)
        }));

        [Test]
        public void ActiveLaCibleALAppuiSeulement()
        {
            InteractionController controller = Create();
            Assert.That(controller.Tick(Here, true, false), Is.Null);
            Assert.That(controller.Current!.Id, Is.EqualTo("a"));
            Assert.That(controller.Tick(Here, true, true)!.Id, Is.EqualTo("a"));
            Assert.That(controller.Tick(new MapPosition(5f, 0f), true, true), Is.Null);
        }

        [Test]
        public void LAppuiQuiFermeUnCadreNeLeRouvrePas()
        {
            InteractionController controller = Create();
            controller.Tick(Here, true, false);
            controller.Tick(Here, true, true);

            Assert.That(controller.Tick(Here, false, true), Is.Null);
            Assert.That(controller.Current, Is.Null);

            // L'interface a rendu la main au monde dans la frame de l'appui.
            Assert.That(controller.Tick(Here, true, true), Is.Null);
            Assert.That(controller.Current!.Id, Is.EqualTo("a"));
            Assert.That(controller.Tick(Here, true, true)!.Id, Is.EqualTo("a"));
        }
    }
}
