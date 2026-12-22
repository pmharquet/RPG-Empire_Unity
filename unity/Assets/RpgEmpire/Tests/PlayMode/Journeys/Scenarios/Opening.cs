using System;
using System.Collections;
using System.Linq;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Intro, menu, nom, premiers pas. Les autres parcours commencent par <see cref="StartNewGame"/>.</summary>
    public static class Opening
    {
        // Toutes les touches de jeu y passent : BUG-01 les faisait agir derrière le menu.
        private const string Name = "Wade Fox 123 geq";

        public static readonly MapPosition Port = MapPosition.FromPixels(8300f, 2530f);

        public static IEnumerator Run(Pilot pilot)
        {
            Pilot.CheckEqual(ScreenKind.Intro, pilot.View.Screen, "premier écran");
            yield return Fidget(pilot);
            yield return ReachMenu(pilot);
            yield return Fidget(pilot);
            Pilot.CheckEqual(ScreenKind.MainMenu, pilot.View.Screen, "écran après des touches de jeu au menu");

            yield return pilot.ChooseOption("Nouvelle Partie");
            yield return pilot.WaitUntil("champ de nom", () => pilot.View.IsEnteringName, 2f);
            yield return pilot.Type(Name);
            yield return pilot.Tap(PhysicalKey.Enter);
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            CheckUntouchedGame(pilot.View, Name);

            foreach (LookDirection direction in new[]
            {
                LookDirection.Left, LookDirection.Right, LookDirection.Up, LookDirection.Down
            })
            {
                yield return Step(pilot, direction);
            }
        }

        /// <summary>Passe l'intro et le menu, puis attend le début de la partie.</summary>
        /// <param name="pilot">Joueur automatique.</param>
        /// <param name="name">Nom à saisir ; null pour valider sans clavier celui que le jeu propose.</param>
        public static IEnumerator StartNewGame(Pilot pilot, string? name = "Pilote")
        {
            yield return ReachMenu(pilot);
            yield return pilot.ChooseOption("Nouvelle Partie");
            yield return pilot.WaitUntil("champ de nom", () => pilot.View.IsEnteringName, 2f);
            yield return pilot.Type(name ?? string.Empty);
            yield return pilot.Tap(pilot.Controls.Confirm);
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            Pilot.Check(pilot.View.Player.Name.Length > 0, "le joueur a un nom");
            CheckUntouchedGame(pilot.View, name ?? pilot.View.Player.Name);
        }

        /// <summary>BUG-01 et BUG-11 : au premier instant, la partie est exactement celle de départ.</summary>
        public static void CheckUntouchedGame(IGameView view, string name)
        {
            Pilot.CheckEqual(name, view.Player.Name, "nom du joueur");
            Pilot.Check(view.Player.Position.DistanceTo(Port) < 0.6f, $"départ au Port, pas en {view.Player.Position}");
            Pilot.CheckEqual(view.Player.MaxHealth, view.Player.Health, "PV de départ");
            Pilot.CheckEqual(1, view.Player.WeaponSet, "set de départ");
            Pilot.CheckEqual(string.Empty, view.Player.AttackId, "attaque au départ");
            Pilot.CheckEqual(
                "boeuf 3, piece-astrale 150, potion 1",
                string.Join(", ", view.Items
                    .Where(item => item.Value > 0)
                    .OrderBy(item => item.Key, StringComparer.Ordinal)
                    .Select(item => $"{item.Key} {item.Value}")),
                "inventaire de départ");
            for (int id = 1; id <= GameReport.QuestCount; id++)
            {
                Pilot.CheckEqual(QuestStage.Available, view.Quest(id), $"quête {id} au départ");
            }

            foreach (MonsterView monster in view.Monsters)
            {
                Pilot.Check(
                    monster.Health == monster.MaxHealth && monster.Center.DistanceTo(monster.Spawn) < 0.7f,
                    $"{monster.Type} intact à son apparition {monster.Spawn}, pas en {monster.Center}");
            }
        }

        public static IEnumerator ReachMenu(Pilot pilot)
        {
            // Le jeu ignore les touches le temps que l'intro s'affiche : on insiste, comme tout le monde.
            for (int i = 0; pilot.View.Screen == ScreenKind.Intro; i++)
            {
                Pilot.Check(i < 40, "l'intro peut être passée");
                yield return pilot.Tap(pilot.Controls.SkipIntro);
                yield return pilot.Wait(0.2f);
            }

            yield return pilot.WaitUntil("menu prêt", () => pilot.View.SelectedText.Length > 0);
        }

        /// <summary>Tripote les touches de jeu, sans celles qui valident un menu.</summary>
        private static IEnumerator Fidget(Pilot pilot)
        {
            pilot.Note("touches de jeu hors partie");
            pilot.Hold(PhysicalKey.LeftShift, true);
            pilot.Hold(PhysicalKey.D, true);
            foreach (PhysicalKey key in new[]
            {
                PhysicalKey.E, PhysicalKey.Digit2, PhysicalKey.MouseRight, PhysicalKey.G, PhysicalKey.F, PhysicalKey.W
            })
            {
                yield return pilot.Tap(key);
            }

            yield return pilot.Wait(0.5f);
            pilot.ReleaseAll();
            yield return null;
        }

        private static IEnumerator Step(Pilot pilot, LookDirection direction)
        {
            pilot.Note($"premiers pas vers {direction}");
            MapPosition start = pilot.View.Player.Position;
            pilot.Hold(pilot.Controls.Towards(direction), true);
            yield return pilot.WaitUntil(
                $"un pas vers {direction}", () => Advance(start, pilot.View.Player.Position, direction) > 0.4f, 1f);
            pilot.Hold(pilot.Controls.Towards(direction), false);
            Pilot.CheckEqual(direction, pilot.View.Player.Facing, "orientation");
            yield return pilot.Wait(0.1f);

            MapPosition stop = pilot.View.Player.Position;
            yield return pilot.Wait(0.3f);
            Pilot.CheckEqual(stop, pilot.View.Player.Position, "position une fois la touche relâchée");
        }

        private static float Advance(MapPosition from, MapPosition to, LookDirection direction)
        {
            switch (direction)
            {
                case LookDirection.Left: return from.X - to.X;
                case LookDirection.Right: return to.X - from.X;
                case LookDirection.Up: return to.Row - from.Row;
                default: return from.Row - to.Row;
            }
        }
    }
}
