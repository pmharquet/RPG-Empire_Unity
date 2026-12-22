using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Textes d'une quête du tableau, recopiés du jeu Java avec les corrections de CHOIX-25 et CHOIX-32 : ils ne
    /// viennent pas des données du portage, qu'ils contrôlent.
    /// </summary>
    public sealed class QuestSheet
    {
        public static readonly QuestSheet Rabbits = new QuestSheet(
            "Chasse aux lapins", "Boucher", 150,
            "Le boucher du village a besoin de viande fraîche pour ses clients. "
            + "Il vous demande de chasser 5 lapins pour lui.");

        public static readonly QuestSheet Pests = new QuestSheet(
            "Invasion de nuisibles", "Fermiers", 50,
            "Les fermiers de la région sont envahis par des lapins qui dévorent leurs récoltes. "
            + "Ils ont besoin de votre aide pour en éliminer 10.");

        public static readonly QuestSheet Pickaxes = new QuestSheet(
            "Des pioches pour les mineurs", "Archéologue", 200,
            "Les mineurs de la région ont besoin de nouvelles pioches pour continuer leur travail. "
            + "Rapportez-leur 5 pioches.");

        /// <summary>Les quêtes 2 à 8, dans l'ordre du tableau.</summary>
        public static readonly IReadOnlyList<QuestSheet> Board = new[]
        {
            new QuestSheet(
                "La Cueillette des Herbes de Soin", "Maître Théon", 100,
                "Maître Théon, herboriste du village, cherche désespérément des herbes médicinales rares pour "
                + "concocter un remède. Rapportez-lui 5 herbes de soin."),
            Rabbits,
            new QuestSheet(
                "Chasse aux lapins cornus", "Boucher", 250,
                "Le boucher du village a besoin de viande fraîche pour ses clients. "
                + "Il vous demande de chasser 5 lapins cornus pour lui."),
            new QuestSheet(
                "Une ouïe Gobeline", "Alchimiste", 380,
                "Un alchimiste recherche des oreilles de gobelin pour une expérience. "
                + "Trouvez 5 oreilles de gobelin et rapportez-les-lui."),
            new QuestSheet(
                "Une odeur d'orc", "Capitaine Jean-Claude", 850,
                "Le Capitaine de la milice a besoin de 5 peaux d'orc pour réparer les armures de ses hommes. "
                + "Trouvez 5 peaux d'orc et rapportez-les-lui."),
            Pests,
            Pickaxes
        };

        private QuestSheet(string title, string author, int reward, string description)
        {
            Title = title;
            Author = author;
            Reward = reward;
            Description = description;
        }

        public string Title { get; }

        public string Author { get; }

        public int Reward { get; }

        public string Description { get; }
    }
}
