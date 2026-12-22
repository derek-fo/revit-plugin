using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Prancheta.Regras
{
    public class OpcaoZona
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Texto { get; set; } = "";
    }

    public class ResultadoLocalizacao
    {
        public bool Ok { get; set; }
        public string Erro { get; set; } = "";
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string Zona { get; set; } = "";
        public string ZonaTexto { get; set; } = "";
        public bool NaoCalculada { get; set; }
        public string TextoNaoCalculada { get; set; } = "";
        public List<OpcaoZona> Opcoes { get; set; } = new List<OpcaoZona>();
        public string Microrregiao { get; set; } = "";
        public string MicrorregiaoNome { get; set; } = "";
        public double? DistanciaEixo { get; set; }
        public bool Aeroporto { get; set; }
        public string NotaAeroporto { get; set; } = "";
        public bool Patrimonio { get; set; }
        public List<string> PatrimonioLista { get; set; } = new List<string>();
        public List<string> Avisos { get; set; } = new List<string>();
    }

    /// <summary>Lê um arquivo local *.mapa.json (GeoJSON WGS84) e localiza coordenadas sem internet.</summary>
    public class Mapa
    {
        private class PoligonoMapa
        {
            public string Zona;
            public string Texto;
            public string Codigo;
            public string Nome;
            public List<List<Ponto>> Aneis; // [0] = externo, [1..] = buracos (X=lon, Y=lat)
            public double MinX, MaxX, MinY, MaxY;
        }

        private class EixoMapa
        {
            public string Zona;
            public string Texto;
            public List<List<Ponto>> Linhas;
            public double MinX, MaxX, MinY, MaxY;
        }

        private class PatrimonioMapa
        {
            public string Nivel;
            public string Endereco;
            public double Lon, Lat;
        }

        public string Cidade { get; private set; } = "";
        private string _anoPoligonos = "";
        private string _anoEixos = "";
        private readonly List<PoligonoMapa> _zonas = new List<PoligonoMapa>();
        private readonly List<EixoMapa> _eixos = new List<EixoMapa>();
        private readonly List<PoligonoMapa> _micros = new List<PoligonoMapa>();
        private readonly List<PatrimonioMapa> _patrimonio = new List<PatrimonioMapa>();
        private readonly List<PoligonoMapa> _setoresAeroporto = new List<PoligonoMapa>();

        public static Mapa Ler(string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var mapa = new Mapa
            {
                Cidade = root.TryGetProperty("cidade", out var cid) ? (cid.GetString() ?? "") : ""
            };

            if (root.TryGetProperty("fontes", out var fontes) && fontes.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in fontes.EnumerateArray())
                {
                    var camada = f.TryGetProperty("camada", out var c) ? (c.GetString() ?? "") : "";
                    var data = f.TryGetProperty("data", out var d) ? (d.GetString() ?? "") : "";
                    var ano = data.Length >= 4 ? data.Substring(0, 4) : "";
                    if (camada.Contains("poligonos") && !string.IsNullOrEmpty(ano)) mapa._anoPoligonos = ano;
                    if (camada.Contains("polilines") && !string.IsNullOrEmpty(ano)) mapa._anoEixos = ano;
                }
            }

            if (!root.TryGetProperty("features", out var feats)) return mapa;

            foreach (var f in feats.EnumerateArray())
            {
                if (!f.TryGetProperty("properties", out var props) || !f.TryGetProperty("geometry", out var geom)) continue;
                var tipo = props.TryGetProperty("tipo", out var tp) ? tp.GetString() : "";
                var gTipo = geom.TryGetProperty("type", out var gt) ? gt.GetString() : "";
                if (!geom.TryGetProperty("coordinates", out var coords)) continue;

                switch (tipo)
                {
                    case "zona":
                        var zId = props.TryGetProperty("zona", out var zv) ? (zv.GetString() ?? "") : "";
                        var zTxt = props.TryGetProperty("texto", out var zt) ? (zt.GetString() ?? "") : "";
                        foreach (var aneis in LerPoligonos(gTipo, coords))
                            mapa._zonas.Add(CriarPoligono(aneis, zona: zId, texto: zTxt));
                        break;

                    case "microrregiao":
                        var cod = props.TryGetProperty("codigo", out var cv) ? (cv.GetString() ?? "") : "";
                        var nom = props.TryGetProperty("nome", out var nv) ? (nv.GetString() ?? "") : "";
                        foreach (var aneis in LerPoligonos(gTipo, coords))
                            mapa._micros.Add(CriarPoligono(aneis, codigo: cod, nome: nom));
                        break;

                    case "eixo":
                        var eId = props.TryGetProperty("zona", out var ev) ? (ev.GetString() ?? "") : "";
                        var eTxt = props.TryGetProperty("texto", out var et) ? (et.GetString() ?? "") : "";
                        var linhas = LerLinhas(gTipo, coords);
                        if (linhas.Count > 0)
                            mapa._eixos.Add(CriarEixo(linhas, eId, eTxt));
                        break;

                    case "patrimonio":
                        if (gTipo == "Point" && coords.GetArrayLength() >= 2)
                        {
                            mapa._patrimonio.Add(new PatrimonioMapa
                            {
                                Nivel = props.TryGetProperty("nivel", out var pv) ? (pv.GetString() ?? "") : "",
                                Endereco = props.TryGetProperty("endereco", out var pe) ? (pe.GetString() ?? "") : "",
                                Lon = coords[0].GetDouble(),
                                Lat = coords[1].GetDouble()
                            });
                        }
                        break;

                    case "aeroporto_setor":
                        var setor = props.TryGetProperty("setor", out var sv) ? (sv.GetString() ?? "") : "";
                        foreach (var aneis in LerPoligonos(gTipo, coords))
                            mapa._setoresAeroporto.Add(CriarPoligono(aneis, zona: setor));
                        break;
                }
            }

            return mapa;
        }

        public static List<Mapa> LerPasta(string pasta)
        {
            var mapas = new List<Mapa>();
            if (!Directory.Exists(pasta)) return mapas;
            foreach (var arq in Directory.GetFiles(pasta, "*.mapa.json").OrderBy(a => a, StringComparer.Ordinal))
                mapas.Add(Ler(File.ReadAllText(arq)));
            return mapas;
        }

        /// <summary>Extrai latitude e longitude de uma coordenada digitada ou de um link do Google Maps.</summary>
        public static (bool ok, double lat, double lon, string erro) ParsearCoordenada(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return (false, 0, 0, "Informe a coordenada do lote.");

            var t = texto.Trim();
            if (t.IndexOf("maps.app.goo.gl", StringComparison.OrdinalIgnoreCase) >= 0 ||
                t.IndexOf("goo.gl/maps", StringComparison.OrdinalIgnoreCase) >= 0 ||
                t.IndexOf("g.co/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return (false, 0, 0, "Link curto não traz a coordenada. No Google Maps, clique com o botão direito no lote, copie a coordenada (ex.: -31.7710, -52.3425) e cole aqui.");
            }

            Match m = Regex.Match(t, @"!3d(-?\d+(?:[.,]\d+)?)!4d(-?\d+(?:[.,]\d+)?)");
            if (!m.Success)
                m = Regex.Match(t, @"@(-?\d+(?:[.,]\d+)?),(-?\d+(?:[.,]\d+)?)");
            if (!m.Success)
                m = Regex.Match(t, @"[?&](?:q|ll|query|center)=(-?\d+(?:[.,]\d+)?)(?:,|%2C|\s)+(-?\d+(?:[.,]\d+)?)");
            if (!m.Success)
                m = Regex.Match(t, @"(-?\d+[.,]\d+)\s*[,;\s]\s*(-?\d+[.,]\d+)");

            if (!m.Success)
                return (false, 0, 0, "Não foi possível ler a coordenada. Cole no formato \"-31.7710, -52.3425\" ou o link completo do Google Maps.");

            if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(m.Groups[2].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            {
                return (false, 0, 0, "Coordenada inválida.");
            }

            // Detecta números trocados (longitude no lugar da latitude para o RS/Pelotas).
            if ((lat < -45 && lon > -40 && lon < -25) || (Math.Abs(lat) > 45 && Math.Abs(lon) <= 45))
                return (false, 0, 0, "Os números parecem estar invertidos. Informe primeiro a latitude e depois a longitude (ex.: -31.7710, -52.3425).");

            if (lat < -90 || lat > 90 || lon < -180 || lon > 180)
                return (false, 0, 0, "Coordenada fora dos limites geográficos.");

            return (true, lat, lon, "");
        }

        public ResultadoLocalizacao Localizar(Cidade cidade, double latitude, double longitude)
        {
            var res = new ResultadoLocalizacao { Latitude = latitude, Longitude = longitude };
            var (mLat, mLon) = FatoresMetros(latitude);

            var micro = _micros.FirstOrDefault(m => PontoNoPoligono(longitude, latitude, m));
            var zonasNoPonto = _zonas.Where(z => PontoNoPoligono(longitude, latitude, z)).ToList();

            if (micro == null && zonasNoPonto.Count == 0)
            {
                res.Erro = $"Coordenada fora da área mapeada de {cidade.Nome}.";
                return res;
            }

            res.Ok = true;
            if (micro != null)
            {
                res.Microrregiao = micro.Codigo;
                res.MicrorregiaoNome = micro.Nome;
            }

            // Patrimônio próximo (<= 50 m)
            var pats = new List<(double dist, string texto)>();
            foreach (var p in _patrimonio)
            {
                var d = Math.Sqrt(Math.Pow((p.Lon - longitude) * mLon, 2) + Math.Pow((p.Lat - latitude) * mLat, 2));
                if (d <= 50.0)
                {
                    var end = string.IsNullOrWhiteSpace(p.Endereco) ? "" : $" — {p.Endereco}";
                    pats.Add((d, $"Imóvel inventariado ({p.Nivel}) a {Math.Round(d):0} m{end}"));
                }
            }
            foreach (var p in pats.OrderBy(x => x.dist))
                res.PatrimonioLista.Add(p.texto);
            res.Patrimonio = res.PatrimonioLista.Count > 0;

            // Setores do aeroporto (transição > aproximação/decolagem)
            var setores = _setoresAeroporto.Where(s => PontoNoPoligono(longitude, latitude, s)).Select(s => s.Zona).ToList();
            if (setores.Contains("transicao"))
            {
                res.Aeroporto = true;
                res.Avisos.Add("Junto à pista do aeroporto (área de transição): a altura limite é baixa aqui. Consultar o DECEA/COMAER antes de definir a altura.");
            }
            else if (setores.Contains("aproximacao") || setores.Contains("decolagem"))
            {
                res.Aeroporto = false;
                res.NotaAeroporto = "Na área de aproximação/decolagem do aeroporto. Com até 15 m normalmente fica abaixo da superfície limitadora; confirme se houver grua ou antena alta.";
            }

            // Eixos próximos (faixa de 100 m por padrão ou FaixaEixo da zona)
            var eixosProximos = new List<(EixoMapa eixo, double dist, double faixa)>();
            foreach (var e in _eixos)
            {
                var d = DistanciaEixo(longitude, latitude, e, mLon, mLat);
                var zMeta = cidade.Zonas.FirstOrDefault(z => z.Id == e.Zona);
                var faixa = zMeta?.FaixaEixo ?? 100.0;
                eixosProximos.Add((e, d, faixa));
            }
            var eixosNaFaixa = eixosProximos.Where(x => x.dist <= x.faixa + 0.01).ToList();

            // Prioridade:
            // 1. Áreas especiais (zppc, rururbano, naoCalculada, laranjal — sendo que laranjal_av vence dentro do laranjal)
            var especiais = zonasNoPonto.Where(z => EhEspecial(z.Zona)).ToList();
            var naoCalc = especiais.FirstOrDefault(z => z.Zona == "naoCalculada");
            var outrasEspeciais = especiais.Where(z => z.Zona != "naoCalculada").GroupBy(z => z.Zona).Select(g => g.First()).ToList();

            string zonaEscolhida = "";
            string anoFonte = _anoPoligonos;

            if (naoCalc != null)
            {
                res.NaoCalculada = true;
                res.TextoNaoCalculada = naoCalc.Texto;
                res.Avisos.Add($"O mapa indica \"{naoCalc.Texto}\", mas o plugin ainda não calcula essa zona. Você pode escolher outra zona manualmente se quiser simular.");
            }
            else if (outrasEspeciais.Count > 1)
            {
                res.Opcoes = outrasEspeciais.Select(z => CriarOpcao(cidade, z.Zona, z.Texto)).ToList();
                res.Avisos.Add("Há mais de uma área especial neste ponto. Escolha a zona correta.");
            }
            else if (outrasEspeciais.Count == 1)
            {
                var esp = outrasEspeciais[0];
                if (esp.Zona == "laranjal")
                {
                    var avLaranjal = eixosNaFaixa.Where(x => x.eixo.Zona == "laranjal_av").OrderBy(x => x.dist).FirstOrDefault();
                    if (avLaranjal.eixo != null)
                    {
                        zonaEscolhida = "laranjal_av";
                        res.DistanciaEixo = Math.Round(avLaranjal.dist, 1);
                        anoFonte = _anoEixos;
                    }
                    else
                    {
                        zonaEscolhida = "laranjal";
                    }
                }
                else
                {
                    zonaEscolhida = esp.Zona;
                }
            }
            else
            {
                // 2. Faixa das avenidas (exceto laranjal_av fora do laranjal)
                var avenidas = eixosNaFaixa
                    .Where(x => x.eixo.Zona != "laranjal_av")
                    .GroupBy(x => x.eixo.Zona)
                    .Select(g => g.OrderBy(x => x.dist).First())
                    .ToList();

                if (avenidas.Count > 1)
                {
                    res.Opcoes = avenidas.Select(a => CriarOpcao(cidade, a.eixo.Zona, a.eixo.Texto)).ToList();
                    res.Avisos.Add("O lote está na faixa de mais de uma avenida com regras diferentes. Escolha a zona.");
                }
                else if (avenidas.Count == 1)
                {
                    zonaEscolhida = avenidas[0].eixo.Zona;
                    res.DistanciaEixo = Math.Round(avenidas[0].dist, 1);
                    anoFonte = _anoEixos;
                }
                else
                {
                    // 3. Polígonos de altura (art125, etc.)
                    var pols = zonasNoPonto.Where(z => z.Zona != "geral").GroupBy(z => z.Zona).Select(g => g.First()).ToList();
                    if (pols.Count > 1)
                    {
                        res.Opcoes = pols.Select(z => CriarOpcao(cidade, z.Zona, z.Texto)).ToList();
                        res.Avisos.Add("Há mais de uma zona sobreposta neste ponto. Escolha a zona.");
                    }
                    else if (pols.Count == 1)
                    {
                        zonaEscolhida = pols[0].Zona;
                    }
                    else
                    {
                        // 4. Regra geral
                        zonaEscolhida = "geral";
                    }
                }
            }

            if (!string.IsNullOrEmpty(zonaEscolhida))
            {
                res.Zona = zonaEscolhida;
                var zDef = cidade.Zonas.FirstOrDefault(z => z.Id == zonaEscolhida);
                var ano = string.IsNullOrEmpty(anoFonte) ? "" : $" ({anoFonte})";
                if (zDef != null)
                    res.ZonaTexto = $"{FormatarResumoZona(cidade, zDef)}, pelo mapa da prefeitura{ano}";
            }

            // Aviso de proximidade (< 15 m do limite entre zonas)
            var pertoDeLimite = false;
            foreach (var z in _zonas)
            {
                if (z.Zona == zonaEscolhida) continue;
                if (DistanciaBordaPoligono(longitude, latitude, z, mLon, mLat) < 15.0)
                {
                    pertoDeLimite = true;
                    break;
                }
            }
            if (!pertoDeLimite)
            {
                foreach (var e in eixosProximos)
                {
                    if (Math.Abs(e.dist - e.faixa) < 15.0 && e.eixo.Zona != "laranjal_av")
                    {
                        pertoDeLimite = true;
                        break;
                    }
                }
            }
            if (pertoDeLimite)
                res.Avisos.Add("Lote a menos de 15 m do limite entre zonas. Confira no mapa oficial da prefeitura.");

            return res;
        }

        private static bool EhEspecial(string zona) =>
            zona == "zppc" || zona == "laranjal" || zona == "rururbano" || zona == "naoCalculada";

        private static OpcaoZona CriarOpcao(Cidade cidade, string zonaId, string texto)
        {
            var z = cidade.Zonas.FirstOrDefault(x => x.Id == zonaId);
            return new OpcaoZona { Id = zonaId, Nome = z?.Nome ?? zonaId, Texto = texto };
        }

        private static string FormatarResumoZona(Cidade cidade, Zona z)
        {
            var maxH = z.Regimes
                .Select(id => cidade.Regimes.FirstOrDefault(r => r.Id == id)?.Altura ?? 0)
                .DefaultIfEmpty(0)
                .Max();
            return maxH > 0 ? $"{z.Nome}: até {maxH:0.##} m" : z.Nome;
        }

        private static (double mLat, double mLon) FatoresMetros(double latGraus)
        {
            var rad = latGraus * Math.PI / 180.0;
            var mLat = 111132.92 - 559.82 * Math.Cos(2 * rad) + 1.175 * Math.Cos(4 * rad);
            var mLon = 111412.84 * Math.Cos(rad) - 93.5 * Math.Cos(3 * rad);
            return (mLat, mLon);
        }

        private static List<List<List<Ponto>>> LerPoligonos(string geomType, JsonElement coords)
        {
            var res = new List<List<List<Ponto>>>();
            if (geomType == "Polygon")
                res.Add(LerAneis(coords));
            else if (geomType == "MultiPolygon")
                foreach (var poly in coords.EnumerateArray())
                    res.Add(LerAneis(poly));
            return res;
        }

        private static List<List<Ponto>> LerAneis(JsonElement poly)
        {
            var aneis = new List<List<Ponto>>();
            foreach (var ring in poly.EnumerateArray())
            {
                var pts = new List<Ponto>();
                foreach (var pt in ring.EnumerateArray())
                    pts.Add(new Ponto(pt[0].GetDouble(), pt[1].GetDouble()));
                if (pts.Count >= 3) aneis.Add(pts);
            }
            return aneis;
        }

        private static List<List<Ponto>> LerLinhas(string geomType, JsonElement coords)
        {
            var linhas = new List<List<Ponto>>();
            if (geomType == "LineString")
            {
                var pts = new List<Ponto>();
                foreach (var pt in coords.EnumerateArray())
                    pts.Add(new Ponto(pt[0].GetDouble(), pt[1].GetDouble()));
                if (pts.Count >= 2) linhas.Add(pts);
            }
            else if (geomType == "MultiLineString")
            {
                foreach (var ln in coords.EnumerateArray())
                {
                    var pts = new List<Ponto>();
                    foreach (var pt in ln.EnumerateArray())
                        pts.Add(new Ponto(pt[0].GetDouble(), pt[1].GetDouble()));
                    if (pts.Count >= 2) linhas.Add(pts);
                }
            }
            return linhas;
        }

        private static PoligonoMapa CriarPoligono(List<List<Ponto>> aneis, string zona = "", string texto = "", string codigo = "", string nome = "")
        {
            var ext = aneis[0];
            return new PoligonoMapa
            {
                Zona = zona, Texto = texto, Codigo = codigo, Nome = nome, Aneis = aneis,
                MinX = ext.Min(p => p.X), MaxX = ext.Max(p => p.X),
                MinY = ext.Min(p => p.Y), MaxY = ext.Max(p => p.Y)
            };
        }

        private static EixoMapa CriarEixo(List<List<Ponto>> linhas, string zona, string texto)
        {
            var todos = linhas.SelectMany(l => l).ToList();
            return new EixoMapa
            {
                Zona = zona, Texto = texto, Linhas = linhas,
                MinX = todos.Min(p => p.X), MaxX = todos.Max(p => p.X),
                MinY = todos.Min(p => p.Y), MaxY = todos.Max(p => p.Y)
            };
        }

        private static bool PontoNoPoligono(double lon, double lat, PoligonoMapa p)
        {
            if (lon < p.MinX || lon > p.MaxX || lat < p.MinY || lat > p.MaxY || p.Aneis.Count == 0)
                return false;
            if (!PontoNoAnel(lon, lat, p.Aneis[0])) return false;
            for (var i = 1; i < p.Aneis.Count; i++)
                if (PontoNoAnel(lon, lat, p.Aneis[i])) return false;
            return true;
        }

        private static bool PontoNoAnel(double x, double y, List<Ponto> ring)
        {
            var dentro = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                if ((ring[i].Y > y) != (ring[j].Y > y) &&
                    x < (ring[j].X - ring[i].X) * (y - ring[i].Y) / (ring[j].Y - ring[i].Y) + ring[i].X)
                    dentro = !dentro;
            }
            return dentro;
        }

        private static double DistanciaSegmentoMetros(double lon, double lat, Ponto a, Ponto b, double mLon, double mLat)
        {
            double ax = (a.X - lon) * mLon, ay = (a.Y - lat) * mLat;
            double bx = (b.X - lon) * mLon, by = (b.Y - lat) * mLat;
            double dx = bx - ax, dy = by - ay;
            var len2 = dx * dx + dy * dy;
            if (len2 <= 1e-12) return Math.Sqrt(ax * ax + ay * ay);
            var t = Math.Max(0, Math.Min(1, -(ax * dx + ay * dy) / len2));
            return Math.Sqrt((ax + t * dx) * (ax + t * dx) + (ay + t * dy) * (ay + t * dy));
        }

        private static double DistanciaEixo(double lon, double lat, EixoMapa e, double mLon, double mLat)
        {
            var folgaLon = 250.0 / mLon;
            var folgaLat = 250.0 / mLat;
            if (lon < e.MinX - folgaLon || lon > e.MaxX + folgaLon || lat < e.MinY - folgaLat || lat > e.MaxY + folgaLat)
                return double.MaxValue;

            var min = double.MaxValue;
            foreach (var ln in e.Linhas)
                for (var i = 0; i < ln.Count - 1; i++)
                    min = Math.Min(min, DistanciaSegmentoMetros(lon, lat, ln[i], ln[i + 1], mLon, mLat));
            return min;
        }

        private static double DistanciaBordaPoligono(double lon, double lat, PoligonoMapa p, double mLon, double mLat)
        {
            var folgaLon = 20.0 / mLon;
            var folgaLat = 20.0 / mLat;
            if (lon < p.MinX - folgaLon || lon > p.MaxX + folgaLon || lat < p.MinY - folgaLat || lat > p.MaxY + folgaLat)
                return double.MaxValue;

            var min = double.MaxValue;
            foreach (var anel in p.Aneis)
                for (var i = 0; i < anel.Count; i++)
                    min = Math.Min(min, DistanciaSegmentoMetros(lon, lat, anel[i], anel[(i + 1) % anel.Count], mLon, mLat));
            return min;
        }
    }
}
