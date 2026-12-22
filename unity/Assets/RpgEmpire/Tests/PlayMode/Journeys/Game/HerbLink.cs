using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Lit ce qui est dessiné, pas l'état des herbes : le sprite, l'invite et les étiquettes. Ne garde aucun objet de la
    /// partie, comme <see cref="GameLink"/>.
    /// </summary>
    internal sealed class HerbLink : IHerbWatch
    {
        private readonly GameBootstrap _game;
        private readonly VisualElement _notifications;

        private HerbLink(GameBootstrap game)
        {
            _game = game;
            _notifications = Object.FindAnyObjectByType<GameScreen>().Frame.Q("notifications");
        }

        public IReadOnlyList<PlaceView> Spots => Interactions.Targets
            .Where(target => target.Kind == InteractionKind.Herb)
            .Select(target => new PlaceView(target.Id, target.Id, target.Position, false))
            .ToArray();

        public string PromptedSpot
        {
            get
            {
                bool isShown = Interactions.transform.Find("Prompt").GetComponent<Renderer>().enabled;
                InteractionTarget? current = Interactions.Current;
                return isShown && current?.Kind == InteractionKind.Herb ? current.Id : string.Empty;
            }
        }

        public IReadOnlyList<string> Labels => _notifications
            .Query<Label>(className: "rpg-toast__text")
            .Where(label => !label.parent.ClassListContains("rpg-hidden"))
            .ToList()
            .Select(label => label.text)
            .ToArray();

        private InteractionsRoot Interactions =>
            (_game.World ?? throw new JourneyFailure("aucun monde en cours")).Interactions;

        /// <summary>À appeler quand <see cref="GameBootstrap.IsReady"/> est déjà vrai.</summary>
        public static HerbLink Find() => new HerbLink(Object.FindAnyObjectByType<GameBootstrap>());

        public bool LooksGrown(string spotId)
        {
            var sprite = Interactions.transform.Find(spotId).GetComponent<CharacterSpriteRenderer>();
            return sprite.Animator.Clip.Id == ClipIds.Idle;
        }
    }
}
