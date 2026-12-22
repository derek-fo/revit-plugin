#!/usr/bin/env python3
"""
Gera cidades/pelotas.mapa.json a partir dos serviços públicos do GeoPelotas (ArcGIS REST).
Rodado à mão pelo desenvolvedor. O plugin Prancheta nunca acessa a internet.
"""

import datetime
import html
import json
import math
import os
import re
import urllib.request

BASE = "https://services7.arcgis.com/eZCVR8OCOrxMQJ75/arcgis/rest/services"
SAIDA = os.path.normpath(
    os.path.join(os.path.dirname(__file__), "..", "cidades", "pelotas.mapa.json")
)

ZONAS_POLIGONOS = {
    "Até 20 metros (2)": "art125",
    "AEIAC/ZPPC - até 10 metros (4); até 13 metros (5)": "zppc",
    "Região Adminstrativa Laranjal - até 7 metros (16)": "laranjal",
    "Rururbano - até 7 metros (18)": "rururbano",
    "Até 10 metros (1)": "geral",
}

ZONAS_EIXOS = {
    "Até 20 metros (2)": "art125a",
    "Até 25 metros (3)": "art126",
    "Até 13 metros (17)": "laranjal_av",
}


def baixar_json(url: str) -> dict:
    with urllib.request.urlopen(url, timeout=60) as r:
        return json.loads(r.read().decode("utf-8"))


def baixar_camada(camada: str, out_fields: str) -> tuple[dict, list[dict]]:
    meta = baixar_json(f"{BASE}/{camada}/FeatureServer/0?f=json")
    features = []
    offset = 0
    while True:
        url = (
            f"{BASE}/{camada}/FeatureServer/0/query"
            f"?where=1%3D1&outFields={out_fields}&returnGeometry=true"
            f"&outSR=4326&resultOffset={offset}&f=geojson"
        )
        lote = baixar_json(url)
        novas = lote.get("features", [])
        features.extend(novas)
        if not lote.get("properties", {}).get("exceededTransferLimit") and len(novas) < 1000:
            break
        if not novas:
            break
        offset += len(novas)
    return meta, features


def arredondar_coords(obj):
    if isinstance(obj, list):
        if obj and isinstance(obj[0], (int, float)):
            return [round(obj[0], 6), round(obj[1], 6)]
        return [arredondar_coords(x) for x in obj]
    return obj


def limpar_html(texto: str) -> str:
    if not texto:
        return ""
    sem_tags = re.sub(r"<[^>]+>", " ", texto)
    return re.sub(r"\s+", " ", html.unescape(sem_tags)).strip()


def data_camada(meta: dict) -> str:
    ts = (meta.get("editingInfo") or {}).get("lastEditDate")
    if isinstance(ts, (int, float)) and ts > 0:
        return datetime.datetime.fromtimestamp(ts / 1000, datetime.timezone.utc).strftime("%Y-%m-%d")
    return ""


def extrair_linhas(geom: dict) -> list[list[list[float]]]:
    if not geom or not geom.get("coordinates"):
        return []
    if geom["type"] == "LineString":
        return [geom["coordinates"]]
    if geom["type"] == "MultiLineString":
        return list(geom["coordinates"])
    return []


def envoltoria_convexa(pts: list[list[float]]) -> list[list[float]]:
    unicos = sorted({(round(p[0], 6), round(p[1], 6)) for p in pts})
    if len(unicos) < 3:
        return []

    def cruz(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower, upper = [], []
    for p in unicos:
        while len(lower) >= 2 and cruz(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(unicos):
        while len(upper) >= 2 and cruz(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    anel = [[p[0], p[1]] for p in (lower[:-1] + upper[:-1])]
    if anel and anel[0] != anel[-1]:
        anel.append(anel[0])
    return anel


def eixo_principal(pts: list[list[float]]) -> tuple[float, float, float, float, float]:
    unicos = list({(p[0], p[1]) for p in pts})
    cx = sum(p[0] for p in unicos) / len(unicos)
    cy = sum(p[1] for p in unicos) / len(unicos)
    cos_lat = math.cos(math.radians(cy))
    sxx = sxy = syy = 0.0
    for x, y in unicos:
        dx = (x - cx) * cos_lat
        dy = y - cy
        sxx += dx * dx
        sxy += dx * dy
        syy += dy * dy
    ang = 0.5 * math.atan2(2 * sxy, sxx - syy)
    return cx, cy, cos_lat, math.cos(ang), math.sin(ang)


def montar_feature(geom: dict, props: dict) -> dict | None:
    if not geom or not geom.get("coordinates"):
        return None
    return {
        "type": "Feature",
        "geometry": {
            "type": geom["type"],
            "coordinates": arredondar_coords(geom["coordinates"]),
        },
        "properties": props,
    }


def main():
    features = []
    fontes = []

    def registrar_fonte(camada: str, meta: dict):
        fontes.append(
            {
                "camada": camada,
                "url": f"{BASE}/{camada}/FeatureServer/0",
                "data": data_camada(meta),
            }
        )

    # 1. Zonas em polígono (3pd_alturas_poligonos)
    meta, feats = baixar_camada("3pd_alturas_poligonos", "Alturas,Shape__Area")
    registrar_fonte("3pd_alturas_poligonos", meta)
    for f in feats:
        props = f.get("properties") or {}
        if (props.get("Shape__Area") or 0) <= 0:
            continue
        texto = (props.get("Alturas") or "").strip()
        zona = ZONAS_POLIGONOS.get(texto, "naoCalculada")
        item = montar_feature(f.get("geometry"), {"tipo": "zona", "zona": zona, "texto": texto})
        if item:
            features.append(item)

    # 2. Eixos de avenidas (3pd_alturas_polilines)
    meta, feats = baixar_camada("3pd_alturas_polilines", "Altura")
    registrar_fonte("3pd_alturas_polilines", meta)
    for f in feats:
        props = f.get("properties") or {}
        texto = (props.get("Altura") or "").strip()
        zona = ZONAS_EIXOS.get(texto)
        if not zona:
            continue
        item = montar_feature(f.get("geometry"), {"tipo": "eixo", "zona": zona, "texto": texto})
        if item:
            features.append(item)

    # 3. Microrregiões (micro_regioes)
    meta, feats = baixar_camada("micro_regioes", "CODMICRO,NOMEMICRO")
    registrar_fonte("micro_regioes", meta)
    for f in feats:
        props = f.get("properties") or {}
        codigo = (props.get("CODMICRO") or "").strip()
        nome = (props.get("NOMEMICRO") or "").strip()
        item = montar_feature(f.get("geometry"), {"tipo": "microrregiao", "codigo": codigo, "nome": nome})
        if item:
            features.append(item)

    # 4. Patrimônio (níveis 1, 2, 3 e tombados)
    for camada, nivel_padrao in [
        ("patrimonio_nivel1", "nível 1"),
        ("patrimonio_nivel2", "nível 2"),
        ("patrimonio_nivel3", "nível 3"),
    ]:
        meta, feats = baixar_camada(camada, "LOGRADOURO,NUMERO,COMPL,NIVEL")
        registrar_fonte(camada, meta)
        for f in feats:
            props = f.get("properties") or {}
            logr = (props.get("LOGRADOURO") or "").strip()
            num = props.get("NUMERO")
            compl = (props.get("COMPL") or "").strip()
            endereco = logr
            if num not in (None, "", 0):
                endereco = f"{endereco}, {num}".strip(", ")
            if compl:
                endereco = f"{endereco} ({compl})"
            nivel = (props.get("NIVEL") or nivel_padrao).strip().lower().replace("nivel", "nível")
            item = montar_feature(f.get("geometry"), {"tipo": "patrimonio", "nivel": nivel, "endereco": endereco})
            if item:
                features.append(item)

    meta, feats = baixar_camada("patrimonio_tombados_apres", "name,description")
    registrar_fonte("patrimonio_tombados_apres", meta)
    for f in feats:
        props = f.get("properties") or {}
        endereco = limpar_html(props.get("name") or "")
        desc = limpar_html(props.get("description") or "")
        nivel = "tombado" if not desc else f"tombado ({desc})"
        item = montar_feature(f.get("geometry"), {"tipo": "patrimonio", "nivel": nivel, "endereco": endereco})
        if item:
            features.append(item)

    # 5. Aeroporto (setores em polígono: transição, aproximação e decolagem)
    meta, feats = baixar_camada("cone_aeroporto", "descr")
    registrar_fonte("cone_aeroporto", meta)
    linhas_transicao = []
    linhas_aproximacao = []
    linhas_decolagem = []
    for f in feats:
        props = f.get("properties") or {}
        descr = (props.get("descr") or "").strip().lower()
        linhas = extrair_linhas(f.get("geometry"))
        if not linhas:
            continue
        if "transi" in descr:
            linhas_transicao.extend(linhas)
        elif "aproxima" in descr:
            linhas_aproximacao.extend(linhas)
        elif "decolagem" in descr:
            linhas_decolagem.extend(linhas)

    pts_transicao = [p for ln in linhas_transicao for p in ln]
    if len(pts_transicao) >= 3:
        anel_tr = envoltoria_convexa(pts_transicao)
        if anel_tr:
            features.append(
                {
                    "type": "Feature",
                    "geometry": {"type": "Polygon", "coordinates": [anel_tr]},
                    "properties": {"tipo": "aeroporto_setor", "setor": "transicao"},
                }
            )
        cx, cy, cos_lat, ux, uy = eixo_principal(pts_transicao)
        for setor_nome, grupo_linhas in [
            ("aproximacao", linhas_aproximacao),
            ("decolagem", linhas_decolagem),
        ]:
            lados = {True: [], False: []}
            for ln in grupo_linhas:
                mx = sum(p[0] for p in ln) / len(ln)
                my = sum(p[1] for p in ln) / len(ln)
                proj = ((mx - cx) * cos_lat) * ux + (my - cy) * uy
                lados[proj >= 0].extend(ln)
            for pts_grupo in lados.values():
                if len(pts_grupo) >= 3:
                    anel = envoltoria_convexa(pts_grupo)
                    if anel:
                        features.append(
                            {
                                "type": "Feature",
                                "geometry": {"type": "Polygon", "coordinates": [anel]},
                                "properties": {"tipo": "aeroporto_setor", "setor": setor_nome},
                            }
                        )

    saida = {
        "type": "FeatureCollection",
        "cidade": "pelotas",
        "geradoEm": datetime.datetime.now().strftime("%Y-%m-%d"),
        "fontes": fontes,
        "features": features,
    }

    os.makedirs(os.path.dirname(SAIDA), exist_ok=True)
    with open(SAIDA, "w", encoding="utf-8") as fp:
        json.dump(saida, fp, ensure_ascii=False, separators=(",", ":"))

    tamanho_kb = os.path.getsize(SAIDA) / 1024
    print(f"Gerado {SAIDA} ({len(features)} feições, {tamanho_kb:.1f} KB)")


if __name__ == "__main__":
    main()
