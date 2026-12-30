# Plano: quadro de áreas do estudo de viabilidade

O plugin monta o quadro da prancha de situação (situação e localização), que a Prefeitura de Pelotas pede. Os limites vêm do cálculo da viabilidade e os valores do projeto vêm do modelo. Assim o quadro deixa de ser feito à mão com linhas e textos, e a área deixa de ser medida com hachura temporária.

| Item | Valor |
|---|---|
| Situação | Passos 1 e 2 prontos. Passo 3 validado em projeto real; Passo 4 testado em casa real (área construída conferida). Próximo: Passo 5 |
| Data | 18/12/2026 |
| Base | `main` (`de9d61b`): viabilidade 0.2.1 + piso acabado do térreo |

Implemente **um passo por vez**, na ordem. Cada passo tem um critério de pronto conferível. Não comece o seguinte antes de o anterior estar aceito.

---

## Decisões do arquiteto (18/12/2026)

| Assunto | Decisão |
|---|---|
| Recuo lateral e de fundos | Calculado com a **altura do regime**, não com a altura final: 0,4 × 13 / 2 = 2,60 m. O plugin já faz assim. O quadro mostra a conta e o artigo, porque os projetos de referência usaram a altura final (2,98 m e 3,10 m) e o analista pode estranhar |
| Taxa de ocupação máxima | 70 %, como no `pelotas.json` |
| Balanço | **1/20 da largura do logradouro**, Código de Obras, art. 132 |
| Índice de aproveitamento | Sem máximo em Pelotas. Aparece só o do projeto, informativo. O subsolo entra na conta |
| Altura | Mostrar a máxima com as folgas (13 + 10 % + 5 %) e a altura final até o topo da platibanda, para provar que não passou |
| Área construída | **Planos de área** do Revit, no lugar da hachura temporária, pela **face externa** das paredes. Área técnica **coberta** entra só no térreo e nos pavimentos; casa de máquinas e reservatório superior não |
| Área permeável | Pisos de grama ou regiões hachuradas, escolhidos por tipo |
| Programa (unidades, vagas) | **Fora do quadro do EV.** No Projeto legal (somente Multifamiliar), os grupos "Unidades" e "Vagas" entram ao final do quadro quando preenchidos na janela do Projeto legal e atualizado o quadro |
| Uso do solo | Só o uso pensado: residencial, comercial ou misto |
| O quadro | Desenhado pelo plugin. Nada de linhas e textos manuais |

---

## 0. Regras do projeto que este módulo segue

1. **A conta fica fora do Revit.** Limites, folgas, balanço, união de contornos e agrupamento de pavimentos vão para `Prancheta.Regras` e são testados em `testes/`.
2. **A API do Revit só é chamada dentro de um comando ou `ExternalEvent`.**
3. **O plugin só apaga o que ele mesmo criou.** Os planos de área, as linhas de contorno e a vista do quadro levam marca de Extensible Storage.
4. **Os números legais ficam em `cidades/pelotas.json`**, com o artigo de cada um.
5. **O que o plugin não consegue medir vira aviso no quadro** ("não medido"), nunca um número inventado.

---

## O quadro proposto

Revisado em 24/12/2026 para seguir **o padrão de prancha do escritório**, medido em um PDF do Revit guardado fora do repositório. Substitui a tabela anterior de limite e projeto lado a lado.

| Grupo | Linha | Valor |
|---|---|---|
| **QUADRO DE ÁREAS** (título, largura toda) | | |
| Área do terreno | (grupo ocupa as duas colunas) | **R.I.** |
| Área de projeção | (grupo ocupa as duas colunas) | **área** |
| Área construída | Uma linha por pavimento ou grupo: "Subsolo (x2)", "Térreo", "Pavimento tipo (x7)" | área |
| | **Total** | **soma** |
| Taxa de ocupação | Máxima | "70,00 % (560,00 m²)" |
| | **Existente** | **"55,00 % (440,00 m²)"** |
| Índice de aproveitamento | (grupo ocupa as duas colunas) | total ÷ terreno |
| Coeficiente de permeabilidade | Mínimo | "20,00 % (160,00 m²)" |
| | **Existente** | **"25,00 % (200,00 m²)"** |
| Altura | Máxima | "13,00 + 1,30 + 0,65 = 14,95 m" |
| | **Existente** | **altura medida** |
| Recuos | Frontal | 4,00 m |
| | Lateral e fundos | "(0,4 x 13,00 / 2) = 2,60 m" |
| Microrregião | (grupo ocupa as duas colunas) | informada |
| Uso do solo | (grupo ocupa as duas colunas) | uso |
| Unidades _(só Multifamiliar, com total preenchido)_ | Privativas | informado |
| | PcD mínimo | 3 % arredondado para cima (critério do escritório, sem artigo) |
| | PcD existente | informado ou "—" |
| Vagas _(só Multifamiliar, com total preenchido)_ | Total | informado |
| | PcD | informado ou "—" |

- **Contas aparecem; artigos da lei não.** Os artigos ficam no relatório.
- **Unidades e Vagas (Multifamiliar):** cada grupo só aparece quando o tipo salvo no Projeto legal for Multifamiliar e o respectivo total estiver preenchido; PcD vazio sai como `"—"` (nunca como `"0"`). Sem esses dados, inclusive no EV, o quadro fica igual ao padrão acima. O percentual de PcD mínimo (`3 %`, `"conferidoNaLei": false`, fonte `"critério do escritório"`) vem de `cidades/pelotas.projeto-legal.json`, calculado em aritmética inteira sem erro de ponto flutuante e sem citar artigo. Ao rodar **"Atualizar quadro"**, as linhas entram mantendo posição, largura do selo, estilo, nomes personalizados e valores editados à mão.
- **Recuos** mostram só o exigido. Laterais e fundos diferentes viram duas linhas, com "isento" quando for 0.
- **Linhas opcionais**, escolhidas na janela de estilo e gravadas no projeto. Ligadas: taxa de ocupação, índice de aproveitamento e altura. Desligadas: testada, zona e regime, balanço máximo.
- Agrupamento escrito como "(x7)".

### Formato (medidas no papel)

| Item | Medida |
|---|---|
| Largura total | **igual à do selo, sempre fixa**. Padrão 170 mm, editável e gravada no projeto |
| Colunas | 38 / 45 / 87 mm, com texto de até 1 mm a menos que a coluna. Se a largura mudar, na mesma proporção. "permeabilidade" e "Pavimento tipo (x7)" têm de caber sem quebrar em 3,5 mm |
| Altura da linha | 10 mm com uma linha de texto. Texto longo quebra, e a linha cresce só na altura |
| Texto | 3,5 mm, centralizado na horizontal e na vertical |
| Negrito | valores de terreno e projeção; "Total" e "Existente" com os seus valores |
| Título | 3 mm, negrito |
| Linhas | finas, de 0,1 mm |
| Células unidas | grupo na vertical; grupo + linha quando não há subitens |

---

## Passo 1: limites no motor (`Prancheta.Regras`)

O cálculo já tem quase tudo. Falta organizar e acrescentar duas coisas.

1. **Altura máxima com as folgas, como conta.** Hoje o motor usa `FolgaTerreo` (10 %) e `FolgaSoleira` (5 %) por dentro. Expor no cenário:
   - altura do regime (13,00);
   - cada folga em metros (1,30 e 0,65), com o artigo;
   - a altura física máxima (14,95). Já existe como `AlturaFisicaMaxima`: conferir se é a mesma soma.
2. **Balanço máximo.** `balanço = L / 20`, com o artigo em `pelotas.json` (`"balanco": { "divisor": 20, "artigo": "Código de Obras, art. 132" }`).
   - `L` vem de `Entrada.LarguraVia`, a largura do logradouro informada na janela (18 m no lote de referência). Conferir se o rótulo do campo deixa claro que é o logradouro inteiro, de alinhamento a alinhamento, e não só a pista.
   - Entra também em `Passos`, com a conta.
3. **Recuo com a conta escrita.** O passo "Recuos laterais e de fundos" já mostra `0,4 × 13 / 2`. O quadro reaproveita o mesmo texto, para os dois saírem iguais.
4. **Um objeto `Limites` por cenário**, com o que o quadro precisa: TO máxima, permeabilidade mínima, altura (regime, folgas e total), recuo frontal, recuo lateral e de fundos, balanço, zona e regime com o artigo. O quadro lê só daqui.

**Testes:** lote de referência (800,00 m², h13) dá 14,95 m, 2,60 m e TO de 70 %. Com logradouro de 18 m, o balanço é 0,90 m.

**Pronto quando:** `dotnet run` em `testes/` passa e o cálculo mostra o passo do balanço.

---

## Passo 2: dados do terreno e guardar o estudo no projeto

1. **Campos novos na janela da viabilidade:**
   - **Área do terreno (R.I.)**: a da matrícula. É a que vai para o quadro. Se diferir mais de 1 % da área marcada ou calculada, mostrar um aviso, sem bloquear;
   - **Microrregião**: texto livre;
   - **Uso**: residencial, comercial ou misto. Hoje `Entrada.Uso` tem "multifamiliar". Mapear os nomes sem quebrar o cálculo.
2. **Guardar o estudo no projeto.** Hoje o resultado só existe enquanto a janela está aberta. O quadro é atualizado dias depois, em outra sessão. Por isso, ao desenhar a envoltória, gravar em Extensible Storage, na `ProjectInformation`:
   - a `Entrada` e o `Limites` do cenário escolhido, em JSON (`string`);
   - a data e a versão do plugin.
   Um estudo por projeto: o novo substitui o anterior.

**Pronto quando:** desenhar, salvar, fechar e abrir o projeto, e os limites continuam lá. O botão do Passo 5 consegue lê-los sem abrir a viabilidade.

---

## Passo 3: planos de área (substitui a hachura)

Revisado em 22/12/2026, depois de conferir a API do Revit 2026 e o código. Entregar em duas partes, um commit para cada.

### 3A. Contorno no motor (`Prancheta.Regras`)

Recebe os eixos das paredes (dois pontos e espessura, em metros) e devolve os contornos externos. Não conhece o Revit.

1. **Pegada de cada parede:** retângulo do eixo com a espessura, **ignorando portas e janelas**. Cortar a geometria real abriria um vão em cada porta, e o contorno entraria no prédio por ele. Parede em arco chega dividida em trechos retos.
2. **Cantos:** prolongar cada ponta em meia espessura da parede vizinha, só onde ela encontra outra parede. Sem isso falta um quadradinho em cada quina externa.
3. **União** com Clipper2 (C# puro, licença Boost, que permite uso comercial). Fixar a versão no `.csproj`. Conferir que compila em `net48` e que a DLL vai para a pasta instalada.
4. **Só vale contorno que fecha um espaço.** Parede solta não gera área. Furos internos são ignorados: conta a área cheia até a face externa.
5. Prédios separados no mesmo pavimento geram um contorno cada.
6. Frestas de até 5 cm entre paredes são fechadas. Acima disso, o contorno está aberto e vira aviso.
7. Simplificar pontos alinhados e segmentos menores que 1 cm, que o Revit pode recusar.

**Testes:** retângulo com medida externa de 10 × 8 m dá 80,00 m²; o mesmo com paredes de espessuras diferentes; planta em L; paredes internas não mudam a área; parede solta é ignorada; dois blocos dão dois contornos; lado faltando dá aviso, sem área; planta girada 30° dá a mesma área.

### 3B. Botão "Planos de área" no Revit

Botão no painel "Estudos", com ícone no estilo do `Icone.cs`. Abre uma janela WPF simples e modal, dentro do comando. Não precisa de React nem de `ExternalEvent`.

1. **Esquema "Prancheta - Área construída".** A API **não tem** método para criar `AreaScheme`. Ordem de tentativa:
   - usar o que já existir com esse nome;
   - copiar um esquema do projeto com `ElementTransformUtils.CopyElement` e renomear a cópia. **Não está confirmado que o Revit aceita: testar isto primeiro**;
   - se recusar, desfazer e explicar como criar à mão: Arquitetura → Sala e área → Cálculos de área e volume → Esquemas de área.
   Nunca renomear nem alterar os esquemas do template.
2. **Lista de níveis** com caixas de marcar, de baixo para cima. Desmarcados pelo nome, sem acento nem maiúsculas: calçada, passeio, terreno, platibanda, cobertura, reservatório, barrilete, rua (só palavra inteira), forro, localização, topográfico, topografia, res. superior, res. inferior, caixa d'água, fundação e casa de máquinas. Quando existirem níveis `ES` (estrutural) e `AC` (acabado) para o mesmo pavimento, marcar só o `AC`; `ES` sem par `AC` fica marcado. Área técnica coberta fica marcada. O arquiteto confirma. Níveis que já têm plano aparecem como "já criado" (ou "vazio", já marcado para refazer, se não tiver linhas nem áreas).
3. **Paredes de cada nível:** as que passam pela altura de 1,50 m acima do nível. Pega paredes que atravessam vários pavimentos e deixa de fora muretas e guarda-corpos. Acima do térreo, muretas que cruzam o piso (tolerância 0,15 m) e terminam abaixo de 1,50 m fecham sacadas encostadas no contorno como área própria `"Sacada"` (≥ 0,50 m²), sem duplicar a linha em comum. Espaços internos fechados sem laje no nível (≥ 1 m²) geram aviso sem desconto automático.
   - Só as que estão dentro do lote gravado (`EstudoGravado`, `LoteMundo`, em metros), com 0,50 m de tolerância. Sem lote gravado, usar todas e avisar.
   - Ignorar tipos com "muro" ou "divisa" no nome. Senão o muro do lote vira o contorno do térreo.
   - Se o contorno passar de 90 % da área do lote, avisar: "confira se o muro entrou na conta".
   - Ignorar paredes demolidas. Parede cortina entra com 10 cm quando não informar espessura.
   - Paredes de vínculos não são lidas nesta versão. Se houver vínculo, avisar.
4. **Criar:** `ViewPlan.CreateAreaPlan`, nome "Área - [nível]" (com sufixo se já existir), `NewAreaBoundaryLine` por segmento e `NewArea` em um ponto **garantidamente interno** (em planta L, o centro pode cair fora). Vista e linhas levam a marca do plugin em Extensible Storage.
5. **Pilotis não conta como área construída** (decisão do arquiteto, 22/12/2026). No térreo em pilotis contam só as áreas de circulação fechadas por paredes: hall, elevador e escada. O contorno pelas paredes já dá esse resultado; não usar a laje de cima.
6. **Sem contorno fechado:** criar o plano vazio e avisar "nenhum espaço fechado por paredes; se houver área a contar, como um subsolo só com pilares, desenhe o contorno à mão".
7. Tudo em um `TransactionGroup`, para um único Ctrl+Z desfazer.
8. **Relatório no fim:** a área de cada nível, lida do Revit, e os avisos. Se a área do Revit diferir da calculada em mais de 0,01 m², avisar.

### 3C. Ajustes do arquiteto

**Sacadas contam** (28/12/2026) e saem das muretas baixas do pavimento. Vazio de luz e ventilação não conta, mas é retirado à mão. Recortes e área coberta aberta que conta, como garagem, são desenhados ou ajustados à mão, como em qualquer plano de área. **Rodar o botão de novo não toca em plano que já existe.** Para refazer há a opção "Refazer contorno", por nível e desmarcada, que apaga só as linhas do plugin e avisa antes: linha do plugin movida à mão também se perde. O Passo 4 soma todas as áreas da vista, criadas pelo plugin ou não.

**Pronto quando:** as áreas conferem com o quadro manual de um projeto real, guardado fora do repositório; ajustar uma linha à mão e rodar de novo mantém o ajuste; um Ctrl+Z desfaz tudo; os esquemas do template continuam iguais.

### 3D. Correção pendente (23/12/2026)

O contorno foi validado em projeto real e os ajustes do botão estão em `37d8946`. Falta um erro que pode estragar um plano editado à mão:

1. **Plano escondido não é plano vazio.** `VistaSemLinhasNemAreas` e `ApagarContorno` usam `FilteredElementCollector(doc, vista.Id)`, que só devolve o que está **visível**. Se os limites ou as áreas estiverem desligados na vista (VV, modelo de vista ou recorte), um plano pronto aparece como "vazio", já marcado para refazer, e o contorno novo é desenhado por cima do antigo.
   - Procurar as áreas no documento, pelo esquema e pelo nível, e não pela vista.
   - Se a vista esconder os limites de área, não tratar como vazia e não refazer: avisar para ligar os limites (VV → Linhas → Limite de área).
   - Na dúvida, o plano **não** é vazio.
2. **Aviso de "Refazer contorno"** só quando houver plano não vazio marcado. Plano vazio não tem edição a perder.

---

## Passo 4: medir o projeto (`Atualizar quadro`, parte 1)

Tudo é lido do modelo e as contas ficam no `Prancheta.Regras`.

O botão "Atualizar quadro" já nasce neste passo e, por enquanto, só mostra o relatório com as medidas e as contas. O desenho vem no Passo 5. Sem área R.I., usar a área do lote gravado e avisar. Sem nenhuma das duas, mostrar as áreas em m² e deixar os índices como "não medido".

1. **Área por pavimento:** soma das `Area` de cada plano do esquema "Prancheta", criadas pelo plugin ou pelo arquiteto. Procurar pelo esquema e pelo nível no documento, não pela vista, para não perder o que estiver escondido. Áreas redundantes (mais de uma área no mesmo espaço fechado) ou sem limite fechado não entram na soma e geram aviso.
2. **Agrupar tipos:** pavimentos consecutivos com a mesma área (diferença ≤ 0,10 m² em relação ao primeiro do grupo) viram uma linha "Pav. tipo (xN)", com a soma real das áreas, como no EV ("Pav. tipo (x2)"). O nome da linha vem do nível; o arquiteto pode renomear no quadro (Passo 5) e pode marcar pavimentos na opção "Separar pavimentos" para ficarem em linha própria (gravada por `UniqueId`, sem quebrar o agrupamento dos não marcados).
3. **Total e índice de aproveitamento:** soma de todos os planos, **com o subsolo**, dividida pela área R.I.
4. **Projeção: conta tudo que for coberto** (decisão do arquiteto, 23/12/2026), inclusive garagem, varanda, sacada, beiral e a parte do pilotis sob o prédio. Taxa de ocupação = projeção ÷ área R.I.
   - Vista de cima, é a união dos contornos dos planos de área (térreo e acima), das lajes acima do térreo e dos telhados. A união evita contar duas vezes. O subsolo não entra.
   - A garagem entra inteira, mesmo com o desconto de até 1 vaga por unidade que o CO art. 204, §2º permite (decisão do arquiteto, 23/12/2026).
   - Só o que está dentro do lote. Se algo passar da divisa, avisar.
   - Por isso a projeção pode ser maior que a área do térreo. Não confundir com a área construída, que segue os planos de área e deixa o pilotis de fora.
   - Pergolado e cobertura feitos como família não são detectados nesta versão: citar no relatório.
5. **Permeável:**
   - na primeira vez, uma lista dos tipos de piso e dos tipos de região hachurada do projeto; o arquiteto marca os permeáveis (grama, piso drenante). Guardar a escolha no projeto;
   - somar a área desses elementos dentro do lote, recortando pelo contorno e unindo sobreposições, para não contar duas vezes;
   - o quadro mostra a conta por parcela.
6. **Altura do projeto:**
   - **topo:** o nível cujo nome contém "platibanda". Sem ele, o ponto mais alto das paredes dentro do lote, com o aviso "medido no topo das paredes; pode incluir a caixa d'água. Crie um nível 'Platibanda' no topo da platibanda e atualize";
   - **reservatório e casa de máquinas não contam** na altura (CO art. 18), dentro das condições do artigo: afastamentos das fachadas, até 30 % do pavimento tipo e altura própria limitada. O plugin não confere essas condições nesta versão;
   - **base:** a mesma regra do motor (CO art. 17). Prédio recuado mede da soleira, ou seja do piso acabado do térreo; no alinhamento, da calçada;
   - **comparação:** "14,90 m ≤ 14,95 m". Se passar, o quadro marca em vermelho e o relatório avisa quanto passou.

**Testes:** agrupamento de tipos; união com sobreposição; beiral aumenta a projeção sem mudar a área construída; subsolo fora da projeção; permeável recortado pelo lote; altura no recuo e no alinhamento.

**Pronto quando:** conferir com o quadro manual de um projeto real, guardado fora do repositório, ou a diferença é explicada.

---

## Passo 5: desenhar o quadro (`Atualizar quadro`, parte 2)

1. **Vista de desenho** (`ViewDrafting`) **"Quadro de áreas"**, criada pelo plugin e marcada.
   - Uma vista de desenho entra em uma prancha só, o que é o caso da prancha de situação.
   - O arquiteto coloca a vista na prancha uma vez. O plugin nunca mexe na prancha nem na posição da vista.
2. A cada atualização, apagar tudo o que o plugin criou nessa vista e desenhar de novo:
   - linhas com um estilo de linha do template;
   - três tipos de texto do template, escolhidos na primeira vez: normal, negrito (com opção padrão "Igual ao normal, em negrito") e título;
   - largura fixa, como em "Formato". **Nunca** alargar coluna por causa do texto: o texto quebra dentro da coluna e a altura da linha sai de `TextElement.Height` (no papel, sem margem). Avisos de largura usam apenas a palavra mais longa via `TextElement.Width`.
   - nomes de pavimento com prefixo interno (`N1-AC-TÉRREO`, `N2 - Primeiro Pavimento`) perdem o prefixo no quadro (`Térreo`, `Primeiro pavimento`), e grupos iguais com ordinais diferentes viram `Pavimento tipo (xN)`, mantendo a chave por `UniqueId` do nível.
3. **Texto do arquiteto preservado:** se ele renomear uma linha (ex.: "Primeiro pav." → "Pav. tipo (PNE)"), o novo nome precisa sobreviver. Guardar os nomes personalizados no projeto, por nível, e usar na próxima atualização.
4. Valores no formato brasileiro: "1.200,00 m²", "55,00 %", "12,00 m".
5. Item não medido: "—", com o motivo no relatório.

**Detalhes de implementação (23/12/2026):**

- **Fluxo do botão:** mede, mostra o relatório e oferece "Desenhar quadro", "Alterar tipos permeáveis" e "Fechar". Só desenha se o arquiteto mandar.
- **Conteúdo:** as linhas de "O quadro proposto", na mesma ordem. A montagem das linhas (texto, limite, projeto, excesso) fica no `Prancheta.Regras`, com testes. O Revit só desenha.
- **Medidas no papel:** posições e linhas em milímetros de papel, multiplicadas pela escala da vista. **Exceção:** a largura passada ao `TextNote.Create` já é no papel e não leva a escala. Se a escala mudar, atualizar redesenha certo.
- **Textos editados:** cada texto criado guarda a chave da linha e o texto original. Antes de apagar, comparar: nas colunas de grupo e de linha, o que mudou vira nome personalizado. Se o arquiteto editou um número, o valor é refeito e o relatório avisa.
- **Só apagar o que tem a marca do plugin.** Linha ou texto do arquiteto na mesma vista fica.
- **Escolhas gravadas no projeto:** tipos de texto, estilo de linha, largura do selo e linhas opcionais, com opção de trocar.
- **Fora do limite:** o valor sai em vermelho.
- Uma transação só: um Ctrl+Z desfaz o desenho.

**Pronto quando:** o quadro do lote de referência sai completo e legível em 1:100 e em 1:50; atualizar depois de mudar uma parede muda os números e não mexe na posição da vista na prancha.

---

## Passo 6: botões e fluxo

| Onde | O quê |
|---|---|
| Janela da viabilidade, ao desenhar a envoltória | Grava o estudo no projeto (Passo 2). Quando há níveis de pavimento acima do térreo `AC` (mesmos filtros dos planos de área, só `AC` no par `ES`/`AC`, fechando o último pavimento na primeira cobertura `AC`), usa as alturas entre eles no volume, corte, contagem e outorga (inclusive em lote irregular), com opção de voltar ao padrão (preservada no Continuar). Inclui opção desligada por padrão "Usar as folgas na altura toda" (descontando a platibanda de cobertura→platibanda ou 0,75 m) nos regimes comuns e aviso se o piso do térreo diferir do nível `AC` |
| Painel "Estudos" → **Planos de área** | Cria ou completa os planos (Passo 3) |
| Painel "Estudos" → **Atualizar quadro** | Mede (Passo 4) e redesenha o quadro (Passo 5), com relatório |

Sem estudo gravado, "Atualizar quadro" desenha só a coluna do projeto e avisa "rode a viabilidade para preencher os limites".

---

## Fora desta versão

- Recuos do projeto medidos (depende das cotas).
- Programa no quadro do EV (unidades e vagas entram apenas no Projeto legal Multifamiliar; Comercial e reforma ficam para etapa futura).
- Áreas não computáveis, se um dia a prefeitura exigir.
- Outras cidades.

## Perguntas respondidas (18/12/2026)

1. **Balanço:** L = 18 m no lote de referência, largura do logradouro → 0,90 m.
2. **Plano de área:** pela face externa das paredes.
3. **Área técnica e reservatório:** área técnica coberta entra só no térreo e nos pavimentos. Casa de máquinas e reservatório superior não contam (28/12/2026).

## Ordem de entrega

| Passo | Entrega | Quem confere |
|---|---|---|
| 1 | Limites, folgas da altura e balanço no motor, com testes | Dev |
| 2 | Campos do terreno; estudo gravado no projeto | Dev + arquiteto |
| 3 | Planos de área automáticos, preservando ajustes | Arquiteto, no projeto do EV |
| 4 | Medição batendo com o quadro manual do EV | Arquiteto |
| 5 e 6 | Quadro desenhado e botão de atualizar | Arquiteto |
