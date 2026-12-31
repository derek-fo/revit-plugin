using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Prancheta.Regras
{
    public enum EstadoLeitura
    {
        Lido,
        NaoLido
    }

    public enum TipoProjetoLegal
    {
        Casa,
        Multifamiliar,
        Comercial
    }

    public enum OrigemDataSelo
    {
        DoProjeto,
        DaFolha,
        NaoSei
    }

    public enum TipoVistaLegal
    {
        Situacao,
        Localizacao,
        Planta,
        Cobertura,
        Corte,
        Fachada,
        Legenda,
        Detalhe,
        Outro
    }

    public enum SituacaoAchado
    {
        Ok,
        Corrigir,
        ConferirAMao,
        NaoSeAplica
    }

    public enum PrioridadeRegra
    {
        Alta,
        Media,
        Normal
    }

    public enum TipoConferenciaManual
    {
        JaConferido,
        NaoSeAplica
    }

    /// <summary>Registro persistido por Extensible Storage: guarda apenas hash/regra, versão e motivo digitado (sem dados pessoais nem mensagem).</summary>
    public class RegistroConferenciaManual
    {
        public string RegraId { get; set; } = "";
        public string Assinatura { get; set; } = "";
        public int Versao { get; set; }
        public TipoConferenciaManual Tipo { get; set; } = TipoConferenciaManual.JaConferido;
        public string Motivo { get; set; } = "";
        public string Data { get; set; } = "";
    }

    /// <summary>Resultado da leitura/desserialização dos registros de conferência manual; diferencia vazio de ilegível.</summary>
    public class LeituraConferenciasResultado
    {
        public List<RegistroConferenciaManual> Registros { get; set; } = new List<RegistroConferenciaManual>();
        public bool FalhouLeitura { get; set; }
        public string ErroLeitura { get; set; } = "";
    }

    /// <summary>Grupo neutro de elementos lidos: informa se foi lido, está vazio ou falhou.</summary>
    public class GrupoLido<T>
    {
        public EstadoLeitura Estado { get; set; } = EstadoLeitura.Lido;
        public string MotivoNaoLido { get; set; } = "";
        public int QuantidadeComFalha { get; set; }
        public string MotivoFalhasParciais { get; set; } = "";
        public List<T> Itens { get; set; } = new List<T>();

        public bool FoiLido => Estado == EstadoLeitura.Lido;
        public bool EstaVazio => FoiLido && (Itens == null || Itens.Count == 0);

        public static GrupoLido<T> ComItens(params T[] itens) =>
            new GrupoLido<T> { Estado = EstadoLeitura.Lido, Itens = itens?.ToList() ?? new List<T>() };

        public static GrupoLido<T> NaoLido(string motivo) =>
            new GrupoLido<T> { Estado = EstadoLeitura.NaoLido, MotivoNaoLido = motivo ?? "não lido", Itens = new List<T>() };
    }

    public class TextoLido
    {
        public string ElementoId { get; set; } = "";
        public string Texto { get; set; } = "";
        public bool DentroDeGaragem { get; set; }
        public PontoMm PosicaoMm { get; set; }
    }

    public class CotaLida
    {
        public string ElementoId { get; set; } = "";
        public double? ValorM { get; set; }
        public List<double> ValoresSegmentosM { get; set; } = new List<double>();
        public double? ValorTotalM { get; set; }
        public int TotalSegmentos { get; set; } = 1;
        public int ComTextoSubstituido { get; set; }
        public int ComTextoVazio { get; set; }
        public bool EhCotaTerreno { get; set; }
        public bool EhCotaAltura { get; set; }
        public string NomeTipo { get; set; } = "";
        public string UnidadeTipo { get; set; } = "";
        public bool? TipoEmMetros { get; set; }
        public string Exemplo { get; set; } = "";
        public PontoMm PosicaoMm { get; set; }
    }

    public class AmbienteLido
    {
        public string ElementoId { get; set; } = "";
        public string Nome { get; set; } = "";
        public double AreaM2 { get; set; }
        public bool EhPermeavel { get; set; }
        public bool NaoComputavel { get; set; }
        public bool MesmoNivelVista { get; set; } = true;
        public PontoMm PosicaoMm { get; set; }
    }

    public class EsquadriaLida
    {
        public string ElementoId { get; set; } = "";
        public bool EhPorta { get; set; }
        public string Codigo { get; set; } = "";
        public string TextoIdentificador { get; set; } = "";
        public double? LarguraM { get; set; }
        public double? AlturaM { get; set; }
        public double? PeitorilM { get; set; }
        public bool TemDimensoes { get; set; }
        public bool MesmoNivelVista { get; set; } = true;
        public PontoMm PosicaoMm { get; set; }
    }

    public class EscadaLida
    {
        public string ElementoId { get; set; } = "";
        public int NumeroDegraus { get; set; }
        public double AlturaDegrauM { get; set; }
        public double PisoM { get; set; }
        public double DesnivelM { get; set; }
        public double? LarguraM { get; set; }
        public bool MesmoNivelVista { get; set; } = true;
        public PontoMm PosicaoMm { get; set; }
    }

    public enum EstadoVinculo
    {
        Carregado,
        NaoEncontrado,
        Descarregado,
        OutroEstado,
        NaoLido
    }

    public class NivelAnotadoLido
    {
        public string ElementoId { get; set; } = "";
        public double? ValorM { get; set; }
        public string Texto { get; set; } = "";
        public bool EhSpotElevation { get; set; }
        public bool DentroDeAmbiente { get; set; }
        public string NomeTipo { get; set; } = "";
        public string UnidadeTipo { get; set; } = "";
        public bool? TipoEmMetros { get; set; }
        public List<string> AmbientesQueContem { get; set; } = new List<string>();
        public PontoMm PosicaoMm { get; set; }
    }

    public class VinculoLido
    {
        public string ElementoId { get; set; } = "";
        public string Tipo { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Caminho { get; set; } = "";
        public bool NaoEncontrado { get; set; }
        public EstadoVinculo? Estado { get; set; }
        public string DetalheEstado { get; set; } = "";
        public PontoMm PosicaoMm { get; set; }
    }

    public class AreaPermeavelElementoLido
    {
        public string ElementoId { get; set; } = "";
        public double AreaM2 { get; set; }
        public bool MesmoNivelVista { get; set; } = true;
        public PontoMm PosicaoMm { get; set; }
    }

    public class ParedeExternaLida
    {
        public string ElementoId { get; set; } = "";
        public string NomeTipo { get; set; } = "";
        public double EspessuraM { get; set; }
        public bool EhParedeCortina { get; set; }
        public bool MesmoNivelVista { get; set; } = true;
        public PontoMm PosicaoMm { get; set; }
    }

    public class VagaFamiliaLida
    {
        public string ElementoId { get; set; } = "";
        public string Nome { get; set; } = "";
        public bool MesmoNivelVista { get; set; } = true;
        public PontoMm PosicaoMm { get; set; }
    }

    public class MarcaVistaLida
    {
        public string ElementoId { get; set; } = "";
        public string Nome { get; set; } = "";
        public string FolhaDestino { get; set; } = "";
        public string DetalheDestino { get; set; } = "";
        public PontoMm PosicaoMm { get; set; }
    }

    public class RevisaoLida
    {
        public int Sequencia { get; set; }
        public string Numero { get; set; } = "";
        public string Data { get; set; } = "";
        public string Descricao { get; set; } = "";
    }

    public class SeloLido
    {
        public string ElementoId { get; set; } = "";
        public List<ParametroInventario> Parametros { get; set; } = new List<ParametroInventario>();
        public List<string> TextosFixos { get; set; } = new List<string>();
        public bool ParametrosNaoLidos { get; set; }
        public bool TextosFixosNaoLidos { get; set; }
    }

    public class VistaLida
    {
        public string VistaId { get; set; } = "";
        public string Nome { get; set; } = "";
        public string TituloNaFolha { get; set; } = "";
        public string NivelNome { get; set; } = "";
        public TipoVistaLegal Tipo { get; set; } = TipoVistaLegal.Outro;
        public int Escala { get; set; }
        public bool MostrarTituloNaFolha { get; set; } = true;
        public GrupoLido<AreaPermeavelElementoLido> PermeavelPisosERegioes { get; set; } = new GrupoLido<AreaPermeavelElementoLido>();
        public GrupoLido<TextoLido> Textos { get; set; } = new GrupoLido<TextoLido>();
        public GrupoLido<TextoLido> Anotacoes { get; set; } = new GrupoLido<TextoLido>();
        public GrupoLido<CotaLida> Cotas { get; set; } = new GrupoLido<CotaLida>();
        public GrupoLido<AmbienteLido> Ambientes { get; set; } = new GrupoLido<AmbienteLido>();
        public GrupoLido<EsquadriaLida> Portas { get; set; } = new GrupoLido<EsquadriaLida>();
        public GrupoLido<EsquadriaLida> Janelas { get; set; } = new GrupoLido<EsquadriaLida>();
        public GrupoLido<EscadaLida> Escadas { get; set; } = new GrupoLido<EscadaLida>();
        public GrupoLido<NivelAnotadoLido> Niveis { get; set; } = new GrupoLido<NivelAnotadoLido>();
        public GrupoLido<VinculoLido> Vinculos { get; set; } = new GrupoLido<VinculoLido>();
        public GrupoLido<MarcaVistaLida> MarcasVista { get; set; } = new GrupoLido<MarcaVistaLida>();
        public GrupoLido<ParedeExternaLida> ParedesExternas { get; set; } = new GrupoLido<ParedeExternaLida>();
        public GrupoLido<VagaFamiliaLida> VagasFamilia { get; set; } = new GrupoLido<VagaFamiliaLida>();
    }

    public class FolhaLida
    {
        public string Id { get; set; } = "";
        public string Numero { get; set; } = "";
        public string Nome { get; set; } = "";
        public bool Placeholder { get; set; }
        public string EscalaFolha { get; set; } = "";
        public string DataEmissao { get; set; } = "";
        public string RevisaoAtual { get; set; } = "";
        public List<ParametroInventario> ParametrosFolha { get; set; } = new List<ParametroInventario>();
        public bool ParametrosNaoLidos { get; set; }
        public GrupoLido<SeloLido> Selos { get; set; } = new GrupoLido<SeloLido>();
        public List<RevisaoLida> Revisoes { get; set; } = new List<RevisaoLida>();
        public bool RevisoesNaoLidas { get; set; }
        public GrupoLido<VistaLida> Vistas { get; set; } = new GrupoLido<VistaLida>();
        public GrupoLido<TextoLido> TextosNaFolha { get; set; } = new GrupoLido<TextoLido>();
        public GrupoLido<CotaLida> CotasNaFolha { get; set; } = new GrupoLido<CotaLida>();
        public GrupoLido<VinculoLido> VinculosNaFolha { get; set; } = new GrupoLido<VinculoLido>();
    }

    public class LinhaQuadroLida
    {
        public string Chave { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Valor { get; set; } = "";
    }

    public class QuadroLido
    {
        public bool FoiLido { get; set; } = true;
        public bool Presente { get; set; }
        public bool EhDoPlugin { get; set; }
        public bool QuadroAntigoTextosSoltos { get; set; }
        public bool QuadroForaDasFolhas { get; set; }
        public List<LinhaQuadroLida> Linhas { get; set; } = new List<LinhaQuadroLida>();
        public List<string> TextosQuadroAntigo { get; set; } = new List<string>();

        public string ObterValor(string chave) =>
            Linhas?.FirstOrDefault(l => string.Equals(l.Chave, chave, StringComparison.OrdinalIgnoreCase))?.Valor ?? "";
    }

    public class DadosFormularioProjetoLegal
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public TipoProjetoLegal? TipoProjeto { get; set; }
        public string Proprietarios { get; set; } = "";
        public string DocumentosProprietarios { get; set; } = "";
        public string Endereco { get; set; } = "";
        public string NumeroEndereco { get; set; } = "";
        public string MedidasTerreno { get; set; } = "";
        public string LarguraPasseio { get; set; } = "";
        public string DistanciaEsquina { get; set; } = "";
        public string UnidadesPrivativas { get; set; } = "";
        public string UnidadesPcd { get; set; } = "";
        public string Vagas { get; set; } = "";
        public string VagasPcd { get; set; } = "";
        public OrigemDataSelo DataImpressaNoSelo { get; set; } = OrigemDataSelo.DoProjeto;

        /// <summary>Só sugere um tipo de projeto legal quando o uso do estudo de viabilidade corresponde claramente a ele.</summary>
        public static TipoProjetoLegal? SugerirTipoDoUsoEstudo(string uso)
        {
            var norm = (uso ?? "").Trim().ToLowerInvariant();
            return norm switch
            {
                "unifamiliar" => TipoProjetoLegal.Casa,
                "multifamiliar" => TipoProjetoLegal.Multifamiliar,
                "comercial" => TipoProjetoLegal.Comercial,
                _ => null
            };
        }

        public void NormalizarTipoSalvo()
        {
            if (TipoProjeto.HasValue && !Enum.IsDefined(typeof(TipoProjetoLegal), TipoProjeto.Value))
                TipoProjeto = null;
        }

        public static T Desserializar<T>(string json) where T : DadosFormularioProjetoLegal
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var dados = JsonSerializer.Deserialize<T>(json);
                dados?.NormalizarTipoSalvo();
                return dados;
            }
            catch
            {
                return null;
            }
        }

        public static T ResolverIniciais<T>(
            T salvo,
            string clienteProjeto,
            string enderecoProjeto,
            Entrada entradaEstudo,
            IList<Ponto> loteMundo) where T : DadosFormularioProjetoLegal, new()
        {
            if (salvo != null)
            {
                salvo.NormalizarTipoSalvo();
                return salvo;
            }

            var sug = new T
            {
                Proprietarios = EhTextoPadraoTemplate(clienteProjeto) ? "" : (clienteProjeto ?? ""),
                Endereco = enderecoProjeto ?? ""
            };

            if (entradaEstudo != null)
            {
                sug.TipoProjeto = SugerirTipoDoUsoEstudo(entradaEstudo.Uso);

                var medidas = new List<double>();
                if (loteMundo != null && loteMundo.Count >= 3)
                {
                    for (var i = 0; i < loteMundo.Count; i++)
                    {
                        var a = loteMundo[i];
                        var b = loteMundo[(i + 1) % loteMundo.Count];
                        var comp = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
                        if (comp > 0.01) medidas.Add(Math.Round(comp, 2));
                    }
                }
                else
                {
                    if (entradaEstudo.Testadas != null && entradaEstudo.Testadas.Count > 0)
                        medidas.Add(Math.Round(entradaEstudo.Testadas.Sum(), 2));
                    if (entradaEstudo.Profundidade > 0.01)
                        medidas.Add(Math.Round(entradaEstudo.Profundidade, 2));
                }

                if (medidas.Count > 0)
                    sug.MedidasTerreno = string.Join("; ", medidas.Distinct().Select(m => m.ToString("0.00", Br)));
            }

            return sug;
        }

        public DadosProjetoLegal ParaDadosAnalise(DateTime dataHoje)
        {
            if (!TipoProjeto.HasValue || !Enum.IsDefined(typeof(TipoProjetoLegal), TipoProjeto.Value))
                throw new InvalidOperationException("Escolha o tipo de projeto (Casa, Multifamiliar ou Comercial) antes de analisar.");

            var medidas = new List<double>();
            foreach (var parte in (MedidasTerreno ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var n = AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr(parte);
                if (n.HasValue && n.Value > 0) medidas.Add(n.Value);
            }

            var largPasseio = AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr(LarguraPasseio);
            var distEsquina = AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr(DistanciaEsquina);
            var tipo = TipoProjeto.Value;
            var valProg = tipo == TipoProjetoLegal.Multifamiliar
                ? ResultadoValidacaoProgramaMultifamiliar.Validar(UnidadesPrivativas, UnidadesPcd, Vagas, VagasPcd)
                : null;

            return new DadosProjetoLegal
            {
                TipoProjeto = tipo,
                DataImpressaNoSelo = DataImpressaNoSelo,
                DataHoje = dataHoje.Date,
                Proprietarios = (Proprietarios ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                DocumentosProprietarios = (DocumentosProprietarios ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                Endereco = (Endereco ?? "").Trim(),
                NumeroEndereco = (NumeroEndereco ?? "").Trim(),
                MedidasTerreno = medidas,
                LarguraPasseioM = largPasseio.HasValue && largPasseio.Value > 0 ? largPasseio : null,
                DistanciaEsquinaM = distEsquina.HasValue && distEsquina.Value > 0 ? distEsquina : null,
                UnidadesPrivativas = valProg != null && string.IsNullOrEmpty(valProg.ErroUnidadesPrivativas) ? valProg.UnidadesPrivativas : null,
                UnidadesPcd = valProg != null && string.IsNullOrEmpty(valProg.ErroUnidadesPcd) ? valProg.UnidadesPcd : null,
                Vagas = valProg != null && string.IsNullOrEmpty(valProg.ErroVagas) ? valProg.Vagas : null,
                VagasPcd = valProg != null && string.IsNullOrEmpty(valProg.ErroVagasPcd) ? valProg.VagasPcd : null
            };
        }

        public DadosProgramaQuadro ParaProgramaQuadro(int percentualUnidadesPcdMin = 3)
        {
            if (TipoProjeto != TipoProjetoLegal.Multifamiliar)
                return null;

            var val = ResultadoValidacaoProgramaMultifamiliar.Validar(
                UnidadesPrivativas,
                UnidadesPcd,
                Vagas,
                VagasPcd);

            var unid = string.IsNullOrEmpty(val.ErroUnidadesPrivativas) ? val.UnidadesPrivativas : null;
            var unidPcd = string.IsNullOrEmpty(val.ErroUnidadesPcd) ? val.UnidadesPcd : null;
            var vag = string.IsNullOrEmpty(val.ErroVagas) ? val.Vagas : null;
            var vagPcd = string.IsNullOrEmpty(val.ErroVagasPcd) ? val.VagasPcd : null;

            if (!unid.HasValue && !vag.HasValue)
                return null;

            return new DadosProgramaQuadro
            {
                EhMultifamiliar = true,
                UnidadesPrivativas = unid,
                UnidadesPcd = unidPcd,
                Vagas = vag,
                VagasPcd = vagPcd,
                PercentualUnidadesPcdMin = percentualUnidadesPcdMin > 0 ? percentualUnidadesPcdMin : 3
            };
        }

        private static bool EhTextoPadraoTemplate(string valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return true;
            var norm = AnaliseProjetoLegal.NormalizarTexto(valor).Trim();
            return norm == "nome do cliente"
                || norm == "client name"
                || norm == "owner"
                || norm == "proprietario"
                || norm.Contains("insira aqui")
                || norm.Contains("digite aqui");
        }

        public bool TemAlteracaoEmRelacaoA(DadosFormularioProjetoLegal referencia)
        {
            if (referencia == null) return true;
            static string Norm(string s) => s ?? "";
            return TipoProjeto != referencia.TipoProjeto
                || DataImpressaNoSelo != referencia.DataImpressaNoSelo
                || !string.Equals(Norm(Proprietarios), Norm(referencia.Proprietarios), StringComparison.Ordinal)
                || !string.Equals(Norm(DocumentosProprietarios), Norm(referencia.DocumentosProprietarios), StringComparison.Ordinal)
                || !string.Equals(Norm(Endereco), Norm(referencia.Endereco), StringComparison.Ordinal)
                || !string.Equals(Norm(NumeroEndereco), Norm(referencia.NumeroEndereco), StringComparison.Ordinal)
                || !string.Equals(Norm(MedidasTerreno), Norm(referencia.MedidasTerreno), StringComparison.Ordinal)
                || !string.Equals(Norm(LarguraPasseio), Norm(referencia.LarguraPasseio), StringComparison.Ordinal)
                || !string.Equals(Norm(DistanciaEsquina), Norm(referencia.DistanciaEsquina), StringComparison.Ordinal)
                || !string.Equals(Norm(UnidadesPrivativas), Norm(referencia.UnidadesPrivativas), StringComparison.Ordinal)
                || !string.Equals(Norm(UnidadesPcd), Norm(referencia.UnidadesPcd), StringComparison.Ordinal)
                || !string.Equals(Norm(Vagas), Norm(referencia.Vagas), StringComparison.Ordinal)
                || !string.Equals(Norm(VagasPcd), Norm(referencia.VagasPcd), StringComparison.Ordinal);
        }

        public bool TemAlteracaoProgramaEmRelacaoA(DadosFormularioProjetoLegal referencia)
        {
            if (referencia == null) return true;
            static string Norm(string s) => (s ?? "").Trim();
            return TipoProjeto != referencia.TipoProjeto
                || !string.Equals(Norm(UnidadesPrivativas), Norm(referencia.UnidadesPrivativas), StringComparison.Ordinal)
                || !string.Equals(Norm(UnidadesPcd), Norm(referencia.UnidadesPcd), StringComparison.Ordinal)
                || !string.Equals(Norm(Vagas), Norm(referencia.Vagas), StringComparison.Ordinal)
                || !string.Equals(Norm(VagasPcd), Norm(referencia.VagasPcd), StringComparison.Ordinal);
        }
    }

    public class ResultadoValidacaoProgramaMultifamiliar
    {
        public int? UnidadesPrivativas { get; set; }
        public int? UnidadesPcd { get; set; }
        public int? Vagas { get; set; }
        public int? VagasPcd { get; set; }
        public string ErroUnidadesPrivativas { get; set; } = "";
        public string ErroUnidadesPcd { get; set; } = "";
        public string ErroVagas { get; set; } = "";
        public string ErroVagasPcd { get; set; } = "";

        public bool Valido =>
            string.IsNullOrEmpty(ErroUnidadesPrivativas)
            && string.IsNullOrEmpty(ErroUnidadesPcd)
            && string.IsNullOrEmpty(ErroVagas)
            && string.IsNullOrEmpty(ErroVagasPcd);

        public static ResultadoValidacaoProgramaMultifamiliar Validar(
            string unidadesPrivativas,
            string unidadesPcd,
            string vagas,
            string vagasPcd)
        {
            var r = new ResultadoValidacaoProgramaMultifamiliar();
            var (up, errUp) = LerInteiroNaoNegativoOpcional(unidadesPrivativas);
            var (upcd, errUpcd) = LerInteiroNaoNegativoOpcional(unidadesPcd);
            var (vg, errVg) = LerInteiroNaoNegativoOpcional(vagas);
            var (vgpcd, errVgpcd) = LerInteiroNaoNegativoOpcional(vagasPcd);

            r.UnidadesPrivativas = up;
            r.UnidadesPcd = upcd;
            r.Vagas = vg;
            r.VagasPcd = vgpcd;
            r.ErroUnidadesPrivativas = errUp;
            r.ErroUnidadesPcd = errUpcd;
            r.ErroVagas = errVg;
            r.ErroVagasPcd = errVgpcd;

            if (string.IsNullOrEmpty(r.ErroUnidadesPcd) && upcd.HasValue)
            {
                if (!up.HasValue)
                {
                    if (string.IsNullOrEmpty(r.ErroUnidadesPrivativas))
                        r.ErroUnidadesPcd = "Preencha unidades privativas.";
                }
                else if (upcd.Value > up.Value)
                {
                    r.ErroUnidadesPcd = "Maior que unidades privativas.";
                }
            }

            if (string.IsNullOrEmpty(r.ErroVagasPcd) && vgpcd.HasValue)
            {
                if (!vg.HasValue)
                {
                    if (string.IsNullOrEmpty(r.ErroVagas))
                        r.ErroVagasPcd = "Preencha o total de vagas.";
                }
                else if (vgpcd.Value > vg.Value)
                {
                    r.ErroVagasPcd = "Maior que o total de vagas.";
                }
            }

            return r;
        }

        private static (int? Valor, string Erro) LerInteiroNaoNegativoOpcional(string texto)
        {
            var s = (texto ?? "").Trim();
            if (s.Length == 0) return (null, "");
            if (s.StartsWith("-", StringComparison.Ordinal))
                return (null, "Não aceita número negativo.");
            if (s.Contains(",") || s.Contains("."))
                return (null, "Use apenas número inteiro.");
            for (var i = 0; i < s.Length; i++)
            {
                if (!char.IsDigit(s[i]))
                    return (null, "Use apenas número inteiro.");
            }
            if (!int.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n))
                return (null, "Número inválido.");
            return (n, "");
        }
    }

    public class DadosProjetoLegal
    {
        public TipoProjetoLegal TipoProjeto { get; set; } = TipoProjetoLegal.Casa;
        public DateTime DataHoje { get; set; } = new DateTime(2026, 1, 1);
        public List<string> Proprietarios { get; set; } = new List<string>();
        public List<string> DocumentosProprietarios { get; set; } = new List<string>();
        public string Endereco { get; set; } = "";
        public string NumeroEndereco { get; set; } = "";
        public List<double> MedidasTerreno { get; set; } = new List<double>();
        public double? LarguraPasseioM { get; set; }
        public double? DistanciaEsquinaM { get; set; }
        public int? UnidadesPrivativas { get; set; }
        public int? UnidadesPcd { get; set; }
        public int? Vagas { get; set; }
        public int? VagasPcd { get; set; }
        public List<ParametroInventario> ParametrosProjeto { get; set; } = new List<ParametroInventario>();
        public bool ParametrosProjetoNaoLidos { get; set; }
        public string DataEmissaoProjeto { get; set; } = "";
        public string StatusProjeto { get; set; } = "";
        public double? AlturaEstudoGravadoM { get; set; }
        public double? AlturaMaximaEstudoGravadoM { get; set; }
        public string AlturaContaEstudoGravado { get; set; } = "";
        public double? BalancoMaximoEstudoGravadoM { get; set; }
        public OrigemDataSelo DataImpressaNoSelo { get; set; } = OrigemDataSelo.DoProjeto;
        public QuadroLido Quadro { get; set; }
    }

    public class ToleranciasProjetoLegal
    {
        public double DistanciaM { get; set; } = 0.01;
        public double AreaM2 { get; set; } = 0.01;
        public double Percentual { get; set; } = 0.01;
        public double EscadaPorDegrauM { get; set; } = 0.001;
        public int DiasDataMuitoAnterior { get; set; } = 365;
        public double DistanciaCotaProximaM { get; set; } = 5.0;
    }

    public class LimitesEscadaProjetoLegal
    {
        public double EspelhoMaximoM { get; set; } = 0.18;
        public double PisoMinimoM { get; set; } = 0.25;
        public bool ConferidoNaLei { get; set; }
    }

    public class LimitesPasseioProjetoLegal
    {
        public double InclinacaoMinPct { get; set; } = 1.0;
        public double InclinacaoMaxPct { get; set; } = 2.0;
        public double RampaTransversalMaxM { get; set; } = 1.00;
        public double RampaTestadaMaxPct { get; set; } = 50.0;
        public double DistanciaPisoTatilM { get; set; } = 0.60;
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosTipoPiso { get; set; } = new List<string>();
        public List<string> TermosRampaVeiculos { get; set; } = new List<string>();
        public List<string> TermosPisoTatil { get; set; } = new List<string>();
    }

    public class LimitesFechamentosProjetoLegal
    {
        public double VaziosMinPct { get; set; } = 70.0;
        public double RecuoPortaoBasculanteM { get; set; } = 0.80;
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosMuroOuGradil { get; set; } = new List<string>();
        public List<string> TermosPortao { get; set; } = new List<string>();
        public List<string> TermosSemFechamento { get; set; } = new List<string>();
    }

    public class ConfigSituacaoProjetoLegal
    {
        public int LogradourosMinimos { get; set; } = 3;
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosNorte { get; set; } = new List<string>();
        public List<string> TermosLogradouro { get; set; } = new List<string>();
    }

    public class LimitesRecuosProjetoLegal
    {
        public double AlturaMaxConstrucaoFundosM { get; set; } = 4.00;
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosRecuo { get; set; } = new List<string>();
        public List<string> TermosBalanco { get; set; } = new List<string>();
        public List<string> TermosPergolado { get; set; } = new List<string>();
        public List<string> TermosSemCobertura { get; set; } = new List<string>();
        public List<string> TermosConstrucaoFundos { get; set; } = new List<string>();
    }

    public class LimitesAlturasProtecoesProjetoLegal
    {
        public double PeDireitoMinM { get; set; } = 2.50;
        public double GuardaCorpoMinM { get; set; } = 1.10;
        public double ParedeExternaMinM { get; set; } = 0.22;
        public double ParedeRevestimentoMaxM { get; set; } = 0.08;
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosPeDireito { get; set; } = new List<string>();
        public List<string> TermosGuardaCorpo { get; set; } = new List<string>();
        public List<string> TermosSacada { get; set; } = new List<string>();
        public List<string> TermosDivisoriaSacada { get; set; } = new List<string>();
        public List<string> TermosMuroNomeTipo { get; set; } = new List<string>();
    }

    public class LimitesVagasProjetoLegal
    {
        public double ComprimentoMinM { get; set; } = 5.00;
        public double LarguraPcdComFaixaMinM { get; set; } = 3.60;
        public double LarguraFaixaTransicaoM { get; set; } = 1.20;
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosVaga { get; set; } = new List<string>();
    }

    public class ConfigQuadroUnidadesProjetoLegal
    {
        public int PercentualUnidadesPcdMin { get; set; } = 3;
        public string FonteUnidadesPcdMin { get; set; } = "critério do escritório";
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosReforma { get; set; } = new List<string>();
        public List<string> TermosUnidadesPrivativas { get; set; } = new List<string>();
        public List<string> TermosUnidadesPcd { get; set; } = new List<string>();
        public List<string> TermosUnidadesComerciais { get; set; } = new List<string>();
        public List<string> TermosVagasQuadro { get; set; } = new List<string>();
        public List<string> TermosHabitese { get; set; } = new List<string>();
        public List<string> TermosRegularizar { get; set; } = new List<string>();
        public List<string> TermosDemolir { get; set; } = new List<string>();
        public List<string> TermosConstruir { get; set; } = new List<string>();
    }

    public class ConfigLembretesFinaisProjetoLegal
    {
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosLevantamentoFotografico { get; set; } = new List<string>();
    }

    public class ConfigConteudoSeloProjetoLegal
    {
        public bool ConferidoNaLei { get; set; }
        public List<string> NomesParametroConteudo { get; set; } = new List<string>();
        public List<string> TermosSituacao { get; set; } = new List<string>();
        public List<string> TermosLocalizacao { get; set; } = new List<string>();
        public List<string> TermosPlanta { get; set; } = new List<string>();
        public List<string> TermosCobertura { get; set; } = new List<string>();
        public List<string> TermosCorte { get; set; } = new List<string>();
        public List<string> TermosFachada { get; set; } = new List<string>();
    }

    public class RegraProjetoLegal
    {
        public string Id { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Prioridade { get; set; } = "Normal";
        public List<string> Tipos { get; set; } = new List<string>();
        public string Modo { get; set; } = "A";
        public string Artigo { get; set; } = "";
        public bool ConferidoNaLei { get; set; }
        public List<string> TermosBusca { get; set; } = new List<string>();
        public string Mensagem { get; set; } = "";
    }

    public class ConfigProjetoLegal
    {
        public string CidadeId { get; set; } = "";
        public ToleranciasProjetoLegal Tolerancias { get; set; } = new ToleranciasProjetoLegal();
        public LimitesEscadaProjetoLegal Escada { get; set; } = new LimitesEscadaProjetoLegal();
        public LimitesPasseioProjetoLegal Passeio { get; set; } = new LimitesPasseioProjetoLegal();
        public LimitesFechamentosProjetoLegal Fechamentos { get; set; } = new LimitesFechamentosProjetoLegal();
        public ConfigSituacaoProjetoLegal Situacao { get; set; } = new ConfigSituacaoProjetoLegal();
        public LimitesRecuosProjetoLegal Recuos { get; set; } = new LimitesRecuosProjetoLegal();
        public LimitesAlturasProtecoesProjetoLegal AlturasProtecoes { get; set; } = new LimitesAlturasProtecoesProjetoLegal();
        public LimitesVagasProjetoLegal Vagas { get; set; } = new LimitesVagasProjetoLegal();
        public ConfigQuadroUnidadesProjetoLegal QuadroUnidades { get; set; } = new ConfigQuadroUnidadesProjetoLegal();
        public ConfigLembretesFinaisProjetoLegal LembretesFinais { get; set; } = new ConfigLembretesFinaisProjetoLegal();
        public ConfigConteudoSeloProjetoLegal ConteudoSelo { get; set; } = new ConfigConteudoSeloProjetoLegal();
        public List<string> RevestimentosPermeaveis { get; set; } = new List<string>();
        public Dictionary<string, List<string>> Sinonimos { get; set; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public List<string> TermosModeloPadrao { get; set; } = new List<string>();
        public List<RegraProjetoLegal> Regras { get; set; } = new List<RegraProjetoLegal>();

        private static readonly JsonSerializerOptions OpcoesJson = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public static ConfigProjetoLegal LerArquivo(string caminho)
        {
            var texto = File.ReadAllText(caminho);
            return JsonSerializer.Deserialize<ConfigProjetoLegal>(texto, OpcoesJson) ?? new ConfigProjetoLegal();
        }

        public static ConfigProjetoLegal LerPasta(string pasta, string cidadeId = "pelotas")
        {
            if (string.IsNullOrWhiteSpace(pasta) || !Directory.Exists(pasta))
                return new ConfigProjetoLegal { CidadeId = cidadeId };
            var arq = Path.Combine(pasta, $"{cidadeId}.projeto-legal.json");
            return File.Exists(arq) ? LerArquivo(arq) : new ConfigProjetoLegal { CidadeId = cidadeId };
        }
    }

    public class LocalAchado
    {
        public string Folha { get; set; } = "";
        public string Vista { get; set; } = "";
        public string VistaId { get; set; } = "";
        public string ElementoId { get; set; } = "";
        public List<string> ElementoIds { get; set; } = new List<string>();
        public string Descricao { get; set; } = "";
        public PontoMm PosicaoMm { get; set; }
    }

    public class GrupoLocalVista
    {
        public string Folha { get; set; } = "";
        public string Vista { get; set; } = "";
        public string VistaId { get; set; } = "";
        public int Quantidade { get; set; }
        public string Rotulo => string.IsNullOrWhiteSpace(Vista)
            ? $"{Folha} ({Quantidade})"
            : (string.IsNullOrWhiteSpace(Folha) ? $"{Vista} ({Quantidade})" : $"{Folha} · {Vista} ({Quantidade})");
    }

    public class AchadoProjetoLegal
    {
        public string RegraId { get; set; } = "";
        public string Titulo { get; set; } = "";
        public PrioridadeRegra Prioridade { get; set; }
        public SituacaoAchado Situacao { get; set; }
        public List<string> Folhas { get; set; } = new List<string>();
        public List<LocalAchado> Locais { get; set; } = new List<LocalAchado>();
        public string Vista { get; set; } = "";
        public string ElementoId { get; set; } = "";
        public PontoMm PosicaoMm { get; set; }
        public string Mensagem { get; set; } = "";
        public string Encontrado { get; set; } = "";
        public string Artigo { get; set; } = "";
        public string Assinatura { get; set; } = "";
        [System.Text.Json.Serialization.JsonIgnore]
        public List<string> BaseAssinatura { get; set; } = new List<string>();
        public RegistroConferenciaManual ConferenciaManual { get; set; }
        public bool MudouDesdeConferencia { get; set; }
        public bool EstaConferidoManualmente => ConferenciaManual != null;
    }

    public class ResultadoProjetoLegal
    {
        public string TipoAnalisadoNome { get; set; } = "";
        public int RegrasNaoAplicaveisAoTipo { get; set; }
        public List<AchadoProjetoLegal> Achados { get; set; } = new List<AchadoProjetoLegal>();
        public int TotalOk => Achados.Count(a => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.Ok);
        public int TotalCorrigir => Achados.Count(a => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.Corrigir);
        public int TotalConferir => Achados.Count(a => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.ConferirAMao);
        public int TotalNaoSeAplica => Achados.Count(a => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.NaoSeAplica);
        public int TotalConferidosManual => Achados.Count(a => a.EstaConferidoManualmente);
    }
}
