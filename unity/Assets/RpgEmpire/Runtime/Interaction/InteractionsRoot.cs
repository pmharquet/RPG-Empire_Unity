#nullable enable

using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Npc;
using RpgEmpire.Runtime.Player;
using UnityEngine;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>
    /// Toutes les interactions du monde : crée les PNJ, les herbes, l'invite F et l'exclamation du tableau, et les
    /// relie à la touche F. La boutique s'ouvre en parlant au marchand.
    /// </summary>
    public sealed class InteractionsRoot : MonoBehaviour
    {
        private InteractionDriver _driver = null!;
        private InteractionController _controller = null!;

        /// <summary>Cibles de la touche F, pour l'affichage de debug.</summary>
        public IReadOnlyList<InteractionTarget> Targets { get; private set; } = null!;

        /// <summary>Cible qui porte l'invite F, ou null.</summary>
        public InteractionTarget? Current => _controller.Current;

        /// <summary>Crée les interactions sous cet objet ; elles disparaissent avec lui.</summary>
        /// <param name="npcs">PNJ présents, un sprite du même identifiant pour chacun.</param>
        /// <param name="herbs">La même instance que la sauvegarde.</param>
        /// <param name="items">Reçoit les herbes cueillies.</param>
        /// <param name="shadow">Matériau RpgEmpire/GroundShadow, le même pour tous les personnages.</param>
        /// <param name="promptFont">Police de l'invite, pour toute autre touche que F.</param>
        /// <param name="playerFeet">Position courante du joueur.</param>
        public static InteractionsRoot Create(
            Transform parent,
            IReadOnlyList<NpcDefinition> npcs,
            DialogueCatalog dialogues,
            HerbPatches herbs,
            IItemStore items,
            CharacterSpriteLibrary sprites,
            Material shadow,
            Font promptFont,
            IGroundHeight ground,
            IPlayerInput input,
            Func<MapPosition> playerFeet,
            IConversationView view,
            IInteractionOutcomes outcomes)
        {
            InteractionsRoot root = AddChild<InteractionsRoot>(parent, "Interactions");
            Transform group = root.transform;
            foreach (NpcDefinition npc in npcs)
            {
                AddChild<NpcView>(group, npc.Id).Initialize(
                    npc, sprites.Get(npc.Id), shadow, ground.HeightAt(new MapPosition(npc.X, npc.Y)));
            }

            CharacterSpriteAsset herbSprite = sprites.Get(WorldSpriteIds.HealingHerb);
            foreach (HerbSpot spot in herbs.Spots)
            {
                AddChild<HerbView>(group, spot.Id).Initialize(herbs, spot, herbSprite, ground.HeightAt(spot.Position));
            }

            root.Targets = InteractionPlaces.CreateTargets(npcs, herbs);
            root._controller = new InteractionController(new InteractionSelector(root.Targets));
            InteractionPrompt prompt = AddChild<InteractionPrompt>(group, "Prompt");
            prompt.Initialize(sprites.Get(WorldSpriteIds.KeyF), promptFont);
            root._driver = root.gameObject.AddComponent<InteractionDriver>();
            root._driver.Initialize(
                input,
                root._controller,
                new InteractionRouter(npcs, dialogues, herbs, items, view, outcomes),
                herbs,
                playerFeet,
                prompt,
                AddOverhead(group, "QuestBoardMarker", sprites.Get(WorldSpriteIds.Exclamation)));
            return root;
        }

        /// <summary>
        /// À appeler à chaque image, même quand un écran arrête le monde : c'est cet appel qui cache alors l'invite.
        /// La touche F et la repousse des herbes s'arrêtent d'elles-mêmes hors du mode Jeu.
        /// </summary>
        public void Tick(float deltaSeconds) => _driver.Tick(deltaSeconds);

        private static OverheadSprite AddOverhead(Transform parent, string name, CharacterSpriteAsset sprite)
        {
            OverheadSprite overhead = AddChild<OverheadSprite>(parent, name);
            overhead.Initialize(sprite);
            return overhead;
        }

        private static T AddChild<T>(Transform parent, string name)
            where T : MonoBehaviour
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<T>();
        }
    }
}
