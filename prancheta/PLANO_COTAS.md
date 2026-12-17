# Plano: cotagem automática para estudo de viabilidade

Comando novo do Prancheta. Numa planta, ele cota o perímetro do lote e os recuos do prédio até as divisas, escreve o texto "Recuo Frontal: X,XXm" e marca o canto da frente com "Alinhamento predial".

| Item | Valor |
|---|---|
| Situação | Plano. Nada implementado |
| Data | 17/12/2026 |
| Revisão | 2: escolha de tipos por lista, linhas comuns como divisa, faces dos dois lados da parede, cotas inclinadas |
| Base | Código 0.2.1 + campo do térreo (commit `de9d61b`) |
| Revit de referência | 2026.5, .NET 10 |

Implemente **um passo por vez**, na ordem. Cada passo termina com um critério de pronto que pode ser conferido no Revit. Não comece o passo seguinte antes de o anterior estar aceito.

---

## 0. Antes de começar

### Regras do projeto que este comando segue

Vêm do `GUIA-DESENVOLVEDOR.md`:

1. **A API do Revit só é chamada dentro de um comando ou `ExternalEvent`.** Este comando é um `IExternalCommand`. A janela de opções é **modal** (`ShowDialog`), então tudo roda dentro do comando.
2. **A conta fica fora do Revit.** A geometria pura (distância, paralelismo, pareamento face × divisa, formatação do texto) vai para `Prancheta.Regras`, que não referencia o Revit e é testado em `testes/`.
3. **O plugin só apaga o que ele mesmo criou.** Cotas e textos são marcados com Extensible Storage (Passo 3.3).
4. **O que o plugin não consegue resolver vira aviso**, nunca chute.

### Como o usuário desenha o terreno hoje

- O terreno e os recuos são desenhados com **linhas comuns**: linha de modelo (Arquitetura → Linha de modelo) ou linha de detalhe (Anotar → Linha de detalhe). O escritório não usa a ferramenta Linha de propriedade do Revit.
- Por isso, o plugin precisa saber quais linhas são a **divisa** e quais são outra coisa, como uma linha de recuo desenhada à mão. Isso se resolve pelo estilo da linha ou pela seleção na tela (Passo 1.1).

### Termos

- **Face da parede:** cada uma das duas faces de acabamento, uma de cada lado. As linhas entre as camadas de material (núcleo, isolamento etc.) nunca são usadas.
- **Recuo de um lado:** a menor distância perpendicular entre a divisa daquele lado e a face de parede mais próxima dela.

### Arquivos novos

```
src/Prancheta.Regras/
  Afastamentos.cs        Geometria 2D sem Revit: distância, paralelismo, pareamento, texto do recuo
src/Prancheta.Revit/
  ComandoCotas.cs        IExternalCommand: orquestra os passos
  Cotas/
    OpcoesCotas.cs       Janela modal com as listas (Passo 0.2)
    Preferencias.cs      Lembra a última escolha (Passo 0.3)
    Divisas.cs           Passo 1.1
    FacesParedes.cs      Passos 1.2 e 1.3
    Cotador.cs           Passo 2
    TextoRecuo.cs        Passo 3
    Marca.cs             Passo 3.3: Extensible Storage
testes/
  Program.cs             Nova seção "Cotas"
```

Os nomes são sugestão. O importante é a separação: `Prancheta.Regras` nunca faz `using Autodesk.Revit`.

---

## Passo 0: botão, janela de opções e preferências

### 0.1 Botão e validações

1. Em `Aplicativo.cs`, acrescentar um `PushButtonData` "Cotas" no painel "Estudos", apontando para `ComandoCotas`.
2. `ComandoCotas : IExternalCommand` com `[Transaction(TransactionMode.Manual)]`.
3. Validar, como `Terreno.Conferir` já faz:
   - documento aberto, que não é família nem somente leitura;
   - `doc.ActiveView is ViewPlan` (planta baixa ou de implantação) e `!view.IsTemplate`. Recusar 3D, corte e folha com mensagem clara.
4. Erros viram `TaskDialog` em português. Nenhuma exceção escapa do comando.

**Pronto quando:** o botão aparece; numa vista 3D mostra "Abra uma planta".

### 0.2 Janela de opções com listas do template

Janela WPF pequena, **modal**, com `Owner` = janela do Revit (como em `ComandoViabilidade`). Pode ser feita em C# puro, sem WebView2: são só listas e botões.

| Campo | Conteúdo da lista | Como coletar |
|---|---|---|
| **Tipo de cota** | Tipos de cota linear do projeto | `new FilteredElementCollector(doc).OfClass(typeof(DimensionType)).Cast<DimensionType>().Where(t => t.StyleType == DimensionStyleType.Linear && !string.IsNullOrEmpty(t.Name))` |
| **Tipo de texto** | Tipos de texto do projeto | `new FilteredElementCollector(doc).OfClass(typeof(TextNoteType))` |
| **Linhas do terreno** | Estilos de linha **usados na vista ativa**, com a quantidade: "Divisa (4 linhas)" | `new FilteredElementCollector(doc, vista.Id).OfClass(typeof(CurveElement))`, agrupando por `curva.LineStyle.Name` |
| | Última opção da lista: "Selecionar as linhas na tela" | Ver Passo 1.1 |
| **Afastamento das cotas** | Campo numérico em metros, padrão 1,00 | Distância entre a divisa e a linha de cota do perímetro |

Botões **Cotar** e **Cancelar**. Cancelar encerra o comando com `Result.Cancelled`, sem mexer no modelo.

**Armadilha:** confira no template da construtora se todos os tipos de cota esperados aparecem com `DimensionStyleType.Linear`. Se algum faltar, liste também os outros `StyleType` lineares, sempre filtrando por nome.

**Pronto quando:** a janela abre com as três listas preenchidas a partir do template, e Cancelar não deixa nada no modelo nem no histórico de desfazer.

### 0.3 Lembrar a última escolha

- Salvar os **nomes** escolhidos (não os `Id`, que mudam entre projetos) em `%LocalAppData%\Prancheta\cotas.json`.
- Na próxima vez, pré-selecionar o mesmo nome se ele existir no projeto. Se não existir, usar o padrão do projeto: `doc.GetDefaultElementTypeId(ElementTypeGroup.LinearDimensionType)` e `ElementTypeGroup.TextNoteType`.

**Pronto quando:** fechar e abrir o Revit mantém a última escolha.

---

## Passo 1: coleta de referências

Nada é criado no modelo neste passo. O resultado é uma lista em memória e um relatório em `TaskDialog` para conferir.

### 1.1 Divisas do terreno

**Objetivo:** os segmentos do contorno do lote, cada um com sua `Reference` e sua geometria.

1. **Linhas candidatas:**
   - **Por estilo:** as `CurveElement` visíveis na vista (`FilteredElementCollector(doc, vista.Id)`) com `LineStyle.Name` igual ao escolhido. Vale tanto para `ModelCurve` quanto para `DetailCurve`.
   - **Pela tela:** `uidoc.Selection.PickObjects(ObjectType.Element, filtro, "Selecione as linhas do terreno e clique em Concluir")`, com um `ISelectionFilter` que só aceita `CurveElement`. Pré-selecionar o que já estiver selecionado (`uidoc.Selection.GetElementIds()`).
2. **Geometria e referência:** `curva.GeometryCurve` dá a geometria; `curva.GeometryCurve.Reference` é a referência para cotar. As pontas saem de `GeometryCurve.GetEndPointReference(0)` e `(1)`.
3. **Montar o contorno:**
   - projetar tudo no plano XY;
   - unir segmentos colineares e contíguos (uma divisa desenhada em duas linhas vira um lado só, mas guarda as duas referências);
   - **separar a linha de alinhamento predial:** uma linha que se sobrepõe a um lado e passa além das duas pontas dele não faz parte do contorno. Ela é retirada aqui e guardada para o Passo 2.1.b. Sem essa separação, se ela tiver o mesmo estilo da divisa, o contorno não fecha;
   - encadear pelas pontas com tolerância de 1 cm até fechar o polígono;
   - orientar no sentido anti-horário, como o `Poligonos.Orientar` do motor.
4. **Erros que viram mensagem:**
   - nenhuma linha com o estilo escolhido;
   - contorno aberto, dizendo onde está a falha (coordenada e as duas linhas mais próximas), com a sugestão "use Selecionar na tela";
   - mais de um contorno fechado: pedir que selecione na tela só as linhas do lote.

**Por que a seleção na tela existe:** se o terreno e os recuos foram desenhados com o mesmo estilo de linha, o filtro por estilo pega as duas coisas. Com a seleção, o usuário escolhe exatamente quais linhas são a divisa.

**Pronto quando:** o relatório lista N lados com comprimento em metros e contorno fechado, testado com linha de modelo, com linha de detalhe e com seleção na tela.

### 1.2 Paredes da edificação

1. `new FilteredElementCollector(doc, vista.Id).OfClass(typeof(Wall))`: só o que aparece na vista ativa.
2. Ficar só com as paredes **dentro do lote**: o ponto médio de `LocationCurve` precisa estar dentro do polígono do Passo 1.1. Isso descarta muro de vizinho, calçada e paredes de outros estudos.
3. Por tipo de parede (`wall.WallType.Kind`):
   - `WallKind.Basic`: usar.
   - `WallKind.Stacked`: usar os membros (`wall.GetStackedWallMemberIds()`) cortados pelo plano da vista.
   - `WallKind.Curtain`: ignorar e listar no relatório como "parede cortina não cotada".
4. Paredes de vínculo (RVT vinculado): ignorar nesta versão.

**Pronto quando:** o relatório mostra o número de paredes dentro do lote e ele bate com a contagem manual.

### 1.3 Faces das paredes

**Objetivo:** para cada parede, as **duas faces de acabamento**, nunca as linhas entre as camadas.

1. Pegar os dois lados:
   ```
   HostObjectUtils.GetSideFaces(wall, ShellLayerType.Exterior)
   HostObjectUtils.GetSideFaces(wall, ShellLayerType.Interior)
   ```
   Cada chamada devolve a face de acabamento daquele lado. As faces entre camadas não entram, por construção. Os nomes "Exterior" e "Interior" são só os dois lados da parede: o plugin **não** usa isso para saber o que é dentro ou fora do prédio.
2. Para cada referência: `wall.GetGeometryObjectFromReference(r) as Face`.
   - `PlanarFace`: guardar `FaceNormal`, `Origin` e a referência.
   - Outro tipo (parede curva): guardar como "não cotável para recuo".
3. Converter cada face num segmento 2D: projetar no plano XY as arestas da face que estão na altura do plano de corte da vista. O resultado é um segmento com a mesma direção da parede.
4. **Qual face usar para cada divisa:** não importa o lado nem o sentido em que a parede foi desenhada. Entre todas as faces (dos dois lados, de todas as paredes), vale a que estiver **mais perto** da divisa (Passo 2.3). Na prática, é sempre a face voltada para a divisa.

**Pronto quando:** o relatório lista duas faces por parede, e ao selecionar a referência no Revit cada uma corresponde a uma face de acabamento (mudar a espessura do reboco faz a face se mover).

### 1.4 Geometria testável sem Revit

Em `Prancheta.Regras/Afastamentos.cs`, com medidas em metros e pontos 2D:

| Função | O que faz |
|---|---|
| `Paralelos(a, b, toleranciaGraus)` | Se dois segmentos são paralelos, dentro da tolerância (padrão 1°) |
| `DistanciaPerpendicular(face, divisa)` | Distância do segmento da face até a reta da divisa |
| `Sobreposicao(face, divisa)` | Trecho em que a face se projeta sobre a divisa |
| `FaceMaisProxima(divisa, faces)` | Entre as faces paralelas e com sobreposição, a de menor distância |
| `LinhaDeAlinhamento(linha, contorno)` | Índice do lado com que a linha é colinear e que ela ultrapassa nas duas pontas, ou nenhum |
| `FrentePeloTexto(ponto, contorno, alinhamentos)` | Índice da frente pela fonte 2 do Passo 2.1.b, ou "ambíguo" |
| `TextoRecuoFrontal(metros)` | Ver Passo 3.1 |

Testes em `testes/Program.cs`:
- lote retangular 15 × 30, prédio com recuos 4 / 3 / 2,6 / 2,6;
- o mesmo lote **girado 30°**: os recuos precisam dar os mesmos valores;
- divisa inclinada 0,5° em relação à parede (paralela) e 5° (não paralela);
- frente pelo texto: texto num canto com a linha de alinhamento (acha a frente), texto num canto sem a linha (ambíguo), texto no meio da frente sem a linha (acha a frente);
- linha de alinhamento com o mesmo estilo da divisa: o contorno fecha mesmo assim;
- prédio em L com duas faces paralelas à mesma divisa: vale a mais próxima;
- parede com as duas faces paralelas à divisa: vale a face voltada para a divisa, não a de dentro.

**Pronto quando:** `dotnet run` em `testes/` passa com os testes novos.

---

## Passo 2: geração das cotas

Os Passos 2 e 3 rodam numa única `Transaction("Cotas de viabilidade")`. Se der erro, `RollBack`, e nada fica pela metade.

### Cotas inclinadas: regra geral

`doc.Create.NewDimension(vista, linha, referencias, tipoCota)` mede **na direção da `linha`**, qualquer que seja o ângulo. Então:

- a cota do perímetro usa uma linha **paralela à divisa**, e fica inclinada junto com ela;
- a cota de recuo usa uma linha **perpendicular à divisa** (e à parede, que é paralela a ela);
- o texto (Passo 3) gira junto.

Nenhuma cota é forçada a ficar na horizontal ou na vertical. A linha de cota sempre fica no plano da vista, com Z = elevação do `GenLevel` da planta.

### 2.1 Frente, fundos e laterais

A frente vem do **módulo de viabilidade**. Lá, os dois primeiros cliques ao marcar o terreno são os cantos da frente: o esquerdo e depois o direito, visto da rua. No lote retangular, são os dois cliques do "Desenhar". O comando de cotas reaproveita essa informação.

**2.1.a Gravar a frente no projeto (mudança no módulo de viabilidade)**

Hoje a marcação fica só na memória (`Terreno._ultima`) e se perde quando o Revit fecha. Este subpasso a grava no arquivo:

1. Criar um `Schema` de Extensible Storage com GUID fixo, `PranchetaFrente`, com os campos:
   - `XYZ CantoEsquerdo` e `XYZ CantoDireito`, em unidades internas, com `SpecTypeId.Length`;
   - `string Marcacao`: o mesmo `Id` da marcação da viabilidade.
2. Gravar uma `Entity` desse schema em `doc.ProjectInformation`, dentro de uma `Transaction` própria:
   - em `Terreno.Marcar`, logo depois de orientar o polígono: `mundo[0]` e `mundo[1]`;
   - em `Terreno.Desenhar`, quando os cantos são pedidos de novo (lote retangular ou marcação perdida): os pontos `a` e `b`.
3. Cada gravação substitui a anterior. Só existe uma frente por projeto, como só existe um estudo por vez.
4. Ganho extra: a viabilidade também pode ler essa entidade quando `_ultima` estiver vazia. Isso resolve a pendência do guia "a posição marcada fica só na memória". Fica como melhoria opcional, fora deste plano.

**Pronto quando:** marcar um terreno, salvar, fechar e abrir o projeto mantém a entidade em `ProjectInformation` com os dois cantos.

**2.1.b Achar a frente entre as linhas do terreno**

O plugin tenta três fontes, nesta ordem, e para na primeira que der certo:

**Fonte 1: marcação da viabilidade.**
1. Ler a entidade `PranchetaFrente`.
2. Procurar o lado do contorno (Passo 1.1) cujas duas pontas ficam a até **10 cm** dos dois cantos gravados, em qualquer ordem. A tolerância cobre a diferença entre o ponto clicado e a ponta da linha desenhada.

**Fonte 2: texto "Alinhamento predial" e a linha que cruza a frente.** É o jeito como o arquiteto já desenha: uma linha passando sobre a frente e indo além dos dois cantos, com o texto "Alinhamento predial" perto de um dos cantos.
1. Coletar os textos da vista: `new FilteredElementCollector(doc, vista.Id).OfClass(typeof(TextNote))`.
2. Ignorar os textos criados pelo próprio plugin (com a entidade do Passo 3.3), porque eles podem ter ficado de uma execução anterior com outro lote. Ficar com os que contêm "alinhamento predial", ignorando maiúsculas e acentos (`CultureInfo("pt-BR").CompareInfo.IndexOf(texto, "alinhamento predial", CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0`). Pela regra 4 do projeto, mais de um texto desses na vista vira aviso, e o plugin passa para a fonte 3.
3. **Linha de alinhamento:** entre as linhas da vista (`CurveElement`), procurar as que são **colineares** com um lado do contorno (paralelas dentro de 1° e a menos de 5 cm da reta do lado) e que **passam além das duas pontas** desse lado. Entre elas, ficar com a mais próxima do ponto do texto (`textNote.Coord`). O lado colinear a essa linha é a frente.
4. **Sem linha de alinhamento:** usar o lado do contorno mais próximo do texto. Se o texto estiver num canto, a frente e a lateral ficam quase à mesma distância. Nesse caso, se a diferença for menor que 0,50 m, a frente é considerada ambígua e o plugin passa para a fonte 3.

**Fonte 3: clique.** `PickObject` com filtro que só aceita as linhas do contorno: "Clique na divisa da FRENTE do lote".

O relatório final informa de onde veio a frente: "da marcação da viabilidade", "do texto Alinhamento predial" ou "escolhida na tela".

**Pronto quando:**
- com marcação da viabilidade, a frente é achada sem perguntar;
- sem marcação, mas com a linha cruzando a frente e o texto num canto, também;
- só com o texto, sem a linha, num canto: o plugin pergunta, em vez de adivinhar;
- sem nada: o plugin pergunta.

**2.1.c Os outros lados**

1. **Frente:** o lado achado em 2.1.b.
2. **Fundos:** o lado cuja direção é a mais oposta à da frente.
3. **Laterais:** os demais. Visto da rua, com o contorno anti-horário e a frente como lado 0, a **direita** é o lado logo depois da frente e a **esquerda** é o último.
4. Esquina ou duas frentes: uma só frente nesta versão. Os outros lados de rua entram como lateral ou fundos, com aviso.

**Pronto quando:** num lote retangular e num lote girado, com e sem marcação da viabilidade, o relatório mostra os quatro lados com o nome certo.

### 2.2 Cota do perímetro do lote

Para cada lado reto do contorno:

1. Referências: as duas pontas do lado (`GetEndPointReference(0)` da primeira linha e `(1)` da última, se o lado tiver mais de uma linha).
2. Linha de cota: paralela ao lado, deslocada pelo afastamento escolhido no Passo 0.2, **para fora** do lote. No contorno anti-horário, a normal externa é a direção do lado girada −90°.
3. `doc.Create.NewDimension(vista, linha, refs, tipoCota)`.
4. Lados em arco: não cotados nesta versão, com aviso.

**Pronto quando:** num lote de 4 lados, inclusive girado, aparecem 4 cotas fora do lote, paralelas a cada lado, com os comprimentos medidos à mão.

### 2.3 Cotas de recuo

Para cada lado classificado (frente, fundos, esquerda, direita):

1. Com `Afastamentos.FaceMaisProxima`, achar a face paralela (dentro da tolerância), com sobreposição e com a menor distância até esse lado. Esse é o recuo.
2. Referências: a da face (Passo 1.3) e a da linha da divisa (Passo 1.1). As duas são paralelas.
3. Linha de cota:
   - direção perpendicular à divisa, inclinada se a divisa for inclinada;
   - posição ao longo da divisa: o meio do trecho de sobreposição entre a face e a divisa;
   - comprimento: começa um pouco antes da divisa e termina um pouco depois da face, para cruzar as duas.
4. `doc.Create.NewDimension(vista, linha, refs, tipoCota)`.
5. Guardar o valor calculado em metros e o `Id` da cota.
6. **Conferência:** converter `dimension.Value` com `UnitUtils.ConvertFromInternalUnits(v, UnitTypeId.Meters)` e comparar com o valor calculado. Diferença acima de 1 mm vira aviso, porque a referência provavelmente pegou a face errada.

**Casos que não geram cota, só aviso:**
- nenhuma face paralela ao lado: "Recuo {lado}: nenhuma parede paralela à divisa";
- parede curva;
- prédio encostado na divisa (distância abaixo de 1 cm): "{lado}: sem recuo".

**Pronto quando:** no lote 15 × 30 as cotas mostram 4,00 / 3,00 / 2,60 / 2,60 até a face de acabamento. No lote girado 30°, os mesmos valores aparecem em cotas inclinadas. Mudar a espessura do reboco muda as cotas junto.

---

## Passo 3: textos (recuo frontal e alinhamento predial)

### 3.1 Formatar o valor

Função pura em `Prancheta.Regras` (testável):

```
TextoRecuoFrontal(double metros) → "Recuo Frontal: 4,00m"
```

- Arredondar para 2 casas: `Math.Round(metros, 2, MidpointRounding.AwayFromZero)`.
- Formatar com `CultureInfo.GetCultureInfo("pt-BR")` e o formato `"0.00"`: vírgula decimal, sem separador de milhar e sempre 2 casas.
- Sufixo `"m"` **sem espaço**. Formato exato: `Recuo Frontal: X,XXm`.
- Testes: 4 → `"Recuo Frontal: 4,00m"`; 2.605 → `"Recuo Frontal: 2,61m"`; 0.5 → `"Recuo Frontal: 0,50m"`; 12.3456 → `"Recuo Frontal: 12,35m"`.

O número vem do cálculo do Passo 2.3, e não do texto que a cota mostra. O formato de unidade do tipo de cota escolhido não interfere.

### 3.2 Criar a TextNote

1. Tipo: o escolhido no Passo 0.2.
2. Posição: no meio do recuo frontal, entre a divisa da frente e a face do prédio, deslocada para o lado da cota para não ficar em cima dela.
3. `TextNote.Create(doc, vista.Id, posicao, texto, new TextNoteOptions(tipoId) { HorizontalAlignment = HorizontalTextAlignment.Center, Rotation = angulo })`.
   - `angulo`: a direção da frente, ajustada para o texto nunca ficar de cabeça para baixo (entre −90° e +90°). Num lote girado, o texto acompanha a frente.
4. Sem frente ou sem recuo frontal cotado: não criar o texto e avisar.

**Pronto quando:** aparece "Recuo Frontal: 4,00m" dentro do recuo, legível, alinhado com a frente, com o mesmo número da cota de recuo frontal.

### 3.2.b Texto "Alinhamento predial"

O plugin escreve o texto num canto da frente, no lugar em que o arquiteto costuma colocá-lo.

1. Texto fixo: `Alinhamento predial`. Tipo: o mesmo escolhido no Passo 0.2.
2. Canto: o **esquerdo** da frente, visto da rua (ponto 0 do contorno anti-horário).
3. Posição: no prolongamento da frente, **fora do lote**, logo antes do canto, do lado da rua.
   - Recuo em relação ao canto e à linha da frente: **2 mm no papel**, ou seja, `0,002 m × vista.Scale` em metros reais. Assim a distância fica igual em qualquer escala.
   - Fica entre a linha da frente e a cota do perímetro da frente (Passo 2.2), sem encostar em nenhuma das duas.
4. Rotação: a direção da frente, com a mesma regra do texto do recuo, para nunca ficar de cabeça para baixo.
   - Com o texto na rotação normal, alinhar à direita (`HorizontalTextAlignment.Right`), para que ele termine antes do canto.
   - Quando a rotação for invertida para manter o texto legível, o lado também inverte: alinhar à esquerda.
5. Sem frente identificada: não criar e avisar, como no texto do recuo.

**Pronto quando:** num lote retangular e num lote girado, "Alinhamento predial" aparece fora do lote, junto ao canto esquerdo da frente, legível, sem cobrir a divisa nem a cota. Na escala 1:100 e na 1:500, a distância ao canto parece a mesma no papel.

### 3.3 Marcar e substituir o que o plugin criou

1. `Schema` de Extensible Storage com GUID fixo, nome `PranchetaCotas`, campo `string Origem`.
2. Gravar uma `Entity` desse schema em cada cota e texto criados, inclusive o "Alinhamento predial".
3. No começo da transação, apagar só os elementos **da vista ativa** que têm essa entidade. Cotas e textos feitos à mão nunca são tocados.

**Pronto quando:** rodar duas vezes deixa um único conjunto de cotas, e uma cota feita à mão na mesma vista continua lá.

### 3.4 Relatório final

`TaskDialog` com o resumo:
- "Cotas criadas: perímetro 4, recuos 4. Textos inseridos: recuo frontal e alinhamento predial."
- Avisos: lados sem parede paralela, paredes cortina ou curvas ignoradas, diferença entre o valor calculado e o da cota.

---

## Limitações aceitas nesta versão

- **Parede não paralela à divisa:** fica sem cota de recuo, só com aviso. **Decisão do arquiteto (17/12/2026)**, não é pendência.
- Paredes curvas e divisas em arco: sem cota de recuo; divisa em arco também sem cota de perímetro.
- Prédio em vínculo RVT: não cotado.
- Esquina ou duas frentes: uma só frente; texto só do recuo frontal.
- Prédio escalonado: cota só na planta aberta. Rodar em cada planta.
- O comando mede o que está desenhado. Não compara com o recuo exigido pela lei.

## Depois desta versão

- A viabilidade reler a frente gravada no projeto, para não pedir os cantos de novo depois de fechar o Revit.
- Comparar cada recuo medido com o exigido pelo regime e destacar o que não atende.
- Cotar a altura em corte, a partir do nível da calçada e do piso acabado do térreo.

## Ordem de entrega e revisão

| Passo | Entrega | Quem confere |
|---|---|---|
| 0.1 a 0.3 | Botão, janela com as listas do template, preferências | Dev + arquiteto (as listas mostram o que ele espera?) |
| 1.1 a 1.3 | Relatório de divisas e faces, sem criar nada | Dev + arquiteto, num projeto real do escritório |
| 1.4 | Testes de geometria passando | Dev |
| 2.1.a | Frente gravada no projeto pela viabilidade | Dev (fechar e abrir o projeto) |
| 2.1.b, 2.1.c e 2.2 | Frente achada sozinha; cotas do perímetro, inclusive em lote girado | Arquiteto |
| 2.3 | Cotas de recuo | Arquiteto, mudando o reboco |
| 3.1 a 3.4 | Textos do recuo e do alinhamento, substituição e relatório | Arquiteto |
