using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Hud;
using UnityEditor;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    /// <summary>
    /// Vraie vue montée sur Hud.uxml. Places, tailles et images sont comparées à celles du Java par les captures
    /// HUD-02 et HUD-03 ; ces tests gardent ce qu'elles ne voient pas.
    /// </summary>
    public sealed class HudViewTests
    {
        private const string Template = "Assets/RpgEmpire/Content/UI/Hud/Hud.uxml";
        private const string IconPrefix = "rpg-hud__weapon--";

        private VisualElement _root = null!;
        private PlayerStatusPresenter _status = null!;

        [SetUp]
        public void SetUp()
        {
            _root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Template).CloneTree();
            _status = new PlayerStatusPresenter(new HudView(_root));
        }

        /// <summary>Ordre de dessin du Java : la jauge, le cadre, puis l'arme.</summary>
        [Test]
        public void HealthBar_IsDrawnUnderTheFrame()
        {
            VisualElement status = _root.Require<VisualElement>("player-status");

            Assert.That(
                status.Children().Select(layer => layer.GetClasses().First()),
                Is.EqualTo(new[] { "rpg-hud__health-track", "rpg-hud__status-frame", "rpg-hud__weapon" }));
            Assert.That(_root.Require<VisualElement>("health-fill").parent, Is.SameAs(status[0]));
        }

        /// <summary>Chaque capture n'affiche qu'une arme ; ici, le joueur passe d'un set à l'autre.</summary>
        [Test]
        public void ChangingWeapon_ReplacesTheIcon()
        {
            VisualElement weapon = _root.Require<VisualElement>("weapon");
            var icons = new List<string>();

            foreach (string tool in new[] { "SW01", "HB01", "BO02", "SW01" })
            {
                _status.SetWeapon(tool);
                icons.Add(string.Join(" ", weapon.GetClasses().Where(name => name.StartsWith(IconPrefix))));
            }

            Assert.That(icons, Is.EqualTo(new[]
            {
                "rpg-hud__weapon--sw01", "rpg-hud__weapon--hb01", "rpg-hud__weapon--bo02", "rpg-hud__weapon--sw01"
            }));
        }
    }
}
