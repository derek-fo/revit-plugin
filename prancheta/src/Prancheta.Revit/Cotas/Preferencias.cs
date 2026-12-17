using System;
using System.IO;
using System.Text.Json;

namespace Prancheta.Revit
{
    /// <summary>Última escolha da janela de cotas. Guarda nomes, porque os Id mudam de um projeto para outro.</summary>
    public class Preferencias
    {
        public string TipoCota { get; set; }
        public string TipoTexto { get; set; }
        public string EstiloLinha { get; set; }
        public bool SelecionarNaTela { get; set; }
        public double Afastamento { get; set; } = 1;

        private static string Arquivo => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Prancheta", "cotas.json");

        public static Preferencias Ler()
        {
            try { return File.Exists(Arquivo) ? JsonSerializer.Deserialize<Preferencias>(File.ReadAllText(Arquivo)) ?? new Preferencias() : new Preferencias(); }
            catch (Exception) { return new Preferencias(); } // arquivo estragado não impede cotar
        }

        public static void Salvar(Preferencias p)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Arquivo));
                File.WriteAllText(Arquivo, JsonSerializer.Serialize(p));
            }
            catch (Exception) { /* é só conveniência: sem permissão de escrita, segue sem lembrar */ }
        }
    }
}
