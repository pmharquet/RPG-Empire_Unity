using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Côté d'où vient un coup, pour le joueur.</summary>
    public enum HitSide
    {
        Front,
        Side,
        Back
    }

    /// <summary>
    /// Un gobelin seul, le même du début à la fin, et chaque coup qu'il porte. Le joueur ne le frappe jamais. Il frappe
    /// toutes les 2 s : un coup reçu donne l'instant du suivant, donc celui où lever le bouclier.
    /// </summary>
    internal sealed class GoblinDuel
    {
        public const string Block = "ONE_DODGE";

        private const float GoblinCooldown = 2f;

        // Le blocage tient 0,3 s : levé 1/6 s avant le coup, il garde autant de marge avant qu'après.
        private const float GuardLead = 1f / 6f;
        private const float HitTimeout = 10f;
        private const int MaxTries = 4;

        // De quoi encaisser les coups témoins et plusieurs essais au bouclier.
        private const int SafeHealth = 70;
        private const float CrowdRadius = 4f;

        // Le son part dans l'image de l'événement ; il se constate au plus tard à la suivante.
        private const int SoundFrames = 2;

        private readonly Pilot _pilot;
        private readonly IPlayerWitness _witness;
        private readonly List<Hit> _hits = new List<Hit>();
        private readonly List<(int Frame, string Clip)> _sounds = new List<(int Frame, string Clip)>();
        private int _goblin = -1;
        private int _health;
        private int _guardFrame;
        private bool _wasGuarding;

        public GoblinDuel(Pilot pilot, IPlayerWitness witness)
        {
            _pilot = pilot;
            _witness = witness;
        }

        /// <summary>Dernier coup reçu.</summary>
        public Hit Last => _hits.Count > 0 ? _hits[_hits.Count - 1] : throw new JourneyFailure("Aucun coup reçu");

        /// <summary>Isole un gobelin, reprend des forces et le laisse venir.</summary>
        public IEnumerator Begin()
        {
            yield return _pilot.IsolateOne("goblin", index => _goblin = index);
            if (_pilot.View.Player.Health < SafeHealth)
            {
                yield return _pilot.Eat();
            }

            // Isolé à la lance, mais seul le premier set a un bouclier.
            yield return _pilot.SelectWeapon(1);

            // Manger pendant la mesure la fausserait.
            _pilot.HealBelow = 0;
            _health = _pilot.View.Player.Health;
            Pilot.Check(_health >= SafeHealth, $"au moins {SafeHealth} PV avant la mesure, pas {_health}");
            _pilot.FrameEnded += Watch;
            yield return _pilot.Provoke(_goblin);
        }

        /// <summary>Reçoit un coup sans se défendre.</summary>
        public IEnumerator TakeHit()
        {
            int before = _hits.Count;
            yield return _pilot.WaitUntil("coup du gobelin", () => _hits.Count > before, HitTimeout);
            CheckIsFromGoblin(Last);
        }

        /// <summary>
        /// Se tourne, lève le bouclier juste avant le coup attendu et le reçoit. Un coup arrivé hors du blocage ne
        /// mesure rien : l'essai est refait. Demande un coup déjà reçu.
        /// </summary>
        public IEnumerator TakeHitWithShield(HitSide side)
        {
            for (int i = 0; i < MaxTries; i++)
            {
                yield return _pilot.LineUpWith(_goblin);
                LookDirection look = LookFrom(_pilot.SideOf(_goblin), side);
                if (_pilot.View.Player.Facing != look)
                {
                    yield return _pilot.Face(look);
                }

                int before = _hits.Count;
                float raise = Last.Seconds + GoblinCooldown - GuardLead;
                yield return _pilot.WaitUntil(
                    "instant de lever le bouclier",
                    () => _witness.Seconds >= raise || _hits.Count > before,
                    HitTimeout);
                if (_hits.Count == before)
                {
                    yield return _pilot.Tap(PhysicalKey.MouseRight);
                    yield return _pilot.WaitUntil("coup sur le bouclier", () => _hits.Count > before, HitTimeout);
                }

                CheckIsFromGoblin(Last);
                if (Last.IsGuarded)
                {
                    yield break;
                }

                _pilot.Note("coup reçu hors du blocage, nouvel essai");
            }

            throw new JourneyFailure($"Aucun coup reçu bouclier levé en {MaxTries} essais");
        }

        /// <summary>Vrai si ce clip a commencé à cette image ou juste après.</summary>
        public bool Heard(string clip, int frame) => _sounds.Any(
            sound => sound.Clip == clip && sound.Frame >= frame && sound.Frame <= frame + SoundFrames);

        /// <summary>Sons entendus autour d'une image, pour expliquer un échec.</summary>
        public string SoundsAround(int frame)
        {
            string[] heard = _sounds
                .Where(sound => Math.Abs(sound.Frame - frame) <= Pilot.FramesPerSecond)
                .Select(sound => $"{sound.Clip} à {sound.Frame - frame:+0;-0;0} image(s)")
                .ToArray();
            return heard.Length > 0 ? string.Join(", ", heard) : "aucun son : la machine a-t-elle une sortie audio ?";
        }

        private static LookDirection LookFrom(LookDirection goblin, HitSide side)
        {
            switch (side)
            {
                case HitSide.Front:
                    return goblin;
                case HitSide.Back:
                    switch (goblin)
                    {
                        case LookDirection.Up: return LookDirection.Down;
                        case LookDirection.Down: return LookDirection.Up;
                        case LookDirection.Left: return LookDirection.Right;
                        default: return LookDirection.Left;
                    }

                default:
                    return goblin == LookDirection.Up || goblin == LookDirection.Down
                        ? LookDirection.Left
                        : LookDirection.Down;
            }
        }

        private static void CheckIsFromGoblin(Hit hit)
        {
            Pilot.CheckEqual(1, hit.Attackers, $"monstres hostiles à moins de {CrowdRadius} tuiles du joueur touché");
        }

        private void Watch()
        {
            if (!_pilot.View.HasGame)
            {
                return;
            }

            foreach (string clip in _witness.TakeStartedSounds())
            {
                _sounds.Add((_pilot.Frame, clip));
            }

            PlayerView player = _pilot.View.Player;
            bool isGuarding = player.AttackId == Block;
            if (isGuarding && !_wasGuarding)
            {
                _guardFrame = _pilot.Frame;
            }

            if (player.Health < _health)
            {
                IReadOnlyList<MonsterView> monsters = _pilot.View.Monsters;
                _hits.Add(new Hit
                {
                    Frame = _pilot.Frame,
                    Seconds = _witness.Seconds,
                    Lost = _health - player.Health,

                    // Levé à l'image d'avant et encore à celle-ci : la recharge interdit que ce soit un autre blocage.
                    IsGuarded = isGuarding && _wasGuarding,
                    GuardFrame = _guardFrame,
                    Facing = player.Facing,
                    Player = new MapPosition((float)player.Box.Center.X, (float)player.Box.Center.L),
                    Goblin = monsters[_goblin].Center,
                    Attackers = monsters.Count(monster => monster.IsAlive && monster.IsHostile
                        && monster.Center.DistanceTo(player.Position) < CrowdRadius),
                    Clip = _witness.Clip,
                    ShownDirection = _witness.Direction
                });
            }

            _health = player.Health;
            _wasGuarding = isGuarding;
        }

        /// <summary>Un coup reçu, relevé à la fin de l'image où les PV baissent.</summary>
        internal sealed class Hit
        {
            public int Frame { get; set; }

            public float Seconds { get; set; }

            public int Lost { get; set; }

            /// <summary>Vrai si le bouclier était levé quand le coup a porté.</summary>
            public bool IsGuarded { get; set; }

            /// <summary>Image où le bouclier s'est levé la dernière fois.</summary>
            public int GuardFrame { get; set; }

            public LookDirection Facing { get; set; }

            /// <summary>Centre de la hitbox du joueur, d'où se mesure l'arc du bouclier.</summary>
            public MapPosition Player { get; set; }

            public MapPosition Goblin { get; set; }

            public int Attackers { get; set; }

            public string Clip { get; set; } = string.Empty;

            public LookDirection ShownDirection { get; set; }
        }
    }
}
