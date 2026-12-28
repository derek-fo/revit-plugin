namespace Prancheta.Regras
{
    public static class Identidade
    {
        /// <summary>
        /// Nome exibido ao usuário. Identificadores internos (namespaces, DLLs, Prancheta.addin,
        /// AddInId, VendorId, PushButtonData, schemas/GUIDs, Terreno.Marca, prancheta.local,
        /// localStorage e %LOCALAPPDATA%\Prancheta) mantêm "Prancheta" para substituir a versão
        /// antiga sem duplicar aba e preservar dados já gravados em projetos existentes.
        /// </summary>
        public const string Nome = "AIrchitect";
        public const string NomeAntigo = "Prancheta";
    }
}
