using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Input;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.LowLevel;

namespace RpgEmpire.Tests.EditMode.Input
{
    /// <summary>Libellés tirés du .inputactions importé. Demande l'éditeur.</summary>
    public class PlayerInputLabelTests
    {
        private const InputButtons DebugButtons =
            InputButtons.DebugToggle | InputButtons.DebugHeal | InputButtons.DebugHurt;

        private const string FontPath = "Assets/RpgEmpire/Content/UI/Common/Fonts/SinisterRegular.ttf";

        private InputActionAsset _asset = null!;
        private PlayerInputReader _reader = null!;

        [OneTimeSetUp]
        public void Load()
        {
            _asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(
                "Assets/RpgEmpire/Runtime/Input/RpgEmpire.inputactions"));
            _reader = new PlayerInputReader(_asset);
            Assert.That(FontEngine.LoadFontFace(FontPath), Is.EqualTo(FontEngineError.Success), FontPath);
        }

        [OneTimeTearDown]
        public void Unload()
        {
            _reader?.Dispose();
            UnityEngine.Object.DestroyImmediate(_asset);
        }

        [Test]
        public void ChaqueLibelleTientEnDixSignesDeLaPolice(
            [ValueSource(nameof(GameAndInterfaceButtons))] InputButtons button, [Values] bool gamepad)
        {
            string label = _reader.GetLabel(button, gamepad);

            Assert.That(label, Has.Length.InRange(1, 10));
            Assert.That(label.Where(c => !FontEngine.TryGetGlyphIndex(c, out uint glyph) || glyph == 0), Is.Empty, label);
        }

        [Test]
        public void UneActionADeuxBoutonsNeMontreQueLePremier()
        {
            string attack = _reader.GetLabel(InputButtons.Attack, gamepad: true);

            Assert.That(attack, Is.EqualTo(_reader.GetLabel(InputButtons.Accept, gamepad: true)), "tous deux sur le bouton ouest");
        }

        private static IEnumerable<InputButtons> GameAndInterfaceButtons() =>
            Enum.GetValues(typeof(InputButtons)).Cast<InputButtons>()
                .Where(button => button != InputButtons.None && (button & DebugButtons) == 0);
    }
}
