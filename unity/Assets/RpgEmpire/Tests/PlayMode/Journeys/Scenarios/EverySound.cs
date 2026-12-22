using System;
using System.Collections;
using System.Collections.Generic;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Tous les sons du jeu, de l'intro à la forge. <see cref="SoundWatch"/> vérifie chaque départ pendant tout le
    /// parcours ; les étapes ci-dessous provoquent chaque son, les pauses et les coupures.
    /// </summary>
    public static class EverySound
    {
        private const int Sword = 1;
        private const int Halberd = 2;

        private const float IntroDelay = 0.1f;
        private const float GoblinCooldown = 2f;
        private const float ForgeMaxPause = 1.2f;

        // Le blocage dure 0,3 s : commencé là, il couvre l'instant du coup suivant.
        private const float BlockLead = 0.15f;
        private const int MaxParryAttempts = 6;

        private static readonly MapPosition Fire = new MapPosition(161.5f, 55.5f);
        private static readonly MapPosition NextFire = new MapPosition(157.5f, 45.5f);
        private static readonly MapPosition Forge = new MapPosition(26.5f, 38.5f);

        public static IEnumerator Run(Pilot pilot, ISoundView sounds)
        {
            Pilot.Check(sounds.HasListener, "une seule oreille active dans la scène");
            Pilot.Check(sounds.IsFullVolume, "réglages de volume au maximum, comme au premier lancement");
            var watch = new SoundWatch(pilot, sounds);
            yield return HearIntro(pilot, sounds, watch);
            yield return Opening.StartNewGame(pilot);
            watch.CheckSilence("au Port, loin de tout feu");

            yield return SwingEveryWeapon(pilot, watch);
            yield return ShootAndPause(pilot, watch);
            yield return StandByAFire(pilot, sounds, watch);
            yield return FightGoblins(pilot, sounds, watch);
            yield return Die(pilot, watch);
            yield return StandByTheForge(pilot, sounds, watch);

            foreach (SoundCue cue in SoundCue.All)
            {
                Pilot.Check(watch.Heard(cue) > 0, $"son entendu pendant le parcours : {cue}");
            }

            Pilot.CheckEqual(1, watch.Heard(SoundCue.Intro), "départs du son de l'intro");
        }

        private static IEnumerator HearIntro(Pilot pilot, ISoundView sounds, SoundWatch watch)
        {
            pilot.Note("intro");
            yield return pilot.WaitUntil("son de l'intro", () => watch.Heard(SoundCue.Intro) == 1, 10f);
            SoundSource start = Only(watch, SoundCue.Intro);
            float startedAt = sounds.Now;
            yield return pilot.Wait(1f);

            // Sans sortie audio, une source peut se dire en lecture sans avancer.
            SoundSource now = Only(watch, SoundCue.Intro);
            CheckNear(sounds.Now - startedAt, now.Position - start.Position, 0.15f, "avancée du son de l'intro, en s");
            CheckNear(IntroDelay, sounds.VideoSeconds - now.Position, 0.25f, "avance de la vidéo sur son son, en s");

            yield return pilot.Tap(pilot.Controls.SkipIntro);
            yield return pilot.WaitForScreen(ScreenKind.MainMenu, 2f);
            yield return pilot.Wait(0.2f);
            watch.CheckSilence("une fois l'intro passée");
        }

        private static IEnumerator SwingEveryWeapon(Pilot pilot, SoundWatch watch)
        {
            pilot.Note("trois clics rapides à l'épée : deux coups");
            for (int i = 0; i < 3; i++)
            {
                yield return pilot.Tap(PhysicalKey.MouseLeft);
            }

            yield return pilot.Wait(1.5f);
            CheckHeard(watch, SoundCue.FirstSlash, 1);
            CheckHeard(watch, SoundCue.SecondSlash, 1);

            pilot.Note("deux blocages, le second pendant la recharge");
            yield return pilot.Tap(PhysicalKey.MouseRight);
            yield return pilot.Wait(0.3f);
            yield return pilot.Tap(PhysicalKey.MouseRight);
            yield return pilot.Wait(1f);
            CheckHeard(watch, SoundCue.Block, 1);

            pilot.Note("hallebarde");
            yield return pilot.SelectWeapon(Halberd);
            yield return pilot.Tap(PhysicalKey.MouseLeft);
            yield return pilot.Wait(1f);
            CheckHeard(watch, SoundCue.Polearm, 1);
        }

        private static IEnumerator ShootAndPause(Pilot pilot, SoundWatch watch)
        {
            pilot.Note("arc, avec une pause pendant le tir");
            yield return pilot.SelectWeapon(Pilot.Bow);
            yield return pilot.Tap(PhysicalKey.MouseLeft);
            yield return pilot.Wait(0.2f);
            yield return CheckPause(pilot, watch, SoundCue.Bow);
            yield return pilot.Wait(2.5f);
            CheckHeard(watch, SoundCue.Bow, 1);
            watch.CheckSilence("après le tir");

            pilot.Note("arc, tir interrompu par un changement d'arme");
            yield return pilot.Tap(PhysicalKey.MouseLeft);
            yield return pilot.Wait(0.2f);
            SoundSource shot = Only(watch, SoundCue.Bow);
            Pilot.Check(shot.Length - shot.Position > 0.4f, "le son du tir est loin de sa fin quand l'arme change");
            yield return pilot.SelectWeapon(Sword);
            yield return pilot.Wait(0.1f);
            CheckHeard(watch, SoundCue.Bow, 2);
            watch.CheckSilence("après un tir interrompu");
        }

        private static IEnumerator StandByAFire(Pilot pilot, ISoundView sounds, SoundWatch watch)
        {
            yield return pilot.WalkUntil(
                "un feu", position => position.DistanceTo(Fire) <= 4f && position.DistanceTo(NextFire) > 8.3f, Fire);
            yield return pilot.Wait(0.5f);
            Pilot.Check(Only(watch, SoundCue.Fire).Loops, "le feu brûle en boucle");
            CheckVolume(pilot, watch, SoundCue.Fire, Fire);

            pilot.Note("le feu continue derrière l'inventaire");
            yield return pilot.OpenInventory();
            SoundSource before = Only(watch, SoundCue.Fire);
            float openedAt = sounds.Now;
            yield return pilot.Wait(0.5f);
            SoundSource after = Only(watch, SoundCue.Fire);
            float advance = (after.Position - before.Position + after.Length) % after.Length;
            CheckNear(sounds.Now - openedAt, advance, 0.15f, "avancée du feu derrière l'inventaire, en s");
            yield return pilot.CloseWith(PhysicalKey.E);

            yield return CheckPause(pilot, watch, SoundCue.Fire);
            CheckHeard(watch, SoundCue.Fire, 1);

            yield return pilot.WalkTo("le Port, hors de portée des feux", Opening.Port, 1f);
            yield return pilot.Wait(0.2f);
            Pilot.CheckEqual(0, watch.Playing(SoundCue.Fire).Count, "feux entendus au Port");
        }

        private static IEnumerator FightGoblins(Pilot pilot, ISoundView sounds, SoundWatch watch)
        {
            int target = FindGoblin(pilot);
            yield return pilot.WalkTo("un gobelin à tuer de loin", pilot.View.Monsters[target].Center, 7f);
            yield return pilot.Defeat(target, Pilot.Bow);
            Pilot.Check(watch.FarthestMonster > 3f, "un monstre touché d'assez loin pour s'entendre moins fort");

            int opponent = FindGoblin(pilot);
            yield return pilot.WalkTo("un gobelin à parer", pilot.View.Monsters[opponent].Center, 7f);
            yield return pilot.SelectWeapon(Sword);
            yield return pilot.GetInReach(opponent);
            yield return ParryOnce(pilot, sounds, watch, opponent);
            yield return pilot.Defeat(opponent, Sword);

            Pilot.CheckEqual(0, pilot.Deaths, "morts pendant les deux combats");
            Pilot.Check(!pilot.View.Monsters[opponent].IsAlive, "gobelin tué à l'épée");
        }

        /// <summary>Encaisse un coup pour en connaître l'instant, puis bloque de face celui qui suit.</summary>
        private static IEnumerator ParryOnce(Pilot pilot, ISoundView sounds, SoundWatch watch, int goblin)
        {
            pilot.Note("pare un coup de face");
            float before = watch.LastStrike;
            yield return pilot.WaitUntil("premier coup du gobelin", () => watch.LastStrike > before, 10f);
            for (int attempt = 0; watch.Heard(SoundCue.Parry) == 0; attempt++)
            {
                Pilot.Check(attempt < MaxParryAttempts, $"un coup paré en {MaxParryAttempts} essais");
                LookDirection side = SideOf(pilot.View.Player.Position, pilot.View.Monsters[goblin].Center);
                if (pilot.View.Player.Facing != side)
                {
                    yield return pilot.Face(side);
                }

                float struck = watch.LastStrike;
                yield return pilot.WaitUntil(
                    "instant du blocage", () => sounds.Now - struck >= GoblinCooldown - BlockLead, 3f);
                yield return pilot.Tap(PhysicalKey.MouseRight);
                yield return pilot.WaitUntil("coup suivant du gobelin", () => watch.LastStrike > struck, 10f);
            }
        }

        private static IEnumerator Die(Pilot pilot, SoundWatch watch)
        {
            int healBelow = pilot.HealBelow;
            pilot.HealBelow = 0;
            int killer = FindGoblin(pilot);
            yield return pilot.WalkTo("le gobelin qui gagnera", pilot.View.Monsters[killer].Center, 3f);
            yield return pilot.WaitUntil("mort du joueur", () => pilot.Deaths > 0, 60f);
            yield return null;
            Pilot.CheckEqual(pilot.Deaths, watch.Heard(SoundCue.PlayerDeath), "départs du son de la mort");
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            pilot.HealBelow = healBelow;
        }

        private static IEnumerator StandByTheForge(Pilot pilot, ISoundView sounds, SoundWatch watch)
        {
            yield return pilot.WalkTo("la forge", Forge, 5f);
            int heard = watch.Heard(SoundCue.Forge);
            yield return pilot.WaitUntil("coups de marteau", () => watch.Heard(SoundCue.Forge) == heard + 1);
            SoundSource first = Only(watch, SoundCue.Forge);
            float startedAt = sounds.Now;
            CheckVolume(pilot, watch, SoundCue.Forge, Forge);

            yield return pilot.WaitUntil("coups de marteau suivants", () => watch.Heard(SoundCue.Forge) == heard + 2);
            float pause = sounds.Now - startedAt - (first.Length / first.Pitch);
            Pilot.Check(pause > -0.1f && pause < ForgeMaxPause + 0.1f, $"0 à 1,2 s entre deux séries, pas {pause:0.00} s");
            Only(watch, SoundCue.Forge);
        }

        /// <summary>La pause suspend ce son, qui reprend ensuite où il en était, sans repartir.</summary>
        private static IEnumerator CheckPause(Pilot pilot, SoundWatch watch, SoundCue cue)
        {
            pilot.Note($"pause pendant : {cue}");
            int starts = watch.Heard(cue);
            Only(watch, cue);
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            watch.CheckSilence("en pause");
            float suspended = watch.LastPosition(cue);
            yield return pilot.Wait(1f);
            watch.CheckSilence("après une seconde de pause");

            // La touche reste enfoncée : la position se lit à l'image même de la reprise.
            pilot.Hold(PhysicalKey.Escape, true);
            yield return pilot.WaitUntil($"reprise : {cue}", () => watch.Playing(cue).Count > 0, 1f);
            CheckNear(suspended, Only(watch, cue).Position, 0.1f, $"reprise de {cue}, en s");
            yield return pilot.Wait(0.05f);
            pilot.Hold(PhysicalKey.Escape, false);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            CheckHeard(watch, cue, starts);
        }

        /// <summary>Le plus proche gobelin isolé, ou à défaut le plus proche.</summary>
        private static int FindGoblin(Pilot pilot)
        {
            int goblin = pilot.FindNearest(monster => monster.Type == "goblin" && pilot.IsAlone(monster));
            goblin = goblin >= 0 ? goblin : pilot.FindNearest(monster => monster.Type == "goblin");
            Pilot.Check(goblin >= 0, "il reste un gobelin");
            return goblin;
        }

        private static LookDirection SideOf(MapPosition player, MapPosition monster)
        {
            float dx = monster.X - player.X;
            float dy = monster.Row - player.Row;
            if (Math.Abs(dx) > Math.Abs(dy))
            {
                return dx > 0f ? LookDirection.Right : LookDirection.Left;
            }

            return dy > 0f ? LookDirection.Up : LookDirection.Down;
        }

        private static SoundSource Only(SoundWatch watch, SoundCue cue)
        {
            IReadOnlyList<SoundSource> playing = watch.Playing(cue);
            Pilot.CheckEqual(1, playing.Count, $"sources qui jouent en même temps : {cue}");
            return playing[0];
        }

        private static void CheckVolume(Pilot pilot, SoundWatch watch, SoundCue cue, MapPosition place)
        {
            float distance = place.DistanceTo(pilot.View.Player.Position);
            CheckNear(
                cue.VolumeAt(distance), Only(watch, cue).Volume, 0.02f,
                $"volume de {cue} à {distance:0.0} tuiles");
        }

        private static void CheckHeard(SoundWatch watch, SoundCue cue, int expected) =>
            Pilot.CheckEqual(expected, watch.Heard(cue), $"départs de {cue}");

        private static void CheckNear(float expected, float actual, float tolerance, string subject) =>
            Pilot.Check(
                Math.Abs(expected - actual) <= tolerance,
                $"{subject} : {expected:0.00} à {tolerance:0.00} près, pas {actual:0.00}");
    }
}
