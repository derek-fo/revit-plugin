# Plano: quadro de áreas do estudo de viabilidade

O plugin monta o quadro da prancha de situação (situação e localização), que a Prefeitura de Pelotas pede. Os limites vêm do cálculo da viabilidade e os valores do projeto vêm do modelo. Assim o quadro deixa de ser feito à mão com linhas e textos, e a área deixa de ser medida com hachura temporária.

| Item | Valor |
|---|---|
| Situação | Plano. Nada implementado |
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
| Área construída | **Planos de área** do Revit, no lugar da hachura temporária, pela **face externa** das paredes. Área técnica **coberta** entra; reservatório não |
| Área permeável | Pisos de grama ou regiões hachuradas, escolhidos por tipo |
| Programa (unidades, vagas) | **Fora do quadro do EV.** Fica para o projeto legal |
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

Junta o EV e o projeto legal, sem o programa. Três colunas: item, limite da lei e projeto.

| Grupo | Linha | Limite (do cálculo) | Projeto (do modelo) |
|---|---|---|---|
| **Terreno** | Área do terreno (R.I.) | | informada |
| | Testada | | da marcação |
| | Microrregião | | informada (ex.: XX.0.0) |
| | Zona e regime | ex.: "h13, PD art. 124" | |
| | Uso do solo | | residencial / comercial / misto |
| **Áreas** | Uma linha por pavimento: subsolo, térreo, tipos agrupados ("Pav. tipo ×2"), área técnica | | plano de área |
| | Área construída total | | soma |
| **Índices** | Taxa de ocupação | 70 % | projeção ÷ terreno |
| | Índice de aproveitamento | — (sem máximo) | total ÷ terreno |
| | Permeabilidade | 20 % | soma, com a conta: "79,64 + 78,46 m² = 20,10 %" |
| **Altura** | Altura da edificação | "13,00 + 1,30 + 0,65 = 14,95 m" (PD art. 124; CO art. 18 §4º; CO art. 17) | até o topo da platibanda, e de onde foi medida |
| **Recuos** | Frontal | 4,00 m | (futuro: das cotas) |
| | Laterais e fundos | "0,4 × 13,00 / 2 = 2,60 m" | (futuro: das cotas) |
| | Balanço máximo | "18,00 / 20 = 0,90 m" (CO art. 132) | |

Os recuos do projeto ficam vazios até o módulo de cotas existir. Não medir à mão nesta versão.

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

### 3.1 Criar

Botão **"Planos de área"** no painel "Estudos". É rodado uma vez por projeto, ou quando surge um pavimento novo.

1. Esquema de área próprio, **"Prancheta - Área construída"** (`AreaScheme`). Não mexer nos esquemas que o template já tenha.
2. Lista dos níveis do projeto, com caixas de marcar. Já vêm desmarcados os que não são pavimento: calçada, platibanda, cobertura, reservatório, barrilete (pelo nome, sem acento e sem maiúsculas). O arquiteto confirma. **Área técnica coberta conta como área construída; reservatório não** (decisão do arquiteto).
3. Para cada nível marcado sem plano: `ViewPlan.CreateAreaPlan(doc, esquema, nivel)`. O nome segue o nível: "Área - Térreo".
4. **Contorno automático:** a API não tem o "criar contorno pelas paredes externas" da interface. O plugin calcula:
   - paredes do nível cortadas pelo plano, dentro do lote gravado;
   - união das pegadas das paredes no plano XY (no `Prancheta.Regras`, com Clipper2, que é C# puro);
   - o contorno externo dessa união, pela **face externa** das paredes (decisão do arquiteto);
   - `doc.Create.NewAreaBoundaryLine` por segmento, cada linha com a marca do plugin;
   - `doc.Create.NewArea(vista, ponto interno)`.
5. Pavimento sem paredes, como um subsolo só com pilares: criar o plano vazio e avisar "desenhe o contorno à mão".

### 3.2 Ajustes do arquiteto

Os planos ficam no modelo. Sacadas, áreas técnicas e recortes são ajustados à mão, como em qualquer plano de área. **Rodar o botão de novo não refaz o contorno de um plano que já existe**, para não desfazer esses ajustes. Para refazer, só com uma opção explícita "Refazer contorno de: [nível]", que apaga apenas as linhas do plugin.

**Pronto quando:** conferir com o quadro manual de um projeto real, guardado fora do repositório; ajustar uma linha à mão e rodar de novo mantém o ajuste.


---

## Passo 4: medir o projeto (`Atualizar quadro`, parte 1)

Tudo é lido do modelo e as contas ficam no `Prancheta.Regras`.

1. **Área por pavimento:** soma das `Area` de cada plano do esquema "Prancheta".
2. **Agrupar tipos:** pavimentos consecutivos com a mesma área (diferença ≤ 0,01 m²) viram uma linha "Pav. tipo ×N", com a área somada, como no EV ("Pav. tipo (x2) = 864,02 m²"). O nome da linha vem do nível; o arquiteto pode renomear no quadro (Passo 5).
3. **Total e índice de aproveitamento:** soma de todos os planos, **com o subsolo**, dividida pela área R.I.
4. **Projeção:** projeção horizontal máxima considerando térreo e pavimentos acima, sem o subsolo. Taxa de ocupação = projeção ÷ área R.I.
5. **Permeável:**
   - na primeira vez, uma lista dos tipos de piso e dos tipos de região hachurada do projeto; o arquiteto marca os permeáveis (grama, piso drenante). Guardar a escolha no projeto;
   - somar a área desses elementos dentro do lote, recortando pelo contorno e unindo sobreposições, para não contar duas vezes;
   - o quadro mostra a conta por parcela.
6. **Altura do projeto:**
   - **topo:** o nível cujo nome contém "platibanda". Sem ele, o ponto mais alto das paredes dentro do lote, com o aviso "medido no topo das paredes";
   - **base:** a mesma regra do motor (CO art. 17). Prédio recuado mede da soleira, ou seja do piso acabado do térreo; no alinhamento, da calçada;
   - **comparação:** "14,90 m ≤ 14,95 m". Se passar, o quadro marca em vermelho e o relatório avisa quanto passou.

**Testes:** agrupamento de tipos; união com sobreposição; permeável recortado pelo lote; altura no recuo e no alinhamento.

**Pronto quando:** conferir com o quadro manual de um projeto real, guardado fora do repositório, ou a diferença é explicada.

---

## Passo 5: desenhar o quadro (`Atualizar quadro`, parte 2)

1. **Vista de desenho** (`ViewDrafting`) **"Quadro de áreas"**, criada pelo plugin e marcada.
   - Uma vista de desenho entra em uma prancha só, o que é o caso da prancha de situação.
   - O arquiteto coloca a vista na prancha uma vez. O plugin nunca mexe na prancha nem na posição da vista.
2. A cada atualização, apagar tudo o que o plugin criou nessa vista e desenhar de novo:
   - linhas com um estilo de linha do template;
   - textos com o tipo de texto do template, escolhido na primeira vez, como nas cotas;
   - largura das colunas calculada pelo texto mais longo, para não haver sobreposição.
3. **Texto do arquiteto preservado:** se ele renomear uma linha (ex.: "Primeiro pav." → "Pav. tipo (PNE)"), o novo nome precisa sobreviver. Guardar os nomes personalizados no projeto, por nível, e usar na próxima atualização.
4. Valores no formato brasileiro: "1.200,00 m²", "55,00 %", "12,00 m".
5. Item não medido: "—", com o motivo no relatório.

**Pronto quando:** o quadro do lote de referência sai completo e legível em 1:100 e em 1:50; atualizar depois de mudar uma parede muda os números e não mexe na posição da vista na prancha.

---

## Passo 6: botões e fluxo

| Onde | O quê |
|---|---|
| Janela da viabilidade, ao desenhar a envoltória | Grava o estudo no projeto (Passo 2) |
| Painel "Estudos" → **Planos de área** | Cria ou completa os planos (Passo 3) |
| Painel "Estudos" → **Atualizar quadro** | Mede (Passo 4) e redesenha o quadro (Passo 5), com relatório |

Sem estudo gravado, "Atualizar quadro" desenha só a coluna do projeto e avisa "rode a viabilidade para preencher os limites".

---

## Fora desta versão

- Recuos do projeto medidos (depende das cotas).
- Programa: unidades, vagas, PCD (projeto legal).
- Áreas não computáveis, se um dia a prefeitura exigir.
- Outras cidades.

## Perguntas respondidas (18/12/2026)

1. **Balanço:** L = 18 m no lote de referência, largura do logradouro → 0,90 m.
2. **Plano de área:** pela face externa das paredes.
3. **Área técnica e reservatório:** área técnica coberta entra; reservatório não.

## Ordem de entrega

| Passo | Entrega | Quem confere |
|---|---|---|
| 1 | Limites, folgas da altura e balanço no motor, com testes | Dev |
| 2 | Campos do terreno; estudo gravado no projeto | Dev + arquiteto |
| 3 | Planos de área automáticos, preservando ajustes | Arquiteto, no projeto do EV |
| 4 | Medição batendo com o quadro manual do EV | Arquiteto |
| 5 e 6 | Quadro desenhado e botão de atualizar | Arquiteto |
