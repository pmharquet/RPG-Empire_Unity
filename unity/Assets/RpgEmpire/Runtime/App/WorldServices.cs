using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Runtime.App
{
    /// <summary>Ce que le monde utilise sans le créer : entrées, hasard, herbes et liaisons avec l'interface.</summary>
    public sealed class WorldServices
    {
        /// <param name="random">Hasard des monstres.</param>
        /// <param name="herbs">La même instance que la sauvegarde.</param>
        /// <param name="conversations">Affiche les dialogues.</param>
        /// <param name="outcomes">Applique l'issue des interactions.</param>
        /// <param name="damagePlayer">
        /// Reçoit les coups des monstres : <c>GameSession.DamagePlayer</c>, ou ce qui l'enveloppe pour jouer un son.
        /// </param>
        public WorldServices(
            IPlayerInput input,
            IRandom random,
            HerbPatches herbs,
            IConversationView conversations,
            IInteractionOutcomes outcomes,
            Func<int, TileVector, int> damagePlayer)
        {
            Input = input ?? throw new ArgumentNullException(nameof(input));
            Random = random ?? throw new ArgumentNullException(nameof(random));
            Herbs = herbs ?? throw new ArgumentNullException(nameof(herbs));
            Conversations = conversations ?? throw new ArgumentNullException(nameof(conversations));
            Outcomes = outcomes ?? throw new ArgumentNullException(nameof(outcomes));
            DamagePlayer = damagePlayer ?? throw new ArgumentNullException(nameof(damagePlayer));
        }

        public IPlayerInput Input { get; }

        public IRandom Random { get; }

        public HerbPatches Herbs { get; }

        public IConversationView Conversations { get; }

        public IInteractionOutcomes Outcomes { get; }

        public Func<int, TileVector, int> DamagePlayer { get; }
    }
}
