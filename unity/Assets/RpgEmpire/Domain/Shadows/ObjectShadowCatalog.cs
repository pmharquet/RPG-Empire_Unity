using System;
using System.Collections.Generic;
using System.Globalization;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Motifs d'objets.json qui projettent une ombre, découpée dans leur dessin. Un motif absent ne projette rien :
    /// ras du sol (fleurs, herbes, cailloux, rochers plats), couché, ou flamme. Ce qui est posé sur un
    /// toit n'y est pas non plus : l'import y fait projeter le dessin lui-même. Un id « planche:numéro » désigne une
    /// tuile seule, hors d'objets.json : le linge pendu entre deux maisons et la roue du moulin.
    /// </summary>
    public static class ObjectShadowCatalog
    {
        private const string LaundrySheet = "Fantasy_Outside_C";
        private const string MillWheelSheet = "Waterwheel";

        /// <summary>Milieu du tronc depuis la gauche du motif, quand il n'est pas dans la case du milieu.</summary>
        private static readonly Dictionary<string, double> Trunks =
            new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["arbre-geant"] = 6.55, ["arbre-lumineux"] = 6.55, ["petit-chene"] = 1.55,
            };

        private static readonly HashSet<string> Casters = CreateCasters();

        public static IEnumerable<string> Ids => Casters;

        public static bool CastsShadow(string id) => Casters.Contains(id) || Casters.Contains(WithoutColor(id));

        /// <summary>Point du motif posé au sol, en tuiles depuis sa gauche.</summary>
        internal static double AnchorOf(string id, int width) =>
            Trunks.TryGetValue(WithoutColor(id), out double trunk) ? trunk : width / 2d;

        /// <summary>Les arbres « -rouge » suivent le vert ; « auvent-rouge » est un id complet.</summary>
        private static string WithoutColor(string id)
        {
            const string Red = "-rouge";
            return id.EndsWith(Red, StringComparison.Ordinal) ? id.Substring(0, id.Length - Red.Length) : id;
        }

        private static HashSet<string> CreateCasters()
        {
            var casters = new HashSet<string>(StringComparer.Ordinal)
            {
                "arbre-geant", "arbre-lumineux", "chene-rond", "chene-large", "petit-chene", "sapin", "arbre-mort",
                "arbre-falaise-bas", "arbre-falaise-haut", "gros-buisson", "arbuste", "buisson-en-bac",
                "puits-couvert", "puits-auvent-plein", "puits-auvent-vide", "colonne-brasero", "lampadaire",
                "lampadaire-2", "auvent-bleu", "auvent-rouge", "auvent-beige", "panneau-affichage", "panneau-direction",
                "mannequin", "cible", "echelle", "cage", "cage-suspendue", "peau-tendue",
                "peau-tendue-profil", "ratelier-haches", "ratelier-epees", "ratelier-bas", "charrette",
                "charrette-tonneaux", "charrette-sacs", "charrette-foin", "hache-sur-souche", "souche-haute",
                "tronc-couche-oblique", "planches-dressees", "roue", "meule-a-aiguiser", "meule-a-aiguiser-2",
                "enclume", "tombe-croix", "tombe-stele", "table-large", "armoire", "coffre", "meule-de-foin",
                "tas-de-bois", "tonneau", "tonneau-ouvert", "tonneaux-couches", "tonneau-et-caisse",
                "tonneau-et-sacs", "pile-tonneaux", "trois-tonneaux", "caisse", "caisse-inclinee", "caisse-drap",
                "caisse-ouverte", "caisse-couvercle", "caisse-remplie", "caisse-fermee", "caisse-et-sac", "sacs",
                "sacs-2", "banc", "banc-2", "tabouret", "rocher-dresse", "rocher-large", "rocher-isole",
            };
            foreach (int tile in new[] { 217, 218, 219, 220, 221, 222, 234, 235, 236, 237, 238, 251, 252, 253 })
            {
                casters.Add(LaundrySheet + ":" + tile.ToString(CultureInfo.InvariantCulture));
            }

            foreach (int tile in new[] { 0, 1, 2, 9, 10, 11, 18, 19, 20 })
            {
                casters.Add(MillWheelSheet + ":" + tile.ToString(CultureInfo.InvariantCulture));
            }

            return casters;
        }
    }
}
