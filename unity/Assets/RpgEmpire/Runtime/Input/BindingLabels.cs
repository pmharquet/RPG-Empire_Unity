namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Nom affiché d'une touche ou d'un bouton : en français, 10 caractères au plus, sans flèche
    /// ni signe absent de la police SinisterRegular.
    /// </summary>
    public static class BindingLabels
    {
        /// <param name="controlPath">Chemin du contrôle dans son périphérique, par exemple « rightStick/left ».</param>
        /// <param name="displayName">Nom donné par Input System : lettre du clavier actif ou nom gravé sur la manette.</param>
        public static string ToFrench(string? controlPath, string displayName)
        {
            // Ces touches ont un nom qui dépend de la langue de Windows, parfois trop long.
            switch (controlPath)
            {
                case "leftButton": return "Clic G";
                case "rightButton": return "Clic D";
                case "escape": return "Échap";
                case "space": return "Espace";
                case "enter":
                case "numpadEnter": return "Entrée";
                case "leftShift":
                case "rightShift": return "Maj";
                case "backspace": return "Ret. arr.";
                case "pageUp": return "Page préc.";
                case "pageDown": return "Page suiv.";
                case "rightStick/left": return "SD gauche";
                case "rightStick/up": return "SD haut";
                case "rightStick/right": return "SD droite";
            }

            // Boutons représentés par un symbole sur la manette, nommés en anglais par Input System.
            switch (displayName)
            {
                case "Square": return "Carré";
                case "Cross": return "Croix";
                case "Circle": return "Rond";
                case "View": return "Affichage";
                case "Plus": return "+";
                case "Minus": return "-";
                default: return displayName;
            }
        }
    }
}
