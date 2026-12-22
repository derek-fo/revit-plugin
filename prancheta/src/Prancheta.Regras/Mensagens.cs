using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Prancheta.Regras
{
    /// <summary>Pedido enviado pela tela: { id, tipo, dados }.</summary>
    public class Pedido
    {
        public int Id { get; set; }
        public string Tipo { get; set; } = "";
        public JsonElement Dados { get; set; }
    }

    public class PedidoDesenho
    {
        public Entrada Entrada { get; set; }
        public string CenarioId { get; set; }
        /// <summary>Nível do Revit que serve de base para o volume.</summary>
        public string Nivel { get; set; }
    }

    public class PedidoOutorga
    {
        public Entrada Entrada { get; set; }
        public int Pavimentos { get; set; }
        public double? Vt { get; set; }
    }

    public class PedidoLocalizacao
    {
        public string Cidade { get; set; } = "";
        public string Texto { get; set; } = "";
    }

    /// <summary>Responde aos pedidos que não dependem do Revit. Usado pelo plugin e pela prévia no navegador.</summary>
    public class Mensagens
    {
        private readonly List<Cidade> _cidades;
        private readonly List<Mapa> _mapas;
        public Mensagens(List<Cidade> cidades, List<Mapa> mapas = null) { _cidades = cidades; _mapas = mapas ?? new List<Mapa>(); }

        public static Pedido Ler(string json) => JsonSerializer.Deserialize<Pedido>(json, Json.Opcoes);
        public static T Dados<T>(Pedido p) => JsonSerializer.Deserialize<T>(p.Dados.GetRawText(), Json.Opcoes);
        public static string Sucesso(int id, object dados) => JsonSerializer.Serialize(new { id, ok = true, dados }, Json.Opcoes);
        public static string Falha(int id, string erro) => JsonSerializer.Serialize(new { id, ok = false, erro }, Json.Opcoes);

        public Estudo Calcular(Entrada e)
        {
            var cidade = _cidades.FirstOrDefault(c => c.Id == e.Cidade) ?? throw new ArgumentException("Cidade não encontrada: " + e.Cidade);
            return Calculadora.Calcular(cidade, e);
        }

        public string Responder(Pedido p, bool noRevit)
        {
            switch (p.Tipo)
            {
                case "iniciar":
                    return Sucesso(p.Id, new
                    {
                        noRevit,
                        cidades = _cidades.Select(c => new
                        {
                            c.Id, c.Nome, c.Situacao, c.Fonte, c.Aviso, c.LinkMapa,
                            temMapa = _mapas.Any(m => m.Cidade == c.Id),
                            zonas = c.Zonas.Select(z => new { z.Id, z.Nome, z.Descricao, z.FaixaEixo })
                        })
                    });
                case "localizar":
                    var loc = Dados<PedidoLocalizacao>(p);
                    var cidade = _cidades.FirstOrDefault(c => c.Id == loc.Cidade) ?? throw new ArgumentException("Cidade não encontrada: " + loc.Cidade);
                    var mapa = _mapas.FirstOrDefault(m => m.Cidade == loc.Cidade);
                    if (mapa == null)
                        return Sucesso(p.Id, new ResultadoLocalizacao { Ok = false, Erro = "Esta cidade ainda não possui arquivo de mapa." });
                    var parsed = Mapa.ParsearCoordenada(loc.Texto);
                    if (!parsed.ok)
                        return Sucesso(p.Id, new ResultadoLocalizacao { Ok = false, Erro = parsed.erro });
                    return Sucesso(p.Id, mapa.Localizar(cidade, parsed.lat, parsed.lon));
                case "calcular":
                    return Sucesso(p.Id, Calcular(Dados<Entrada>(p)));
                case "outorga":
                    var po = Dados<PedidoOutorga>(p);
                    var cidOut = _cidades.FirstOrDefault(c => c.Id == po.Entrada.Cidade) ?? throw new ArgumentException("Cidade não encontrada: " + po.Entrada.Cidade);
                    var estOut = Calculadora.Calcular(cidOut, po.Entrada);
                    return Sucesso(p.Id, Outorga.Calcular(cidOut, po.Entrada, estOut, po.Pavimentos, po.Vt));
                default:
                    return Falha(p.Id, "Pedido desconhecido: " + p.Tipo);
            }
        }
    }
}
