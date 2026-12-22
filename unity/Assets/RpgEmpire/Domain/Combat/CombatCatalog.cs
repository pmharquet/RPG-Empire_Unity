using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>Définitions de combat validées et converties en tuiles.</summary>
    public sealed class CombatCatalog
    {
        private readonly Dictionary<string, AttackDefinition> attacks =
            new Dictionary<string, AttackDefinition>(StringComparer.Ordinal);

        private readonly Dictionary<string, ToolDefinition> tools =
            new Dictionary<string, ToolDefinition>(StringComparer.Ordinal);

        /// <exception cref="ArgumentException">Donnée absente, incohérente ou référence inconnue.</exception>
        public CombatCatalog(WeaponsData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Require(data.PixelsPerTile > 0, "pixelsPerTile doit être positif");
            Require(IsPositive(data.ComboWindowSeconds), "comboWindowSeconds doit être positif");
            Require(data.Block != null, "block est absent");
            Require(data.Block.DefaultReductionPercent >= 0 && data.Block.DefaultReductionPercent <= 100,
                "block.defaultReductionPercent doit être entre 0 et 100");
            Require(data.Block.FrontHalfAngleDegrees > 0f && data.Block.FrontHalfAngleDegrees <= 180f,
                "block.frontHalfAngleDegrees doit être entre 0 et 180");
            Require(data.Attacks != null && data.Tools != null, "attacks ou tools est absent");
            Require(data.Sets != null && data.Sets.Count > 0, "sets est vide");

            ComboWindow = data.ComboWindowSeconds;
            DefaultBlockPercent = data.Block.DefaultReductionPercent;
            BlockHalfAngleDegrees = data.Block.FrontHalfAngleDegrees;
            foreach (var attack in data.Attacks) AddAttack(attack, data.PixelsPerTile);
            foreach (var tool in data.Tools) AddTool(tool);
            Sets = data.Sets.Select(CreateSet).ToArray();
        }

        /// <summary>Délai accordé après la fin d'un coup pour enchaîner le suivant.</summary>
        public double ComboWindow { get; }

        /// <summary>Réduction de face sans bouclier équipé dans l'inventaire.</summary>
        public int DefaultBlockPercent { get; }

        public float BlockHalfAngleDegrees { get; }
        public IReadOnlyCollection<AttackDefinition> Attacks => attacks.Values;
        public IReadOnlyCollection<ToolDefinition> Tools => tools.Values;

        /// <summary>Sets dans l'ordre des touches 1, 2, 3 ; le premier est équipé par défaut.</summary>
        public IReadOnlyList<WeaponSet> Sets { get; }

        public AttackDefinition GetAttack(string id) => Find(attacks, id, "attaque");
        public ToolDefinition GetTool(string id) => Find(tools, id, "outil");

        private void AddAttack(AttackData data, int pixelsPerTile)
        {
            Require(!string.IsNullOrEmpty(data?.Id), "attaque sans id");
            var id = data.Id;
            Require(!attacks.ContainsKey(id), $"attaque {id} en double");
            Require(data.Kind != AttackKind.None, $"attaque {id} : kind est absent");
            Require(IsPositive(data.DurationSeconds), $"attaque {id} : durationSeconds doit être positif");
            Require(data.CooldownSeconds >= 0d, $"attaque {id} : cooldownSeconds est négatif");
            Require(data.Damage >= 0, $"attaque {id} : damage est négatif");
            Require(data.HitboxPixels != null && data.HitboxPixels.Width >= 0f && data.HitboxPixels.Height >= 0f,
                $"attaque {id} : hitboxPixels est absent ou négatif");
            Require(data.Kind == AttackKind.Projectile == (data.Projectile != null),
                $"attaque {id} : projectile est réservé au type projectile, et y est obligatoire");

            attacks.Add(id, new AttackDefinition(id, data.Name, data.Kind, data.DurationSeconds, data.Damage,
                data.CooldownSeconds, data.HitboxPixels.Width / pixelsPerTile,
                data.HitboxPixels.Height / pixelsPerTile, CreateProjectile(data)));
        }

        private static ProjectileDefinition? CreateProjectile(AttackData attack)
        {
            var data = attack.Projectile;
            if (data == null) return null;
            Require(data.Damage >= 0, $"attaque {attack.Id} : projectile.damage est négatif");
            Require(data.RangeTiles > 0f && data.SpeedTilesPerSecond > 0f && data.RadiusTiles > 0f,
                $"attaque {attack.Id} : portée, vitesse et rayon du projectile doivent être positifs");
            var frames = data.FrameDurationsSeconds;
            Require(frames != null && data.ReleaseFrame >= 0 && data.ReleaseFrame < frames.Count,
                $"attaque {attack.Id} : releaseFrame est hors de l'animation");
            Require(frames.All(IsPositive) && Math.Abs(frames.Sum() - attack.DurationSeconds) < 1e-6,
                $"attaque {attack.Id} : la somme des frames diffère de durationSeconds");
            return new ProjectileDefinition(data.Damage, data.RangeTiles, data.SpeedTilesPerSecond,
                data.RadiusTiles, frames.Take(data.ReleaseFrame).Sum());
        }

        private void AddTool(ToolData data)
        {
            Require(!string.IsNullOrEmpty(data?.Id), "outil sans id");
            Require(!tools.ContainsKey(data.Id), $"outil {data.Id} en double");
            Require(data.Style != WeaponStyle.None, $"outil {data.Id} : style est absent");
            Require(data.Attacks != null, $"outil {data.Id} : attacks est absent");
            tools.Add(data.Id,
                new ToolDefinition(data.Id, data.Name, data.Style, data.Attacks.Select(GetAttack).ToArray()));
        }

        private WeaponSet CreateSet(WeaponSetData data)
        {
            Require(data?.Primary != null, "set sans outil principal");
            return new WeaponSet(GetTool(data.Primary), data.Secondary == null ? null : GetTool(data.Secondary));
        }

        private static T Find<T>(Dictionary<string, T> source, string? id, string label)
            where T : class
        {
            if (id != null && source.TryGetValue(id, out var found)) return found;
            throw new ArgumentException($"{label} inconnu(e) : {id ?? "null"}", nameof(id));
        }

        private static bool IsPositive(double value) => value > 0d && !double.IsInfinity(value);

        private static void Require([DoesNotReturnIf(false)] bool condition, string message)
        {
            if (!condition) throw new ArgumentException($"Définitions de combat invalides : {message}.");
        }
    }
}
