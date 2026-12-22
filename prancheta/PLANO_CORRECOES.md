# Plano: correções da viabilidade

| Item | Valor |
|---|---|
| Situação | Plano. Nada implementado |
| Data | 21/12/2026 |
| Base | Branch `quadro`, depois do commit do Passo 2 do `PLANO_QUADRO.md` |
| Quadro de áreas | Fica parado no Passo 2 até estas correções terminarem |

Um passo por vez, na ordem. Ao fim de cada um, parar e esperar o aceite do arquiteto.

## Decisões do arquiteto (21/12/2026)

1. A janela abre sempre com um estudo novo. O estudo gravado no projeto só volta por um botão.
2. A zona e a microrregião são sugeridas pela coordenada do lote.
3. O plugin não depende do GeoPelotas. Cada cidade tem o seu arquivo de mapa, opcional.
4. Uso: entra a opção "Misto", além da "Misto, com comércio no térreo".
5. Saem os checkboxes de aeroporto e de imóvel inventariado. A coordenada responde.
6. As fontes (artigos) saem do lado das informações.
7. A área permeável aparece na tabela de resultados.
8. Saem os três blocos de texto do fim da tela.
9. O volume é separado por pavimento, todos iguais, no limite dos recuos.
10. Taxa de ocupação ultrapassada: mensagem em vermelho.

---

## Passo 1: tela

1. **Campos alinhados.** O rótulo "Área do terreno (R.I.)" quebra em duas linhas e desalinha a "Microrregião". Encurtar para "Área (R.I.)" e alinhar os campos da classe `.par` pela caixa de texto, para não repetir o problema com outro rótulo.
2. **Uso.** Opções: Residencial, Residencial unifamiliar (casa), Misto, "Misto, com comércio no térreo" e Comercial.
   - `misto` continua sendo o de comércio no térreo, para não mudar o que já foi gravado.
   - Novo id `misto_geral` para "Misto": térreo de 3,00 m como os demais pavimentos, sem fachada ativa, e elevador pela mesma regra do misto atual. No quadro, os dois aparecem como "Misto".
3. **Fontes.** Tirar a coluna do artigo da tabela e o artigo dos avisos e dos cenários descartados. **Os artigos continuam no motor**: o quadro de áreas usa.
4. **Blocos do fim.** Tirar da tela os três: "A lei garante ou exige", "Depende de análise da prefeitura" e "Falta confirmar". As observações continuam no motor. Os avisos do topo, como a diferença entre a matrícula e a área marcada, ficam.
5. **Linhas novas na tabela** (em `Passos`):
   - "Área permeável mínima": conta `0,2 × 800`, resultado `160,00 m²`, com 2 casas;
   - "Elevador": obrigatório ou não obrigatório;
   - "Rampa acessível até o térreo": só com o térreo acima da calçada, com o comprimento a 8,33 %.
6. **Taxa de ocupação ultrapassada.** Quando a projeção pelos recuos passa do limite (`LimitadoPelaTaxa`), mostrar em vermelho, perto do título do cenário:
   > Taxa de ocupação ultrapassada: 76,7 % (máximo 70 %). Reduza 30 m² da projeção.
   - Percentual = `ProjecaoPelosRecuos / AreaTerreno`. Excesso = `ProjecaoPelosRecuos − Projecao`.
   - O limite vale por lote. Com lotes separados, dizer qual lote passou, porque o percentual do conjunto pode enganar.
   - Substitui o texto atual "O prédio pode ocupar até…".
   - A área construída continua calculada com a taxa permitida.
   - O motor entrega a mensagem pronta, para a tela e o Revit mostrarem o mesmo texto.

**Testes:** lote 15 × 30 em `h10` dá 76,7 % e 30 m² de excesso; um lote que respeita a taxa não gera mensagem; área permeável; `misto_geral` com térreo de 3,00 m e sem fachada ativa.

**Pronto quando:** os testes passam e o arquiteto confere a tela.

---

## Passo 2: estudo novo e "Continuar o estudo deste projeto"

1. Tirar o `localStorage`. Apagar a chave antiga `prancheta.viabilidade` na abertura.
2. A janela abre com testada, profundidade, largura do logradouro, área e microrregião vazias. Zona em "Escolha a zona". Piso do térreo em 0 e uso residencial.
3. Campos vazios numa janela recém-aberta não são erro. Mostrar uma orientação curta ("Informe a localização e as medidas do lote"), e os erros só depois que a pessoa começar a preencher.
4. Se o projeto tiver estudo gravado (`EstudoGravado.Ler`), mostrar no topo: regime, data e o botão **"Continuar o estudo deste projeto"**. Nada é carregado sem o clique.
5. Ao continuar:
   - preencher todos os campos a partir da `Entrada` gravada, inclusive lote irregular;
   - recuperar a posição do lote a partir do `LoteMundo`, para desenhar sem marcar os cantos de novo;
   - selecionar o mesmo cenário, se ele ainda existir.
6. Se o projeto ativo mudar com a janela aberta, o botão passa a valer para o novo projeto. O que já foi digitado não é apagado.

**Pronto quando:** abrir a janela em dois projetos nunca mostra os dados de um no outro, e continuar o estudo depois de reabrir o Revit redesenha no mesmo lugar.

---

## Passo 3: volume por pavimento

1. **Motor:** nova lista `Blocos` no cenário, um item por pavimento e por lote: nome, contorno, base e altura.
   - Nomes: "Térreo", "2º pavimento", "3º pavimento"…
   - O primeiro tem `AlturaTerreo` e os demais, `AlturaTipo`. A base do primeiro é `CotaTerreo`.
   - Contorno igual em todos, no limite dos recuos.
   - `Volumes` continua existindo como a envoltória, usada nos desenhos da tela.
2. **Revit:** um `DirectShape` por bloco, com o nome do pavimento e a mesma marca de hoje, para que "Desenhar" substitua só o que é do plugin.
   - Com lotes separados, incluir o lote no nome: "Lote 1 - Térreo".
   - Manter a transparência atual em todos.
   - As arestas entre os pavimentos precisam aparecer na vista 3D.
3. **Altura máxima:** se sobrar mais de 5 cm entre o topo do último pavimento e a altura do regime, desenhar só as arestas do contorno nessa altura, num elemento "Altura máxima". Sem sólido.
   - Os pavimentos podem passar da altura do regime dentro da folga do térreo, que o motor já aceita. Nesse caso não cortar o último e não desenhar o contorno.
4. **Mensagem ao desenhar:** número de pavimentos e, se for o caso, o texto da taxa de ocupação ultrapassada.

**Testes:** `h13` residencial com 4 blocos de 3 m e sobra de 1 m; misto com térreo de 3,80 m; térreo a +0,50 m; lotes separados.

**Pronto quando:** no Revit, cada pavimento é selecionado e ocultado sozinho, e desenhar de novo não duplica nada.

---

## Passo 4: arquivo de mapa da cidade

O motor lê um arquivo de mapa em formato próprio, sem saber de onde ele veio. O GeoPelotas é só a fonte usada para gerar o de Pelotas.

1. **Arquivo** `cidades/pelotas.mapa.json`, em GeoJSON (WGS84), com fonte e data de cada camada. Cada item tem um `tipo`:

| Tipo | Geometria | Dados |
|---|---|---|
| `zona` | polígono | id da zona no `pelotas.json`, ou `naoCalculada`, e o texto do mapa |
| `eixo` | linha | id da zona da avenida |
| `microrregiao` | polígono | código e nome |
| `patrimonio` | ponto | nível ou tombado, e endereço |
| `aeroporto` | ver item 4 | descrição |

2. **Gerador** em `ferramentas/`, rodado à mão pelo desenvolvedor. O plugin nunca acessa a internet. Fonte:
   `https://services7.arcgis.com/eZCVR8OCOrxMQJ75/arcgis/rest/services/<camada>/FeatureServer/0/query`
   Conferir se o portal impõe condições de uso, porque o repositório é público. Baixar só os campos da tabela acima.

3. **De onde sai cada zona** (`3pd_alturas_poligonos` e `3pd_alturas_polilines`). Proposta a conferir com o PDF "U14 - ALTURAS" antes de usar:

| Texto da camada | Zona |
|---|---|
| Polígono "Até 20 metros (2)" | `art125` |
| Linha "Até 20 metros (2)" | `art125a` |
| Linha "Até 25 metros (3)" | `art126` |
| Linha "Até 13 metros (17)" | `laranjal_av` |
| "Laranjal - até 7 metros (16)" | `laranjal` |
| "Rururbano - até 7 metros (18)" | `rururbano` |
| "AEIAC/ZPPC (4) (5)" | `zppc` |
| Polígonos "Até 10 metros (1)" e "Até 25 metros (3)" | perguntar ao arquiteto |
| Zona Norte, Cohab Fragata, Tablada e Areal, FEICs, Parque Linear da Domingos de Almeida, industriais | `naoCalculada` |
| Nenhum polígono, mas dentro de uma microrregião | `geral` |

4. **Aeroporto.** A camada `cone_aeroporto` tem 117 **linhas**, e as que foram vistas são curvas de ruído, não limites de altura. Olhar todas as descrições e o mapa público "Obstáculos Aeroporto" antes de decidir o que serve. Se nada definir uma área com segurança, parar e perguntar ao arquiteto.

5. **Patrimônio.** São pontos (`patrimonio_nivel1`, `2`, `3` e `patrimonio_tombados_apres`), não lotes. Só dá para dizer que há um imóvel listado a tantos metros.

**Pronto quando:** o arquivo é gerado, entra no instalador e o arquiteto aprovou a tabela do item 3.

---

## Passo 5: localização na janela

1. **Campo "Localização"**, o primeiro do formulário, com a ajuda "No Google Maps, clique com o botão direito no lote, copie a coordenada e cole aqui" e um botão que abre o Google Maps no navegador, sem enviar nada do projeto.
   - Aceitar `-31.7710, -52.3425` e links que tenham a coordenada no endereço.
   - Link curto não traz a coordenada: explicar e pedir a coordenada.
   - Coordenada fora de Pelotas ou com os números trocados: mensagem clara.
2. **Motor:** `Localizar(mapa, latitude, longitude)`, sem Revit e sem internet, com testes. Devolve zona, microrregião, distância ao eixo, patrimônio, aeroporto e avisos.
   - Prioridade: áreas especiais; depois a faixa das avenidas (100 m, `faixaEixo`); depois os polígonos de altura; por fim a regra geral.
   - Zonas sobrepostas fora dessa ordem: não escolher, mostrar as opções.
3. **Na tela:**
   - preencher zona, microrregião e distância ao eixo, com a frase "Laranjal: até 7 m, pelo mapa da prefeitura (2020)". A pessoa pode trocar;
   - a menos de 15 m do limite entre zonas, avisar;
   - `naoCalculada`: dizer o que o mapa indica e que o plugin ainda não calcula essa zona. **Não aplicar a regra geral.** A pessoa ainda pode escolher uma zona à mão, com o aviso mantido;
   - patrimônio: "Imóvel inventariado (nível 2) a 12 m", para pontos a até 50 m;
   - sem coordenada: "Patrimônio e aeroporto: não verificados".
4. **Tirar os checkboxes** de aeroporto e de inventariado. "Esquina" e "Atravessa o quarteirão" ficam, porque mudam os recuos do lote retangular.
5. Gravar a coordenada junto com o estudo.
6. **Cidade sem mapa:** o campo não aparece e a zona é escolhida na lista, com uma explicação curta de cada uma e o link do mapa oficial.

**Testes:** centro (−31.7710, −52.3425) → `zppc`, CE.3.3; Laranjal (−31.7690, −52.2300) → `laranjal`, LA.3.4; Três Vendas (−31.7300, −52.3420) → sem polígono de altura, TV.7.1, e zona conforme a distância às avenidas; ponto fora da cidade; cidade sem mapa.

**Pronto quando:** o arquiteto confere no mapa oficial pelo menos cinco lotes que conhece.

---

## Para depois

- **Centro histórico:** no Primeiro e no Segundo Loteamentos a ocupação pode ser de 100 % até 4 m de altura (PD, art. 152). O plugin usa 70 % em tudo. Com os pavimentos separados, dá para calcular o térreo à parte, mas antes é preciso confirmar na lei como isso convive com o recuo de fundos.
- **Zonas `naoCalculada`:** cada uma exige ler os artigos dela.
- Clicar num mapa dentro da janela, em vez de colar a coordenada.
- Contorno do lote a partir do cadastro da prefeitura.
