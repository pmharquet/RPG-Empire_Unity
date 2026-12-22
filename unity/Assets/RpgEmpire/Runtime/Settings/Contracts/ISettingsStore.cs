namespace RpgEmpire.Runtime.Settings
{
    public interface ISettingsStore
    {
        /// <summary>Rend toujours des réglages utilisables, par défaut s'il le faut.</summary>
        GameSettings Load();

        /// <summary>Faux si l'écriture échoue ; les réglages précédents restent alors en place.</summary>
        bool TrySave(GameSettings settings);
    }
}
