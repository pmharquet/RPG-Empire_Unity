using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using UnityEngine;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Tout le son du jeu, pour la composition : <see cref="Initialize"/> au démarrage, <see cref="Tick"/> à chaque
    /// image. Une nouvelle partie se reconnaît à ses objets, sans autre appel.
    /// </summary>
    public sealed class AudioRoot : MonoBehaviour
    {
        private AudioService? _service;
        private GameSounds? _sounds;
        private IGameFlow? _flow;

        /// <summary>Pour l'intro et les réglages de volume.</summary>
        public IAudioService Service => _service != null ? _service : throw NotInitialized();

        /// <summary>À appeler une fois, avant de créer l'interface et le monde.</summary>
        /// <param name="table">Data/audio.json.</param>
        /// <param name="clips">Content/Audio/AudioClips.asset.</param>
        /// <param name="combat">Dit de quel côté un blocage pare.</param>
        /// <param name="flow">Phase du jeu : coupe ou suspend les sons hors partie et en pause.</param>
        /// <param name="listener">Celui de la scène : le limiteur de volume se pose à côté.</param>
        public void Initialize(
            TextAsset table, AudioClipCatalog clips, CombatCatalog combat, IGameFlow flow, AudioListener listener)
        {
            if (_service != null)
            {
                throw new InvalidOperationException("Son déjà initialisé.");
            }

            if (table == null || clips == null || listener == null)
            {
                throw new ArgumentException("Table, sons ou AudioListener non référencés dans la composition.");
            }

            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _service = gameObject.AddComponent<AudioService>();
            _service.Initialize(AudioTableReader.Read(table.text), new SeededRandom(Environment.TickCount), clips.Find);
            _sounds = new GameSounds(_service, combat.BlockHalfAngleDegrees);
            listener.gameObject.AddComponent<MixLimiter>();
        }

        /// <summary>
        /// À appeler à chaque image, pause et menus compris, après le joueur, les monstres et la partie.
        /// Hors partie, passer null partout.
        /// </summary>
        public void Tick(PlayerSimulation? player, GameSession? session, MonsterSimulation? monsters)
        {
            if (_sounds == null || _flow == null)
            {
                throw NotInitialized();
            }

            _sounds.Follow(player, session, monsters);
            _sounds.World = GameSounds.WorldOf(_flow);
            _sounds.Tick();
        }

        /// <summary>À donner à <see cref="PlayerMonsterTarget"/> à la place de <see cref="GameSession.DamagePlayer"/>.</summary>
        public Func<int, TileVector, int> HitsOn(GameSession session)
        {
            GameSounds sounds = _sounds ?? throw NotInitialized();
            return (damage, attackerCenter) => sounds.DamagePlayer(session, damage, attackerCenter);
        }

        private void OnDestroy() => _sounds?.Dispose();

        private static InvalidOperationException NotInitialized() =>
            new InvalidOperationException("Appeler AudioRoot.Initialize d'abord.");
    }
}
