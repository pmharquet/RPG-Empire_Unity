using System;
using System.Collections;
using RpgEmpire.Tests.PlayMode.Journeys;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Souris, clavier et manette virtuels, pour les gestes que les mains du pilote ne font pas : viser un écran,
    /// tourner la molette, pencher un stick. À créer après elles, qui coupent les périphériques déjà branchés.
    /// </summary>
    internal sealed class PlayerDevices : IDisposable
    {
        private const float WheelNotch = 120f;

        /// <summary>Plus long que le délai d'un double-clic, réglable dans Windows.</summary>
        private const float SeparateClicksSeconds = 1f;

        private readonly Keyboard _keyboard = InputSystem.AddDevice<Keyboard>("Clavier du joueur");
        private readonly Mouse _mouse = InputSystem.AddDevice<Mouse>("Souris du joueur");
        private readonly Gamepad _pad = InputSystem.AddDevice<Gamepad>("Manette du joueur");
        private readonly GameObject _clicks = new GameObject("Clics sans focus", typeof(UnfocusedClicks));
        private KeyboardState _keys;
        private MouseState _pointer;
        private GamepadState _buttons;
        private float _lastClick;
        private float _lastClickInGame;

        public PlayerDevices() => Object.DontDestroyOnLoad(_clicks);

        public void Dispose()
        {
            Object.Destroy(_clicks);
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.RemoveDevice(_pad);
        }

        /// <summary>Clique sur un élément d'essai posé par-dessus le jeu, dans le même panneau.</summary>
        /// <param name="frame">Cadre du jeu.</param>
        /// <param name="report">Reçoit vrai si le clic est arrivé.</param>
        public IEnumerator ClickWitness(VisualElement frame, Action<bool> report)
        {
            bool arrives = false;
            var witness = new VisualElement
            {
                style = { position = Position.Absolute, left = 20f, top = 20f, width = 40f, height = 40f }
            };
            witness.RegisterCallback<ClickEvent>(_ => arrives = true);
            frame.parent.Add(witness);
            yield return null;
            yield return null;
            yield return Press(witness.panel, witness.worldBound.center, 1);
            witness.RemoveFromHierarchy();
            report(arrives);
        }

        /// <summary>Clique au milieu de l'élément. Échoue si un autre le couvre.</summary>
        /// <param name="target">Élément affiché.</param>
        /// <param name="count">2 pour un double-clic.</param>
        public IEnumerator Click(VisualElement target, int count = 1)
        {
            Vector2 center = target.worldBound.center;
            VisualElement? hit = target.panel.Pick(center);
            Pilot.Check(hit == target || target.Contains(hit), $"{target} est sous le pointeur, pas {hit}");
            return Press(target.panel, center, count);
        }

        /// <param name="element">Cadre du jeu, ou élément affiché.</param>
        /// <param name="position">Dans le repère de l'élément : 1280×720 pour le cadre.</param>
        public IEnumerator ClickAt(VisualElement element, Vector2 position) =>
            Press(element.panel, element.LocalToWorld(position), 1);

        /// <summary>Un cran de molette vers le bas, au-dessus de l'élément.</summary>
        public IEnumerator ScrollDown(VisualElement target)
        {
            _pointer.position = ToScreen(target.panel, target.worldBound.center);
            InputSystem.QueueStateEvent(_mouse, _pointer);
            yield return null;
            MouseState turned = _pointer;
            turned.scroll = new Vector2(0f, -WheelNotch);
            InputSystem.QueueStateEvent(_mouse, turned);
            yield return null;
            yield return null;
        }

        public IEnumerator Tap(Key key)
        {
            Hold(key, true);
            yield return null;
            yield return null;
            Hold(key, false);
            yield return null;
            yield return null;
        }

        public void Hold(Key key, bool pressed)
        {
            _keys.Set(key, pressed);
            InputSystem.QueueStateEvent(_keyboard, _keys);
        }

        public IEnumerator Tap(GamepadButton button)
        {
            Hold(button, true);
            yield return null;
            yield return null;
            Hold(button, false);
            yield return null;
            yield return null;
        }

        /// <summary>Penche les deux sticks ; zéro les laisse revenir au centre.</summary>
        public void Tilt(Vector2 left, Vector2 right)
        {
            _buttons.leftStick = left;
            _buttons.rightStick = right;
            InputSystem.QueueStateEvent(_pad, _buttons);
        }

        private static Vector2 ToScreen(IPanel panel, Vector2 position)
        {
            Vector2 origin = RuntimePanelUtils.ScreenToPanel(panel, Vector2.zero);
            Vector2 pixel = RuntimePanelUtils.ScreenToPanel(panel, Vector2.one) - origin;
            Vector2 fromTop = (position - origin) / pixel;
            return new Vector2(fromTop.x, Screen.height - fromTop.y);
        }

        private void Hold(GamepadButton button, bool pressed)
        {
            _buttons = _buttons.WithButton(button, pressed);
            InputSystem.QueueStateEvent(_pad, _buttons);
        }

        private IEnumerator Press(IPanel panel, Vector2 position, int count)
        {
            // Le jeu compte les séries de clics en temps réel, Unity en temps du jeu.
            while (Time.realtimeSinceStartup < _lastClick + SeparateClicksSeconds
                || Time.time < _lastClickInGame + SeparateClicksSeconds)
            {
                yield return null;
            }

            _pointer.position = ToScreen(panel, position);
            InputSystem.QueueStateEvent(_mouse, _pointer);
            yield return null;

            // Une image par geste : sur une machine chargée, deux clics trop espacés n'en font plus un double.
            for (int i = 0; i < count; i++)
            {
                HoldLeftButton(true);
                yield return null;
                HoldLeftButton(false);
                yield return null;
            }

            yield return null;
            _lastClick = Time.realtimeSinceStartup;
            _lastClickInGame = Time.time;
        }

        private void HoldLeftButton(bool pressed)
        {
            _pointer = _pointer.WithButton(MouseButton.Left, pressed);
            InputSystem.QueueStateEvent(_mouse, _pointer);
        }
    }
}
