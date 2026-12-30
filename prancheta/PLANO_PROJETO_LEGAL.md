# Plano: análise do projeto legal

Um botão que confere as folhas do projeto legal antes do envio à prefeitura e aponta o que costuma voltar para correção. As regras vêm de pareceres reais de analistas e de um projeto de referência, ambos fora do repositório.

| Item | Valor |
|---|---|
| Situação | Passo 1B concluído (motor, leitura, janela e conferência manual). Próximo: Passo 4 (marcações) |
| Data | 23/12/2026, revisto em 30/12/2026 |
| Base | `derek-fo/projeto_legal` |

Implemente **um passo por vez**, na ordem. Não comece o seguinte antes de o anterior estar aceito.

---

## Decisões do arquiteto

| Assunto | Decisão |
|---|---|
| O que é analisado | As folhas do Revit cujo número começa com **`PL-`** e o que está colocado nelas. Não analisa PDF |
| Tipos de projeto | Casas e edifícios residenciais; às vezes, comerciais |
| Resultado | **OK**, **Corrigir**, **Conferir à mão** ou **Não se aplica** (quando o grupo foi lido e não há nada a conferir) |
| Item não lido | Nunca vira OK. Vira "Conferir à mão", com o motivo |
| Marcações | O plugin pode pôr textos, linhas e círculos nas folhas para apontar possíveis erros |
| Modelo | A análise não altera paredes, cotas, textos nem vistas do arquiteto |
| Ordem | O que a prefeitura mais pede aparece primeiro |
| Perspectiva 3D | Não é exigida |
| Padrão das folhas | O do escritório difere do projeto de referência. Organização diferente não é erro |
| Assinatura | **Não é conferida.** É feita depois de gerar os PDFs. Campo de assinatura vazio não é erro |
| Recuo de fundos | Até 10 m: 3,00 m (PD 123, V). Regime de 13 m: R = 0,4 × H / 2 (PD 124, §1º, a). Ver REC-4 |
| Quadro de áreas | Só o quadro **desenhado pelo plugin** é conferido, pelos textos marcados. Quadro antigo, em linhas e textos soltos: "Conferir à mão", com a sugestão de desenhar pelo plugin |
| Situação | O DWG é só fundo. O terreno é cotado com cotas do Revit, e essas medidas têm de bater com as das plantas |
| Matrícula | Nunca vai nas folhas. As medidas são digitadas na janela |
| Revisão e data | Iguais em todas as folhas `PL-`. Diferença é erro |
| Integração | Viabilidade, quadro de áreas e projeto legal vão usar os mesmos dados, em outra etapa |

## Regras do módulo

1. As regras e comparações ficam em `Prancheta.Regras`, sem Revit, com testes.
2. A API do Revit só é chamada dentro de um comando ou `ExternalEvent`.
3. O plugin só apaga o que ele criou, reconhecido por Extensible Storage. Nunca por cor, nome ou texto.
4. Exigências e artigos ficam em `cidades/pelotas.projeto-legal.json`. Números que já existem em `pelotas.json` são lidos de lá, não copiados.
5. Nenhum nome, endereço, protocolo ou valor de projeto real no repositório, nem em testes. Usar dados fictícios.
6. Os nomes de métodos do Revit citados aqui precisam ser confirmados na documentação da versão usada.

---

## Padrão das folhas do escritório

Visto em um projeto de casa já aprovado. Confirmar no Revit com o Passo 0.

- Folhas `PL-001`, `PL-002`... sem total ("x/13"). Conteúdo típico: situação, localização e quadro; plantas e cobertura; cortes; fachadas.
- Selo com projeto, endereço, proprietários e CPF, responsável técnico, status, escala, data, conteúdo e número. A tabela de revisões fica acima dele.
- Quadro de áreas com projeção, pavimentos, total, taxa de ocupação, altura, permeabilidade e índice.
- Porta: `80x210`. Janela: `180x140/0,90` (largura x altura / peitoril).
- Muros e fechamentos descritos por texto junto de cada face. Ambientes com nome e "A= 0,00 m²".
- Cortes identificados pela folha de destino, como `PL-003`.
- Escala "Como indicada" quando há mais de uma.

A distância até a esquina pode vir em trechos. Nesse caso, o plugin soma os trechos e sugere escrever o total: a prefeitura já perguntou duas vezes por falta dele.

**Calibração:** um projeto aprovado serve de teste contra alarme falso. O que ele não tinha e a prefeitura aceitou (norte, fotos do entorno, laudo de parede fina, dados da escada) sai como "Conferir à mão", nunca como "Corrigir".

**Casa unifamiliar:** pelo CO 102, os arts. 104 a 129 e 136 a 144 são recomendação. Para casas, PAR-1, ESC-1 (medidas do degrau), ESQ-2 e PED-1 nunca saem como "Corrigir".

## Regras de conferência

**Tipo:** C = casa, M = multifamiliar, N = comercial, T = todos.
**Modo:** A = automático; P = o plugin procura e, na dúvida, manda conferir; V = sempre conferir à mão.

Os artigos foram citados em pareceres. "CO" é o Código de Obras e "PD" o Plano Diretor. No JSON, cada regra recebe `"conferidoNaLei": false` até alguém comparar com o texto da lei.

### Prioridade alta

| ID | Conferir | Fonte | Tipo | Modo |
|---|---|---|---|---|
| PAS-1 | Passeio detalhado: largura, tipo de piso, inclinação e rampa de veículos | CO 84 a 100 | T | P |
| PAS-2 | Largura do passeio igual à da Certidão de Alinhamento (valor informado na janela) | parecer | T | P |
| PAS-3 | Inclinação transversal do passeio entre 1 % e 2 % | parecer | T | P |
| PAS-4 | Rampa de veículos: até 1,00 m na transversal; até 50 % da testada; espaçamento entre rampas | CO 97, 205 §3º, 99 | T | P |
| PAS-5 | Piso tátil direcional indicado; a 0,60 m do alinhamento, ou seguindo o dos lindeiros | parecer | T | P |
| FEC-1 | Altura dos muros e fechamentos indicada em **todas** as faces do lote | CO 146 e 147 | T | P |
| FEC-2 | Fechamento frontal e no recuo de ajardinamento: tipo indicado e, se for vazado, mínimo de 70 % de vazios. Sem fechamento, isso precisa estar escrito | CO 147 | T | P |
| FEC-3 | Tipo de portão de veículos indicado. Basculante: recuo mínimo de 0,80 m do alinhamento | CO 130 §5º | T | P |
| SIT-1 | _(Coberta pela SIT-5)_ Planta de situação com as medidas do lote iguais às da matrícula (valores informados) | parecer | T | P |
| SIT-5 | Cotas do terreno na situação iguais às medidas informadas da matrícula; localização e plantas também conferidas | parecer | T | A |
| SIT-2 | Distância até a esquina igual à da matrícula. Aceitar soma de trechos e pedir que o total esteja escrito | parecer | T | P |
| SIT-3 | Três logradouros com nome e norte indicado | parecer | T | P |
| SIT-4 | Limites do lote em todas as plantas baixas, coerentes com a planta de situação | parecer | T | P |
| SEL-1 | Selo de **todas** as pranchas com nome e CPF ou CNPJ de **todos** os proprietários | parecer | T | A |
| SEL-2 | Endereço e número iguais aos informados e iguais entre pranchas. Em unificação, todos os lotes | parecer | T | A |
| PER-1 | Áreas permeáveis em planta, com m² de cada uma e tipo de revestimento | CO 21 | T | P |
| PER-2 | Soma das áreas permeáveis das plantas (ambientes ou regiões, sem os marcados como não computáveis) igual à do quadro e, no mínimo, 20 % do terreno | CO 21 | T | A |
| PER-3 | Vegetação com arborização indicada | CO 21 | T | V |

### Prioridade média

| ID | Conferir | Fonte | Tipo | Modo |
|---|---|---|---|---|
| JAN-1 | Distância de cada janela voltada para a divisa até o terreno vizinho cotada | Código Civil 1301 | T | P |
| SAC-1 | Altura da divisória da sacada voltada para o vizinho | CO 133; Código Civil 1301 | T | P |
| QUA-1 | Quadro de áreas presente; somas, taxa de ocupação e índices fecham | parecer | T | A |
| QUA-5 | Limites do quadro coerentes: o valor em m² corresponde ao percentual sobre o terreno | parecer | T | A |
| QUA-2 | Unidades privativas, unidades PcD e vagas no quadro (PcD mínimo de 3 % arredondado para cima — critério do escritório, sem citar artigo; não compara unidades com o desenho) | critério do escritório; parecer | M | A |
| QUA-3 | Número de unidades comerciais, área privativa de cada uma e vagas no quadro | parecer | N | A |
| QUA-4 | Reforma: existente com Habite-se, a regularizar, a demolir, a construir e total coerentes | parecer | T | A |
| ESQ-1 | Todas as portas e janelas com dimensões na planta | parecer | T | A |
| ESQ-3 | O mesmo código (ex.: `P01`) não pode identificar esquadrias de medidas diferentes | coerência | T | A |
| ESQ-2 | Iluminação e ventilação mínimas por ambiente | parecer; fração a confirmar no CO | T | V |
| VAG-1 | Vagas indicadas e cotadas, com comprimento mínimo de 5,00 m | CO 159 | M, N | P |
| VAG-2 | Vaga PcD delimitada, com faixa de transição e dimensões | NBR 9050 | M, N | P |
| VAG-3 | Sem manobra sobre o passeio | parecer | M, N | V |
| FOT-1 | Levantamento fotográfico do imóvel e do entorno (na folha ou como anexo) | parecer | T | P |

### Prioridade normal

| ID | Conferir | Fonte | Tipo | Modo |
|---|---|---|---|---|
| ALT-2 | Altura do quadro igual à cotada nos cortes. Se alguma cota dos cortes bater, OK; se nenhuma bater, "Conferir à mão" com os valores e lembrar que o telhado pode não contar | parecer; CO 17 a 20 | T | P |
| ALT-1 | Altura da edificação dentro do limite da Viabilidade | PD, conforme o regime | T | A |
| REC-1 | Recuos indicados e cotados, dentro dos limites | PD | T | P |
| REC-2 | Construção no recuo de fundos com a altura indicada. Um parecer limitou a 4,00 m | parecer, a confirmar | T | P |
| REC-3 | Pergolado no recuo indicado como "sem cobertura" | parecer | T | P |
| REC-4 | Recuo de fundos: até 10 m, mínimo de 3,00 m. Regime de 13 m, R = 0,4 × H / 2, com H apurado pelo CO (13 m → 2,60 m). Entre R e 3,00 m: "Conferir à mão", com o texto "atende ao art. 124; um analista já pediu 3,00 m" | PD 123, V; 124, §1º, a, e §3º | T | P |
| BAL-1 | Balanço indicado e dentro do limite | CO 132 | T | P |
| PAR-1 | Parede externa com menos de 0,22 m: lembrar do laudo técnico e da ART do laudo | CO 127, par. único | T | A |
| NIV-1 | Níveis em todas as plantas, inclusive garagem, e iguais aos dos cortes | parecer | T | A |
| ESC-1 | Escada cotada; degraus × altura = desnível entre pisos | CO 140 e 141 | T | A |
| ESC-2 | Área de resgate cotada e indicada na escada | parecer | M | P |
| PED-1 | Pé-direito indicado nos cortes, mínimo de 2,50 m | parecer | T | A |
| GUA-1 | Guarda-corpo de sacada indicado, mínimo de 1,10 m. Somar a mureta e o guarda-corpo sobre ela | NBR 14718 | T | P |
| ACE-1 | Acesso acessível até as áreas comuns ou de atendimento | NBR 9050 | M, N | V |
| ACE-2 | Sanitário PcD com giro de 1,50 m livre de louças | NBR 9050 | M, N | P |
| ACE-3 | Corredor de uso comum com mínimo de 1,20 m; 1,50 m livre em frente ao elevador | NBR 9050; parecer | M, N | P |
| ACE-4 | Unidades PcD identificadas e com mobiliário | parecer | M | P |
| SAN-1 | Número de sanitários | CO 223 | N | V |

### Coerência das folhas (não vem de parecer; evita retrabalho)

| ID | Conferir | Modo |
|---|---|---|
| FOL-1 | Numeração sem falha ou repetição e total correto, se o selo tiver total | A |
| FOL-2 | Data e revisão iguais em todas as folhas `PL-` | A |
| FOL-10 | Data de revisão ou de emissão no futuro, ou anterior à da revisão que ela sucede | A |
| FOL-11 | Campo com o valor padrão do modelo: data de emissão mais de 365 dias anterior à do projeto, data no padrão americano (mês/dia) ou texto como "insira aqui" | A |
| FOL-12 | Vínculo DWG, imagem ou PDF não encontrado em vista da folha: a base pode sair em branco na impressão | A |
| FOL-3 | Título do selo cita as vistas da folha | P |
| FOL-4 | Escala escrita igual à da vista. Várias escalas: "indicada" | A |
| FOL-5 | Marcas de corte apontam para uma folha que existe e contém o corte | A |
| FOL-6 | Conjunto mínimo presente: situação, localização e cobertura, plantas, cortes e fachadas | P |
| FOL-7 | Ambientes com nome e área nas plantas | A |
| FOL-9 | Título de vista com nome interno do Revit (ex.: começa com "PL - N3 -") | A |
| FOL-8 | Cota com valor digitado por cima ou texto vazio | A |

---

## Passo 0: inventário das folhas

O PDF mostra o resultado, mas não como ele foi feito no Revit (parâmetro, texto, tabela, linha ou vínculo). Antes das regras, um comando temporário grava um relatório local, **fora do repositório**, com cada folha `PL-`:

- número, nome e parâmetros do selo;
- vistas: tipo, nome, escala, nível e posição;
- contagem e exemplos de textos, identificadores, cotas, ambientes, níveis, tabelas, imagens e vínculos DWG/PDF.

**Pronto quando:** o arquiteto confere o relatório de uma casa e de um edifício, e fica definido onde está cada dado no padrão do escritório.

### O que o Passo 0 mostrou

Lido em um projeto de casa. Falta repetir com um edifício, sem travar o Passo 1.

| Dado | Onde está | Como ler |
|---|---|---|
| Proprietário, endereço, status | Informações do projeto | Parâmetros. A API não mostra quais o selo imprime: campo preenchido não prova que ele aparece |
| Revisões | Revisões da folha | API de revisões, não a tabela do selo |
| Cotas | Cotas do Revit, em cadeia | Valor numérico interno em metros. O texto exibido mistura m e cm e não serve para comparar |
| Portas e janelas | Identificadores | Conferir o texto do identificador, que é o impresso. A medida da família pode ter alguns centímetros a menos |
| Fachada envidraçada | Parede cortina com identificador próprio | Tratar como esquadria |
| Vegetação | Ambientes nomeados | Somar pelo nome, separando "não computável" |
| Muros, recuos, calçada, inclinação | Textos | Busca com sinônimos |
| Altura e níveis | Cotas de nível e cotas dos cortes | Valor numérico |

**Cuidado com a visibilidade:** o coletor por vista devolve elementos de outros pavimentos, e nos cortes e fachadas devolve o que está escondido atrás de paredes. Para plantas, filtrar pelo nível do elemento. Em cortes e fachadas, usar só cotas, textos e identificadores. Famílias aninhadas (com `SuperComponent`) não contam como janela.

## Passo 1: motor

**Entregar em duas partes.** O Passo 1A tem a base e as regras de coerência, que não dependem de interpretar a lei. O Passo 1B tem as demais.

- **1A:** itens 1 a 6 abaixo e as regras FOL-1, 2, 4, 5, 7, 8, 9, 10, 11, 12; SEL-1, 2; SIT-5; QUA-1, 5; PER-2; ESQ-1, 3; ESC-1; ALT-2.
- **1B:** as outras regras das tabelas.

1. Modelo neutro das folhas (`FolhaLida`, `VistaLida`, `TextoLido`, `CotaLida`, `AmbienteLido` etc.), sem tipos do Revit. Cada grupo informa se foi lido, está vazio ou não pôde ser lido.
2. Regras no JSON: id, título, prioridade, tipos de projeto, modo, artigo, `conferidoNaLei`, termos de busca e mensagem.
3. `AnaliseProjetoLegal.Executar(folhas, dados, cidade)` devolve os achados: regra, situação, folha, vista, elemento, posição (se houver), mensagem e **o que foi encontrado**.
4. Busca de texto sem acento e sem diferença entre maiúsculas, com sinônimos no JSON (passeio/calçada, PNE/PcD).
5. Tolerâncias: 0,01 m, 0,01 m² e 0,01 ponto percentual, no JSON. Na escada, aceitar até 1 mm por degrau de arredondamento.
6. Encontrar uma palavra não prova que a exigência foi atendida. Em modo P, só há OK quando o dado exigido foi lido, não apenas o termo. Erro igual em várias folhas vira **um** achado, com a lista das folhas.

**Testes:** cada regra A com um caso certo, um errado e um sem dado (que não pode dar OK); filtro por tipo de projeto; número brasileiro ("1.234,56 m²").

## Passo 2: leitura no Revit

- Folhas `PL-`, ignorando espaços e maiúsculas. Nenhuma encontrada: avisar e parar.
- Ler selo, textos, identificadores, cotas, ambientes, níveis, esquadrias, escadas, tabelas e legendas visíveis em cada vista.
- Nesta primeira entrega (20 regras do 1A), lê só o necessário para essas 20 regras.
- Imagem, PDF e DWG não são lidos: os itens que dependem deles viram "Conferir à mão".
- Limites vêm do `EstudoGravado`. Sem estudo, as regras de lei viram "Conferir à mão", com o aviso "rode a Viabilidade".
- `FOL-9`: ignora viewport cujo tipo não mostra título; `FOL-12`: só situação, localização, plantas e a própria folha, um achado por vínculo (diferencia `NotFound` de `Unloaded`/workset fechado).
- `PER-2`: lê pisos permeáveis visíveis na planta (qualquer nível), deduplicados por `ElementId` no motor; falha de leitura vira `Conferir à mão`.
- Quadro antigo: reconhecido também por dois termos ("taxa de ocupação", "índices urbanísticos", "índice de aproveitamento") ou "quadro de áreas" nos textos das folhas `PL-` e vistas (incluindo legendas).

**Pronto quando:** analisar não cria transação e não marca o arquivo como modificado.

## Passo 3: botão e janela

Botão **"Projeto legal"**, no painel "Estudos".

1. Antes de analisar: tipo de projeto, proprietários, CPF/CNPJ, endereço, número, medidas do terreno (sugeridas pelo estudo gravado, se houver), **largura do passeio (m)**, **distância até a esquina (m)** e, quando o tipo for **Multifamiliar**, quatro campos inteiros opcionais: **"Unidades privativas"**, **"Unidades PcD"**, **"Vagas"** e **"Vagas PcD"** (recusando negativo, decimal e PcD maior que o total com aviso ao lado do campo; trocar o tipo esconde os campos sem apagar os valores; salvar avisa para rodar `"Atualizar quadro"`). Tudo é opcional; o que faltar deixa a regra em "Conferir à mão". Os dados pessoais ficam só no arquivo do projeto (gravados ao clicar em "Salvar dados") e não vão para log.
2. Resultado: totais por situação (tipo analisado e totais dos cartões, incluindo **Conferidos por você** à parte, com quebra de linha em janela estreita) e lista ordenada por situação (`Corrigir`, `Conferir à mão`, `OK`, `Não se aplica`), depois prioridade e código, com filtro por folha e situação (`Conferidos por você` e `OK e Não se aplica` recolhidos). Cada item mostra o que foi encontrado (em `ESQ-1`, `"Porta sem código"` / `"Janela sem código"` no lugar do ID) e os locais clicáveis (até 8, com "mostrar todos" e link "folha"). Data no padrão americano aparece só em `FOL-11`; texto padrão encontrado só nos parâmetros do projeto vira `Conferir à mão` em cartão separado (na folha/selo/vistas segue `Corrigir`); quadro antigo agrupa `PER-2`, `QUA-1`, `QUA-5` e `ALT-2` em um só cartão `Conferir à mão`; e `SEL-1` busca o CPF/CNPJ em todos os parâmetros (exceto Id/caminho/data) e textos do selo/folha, exibindo apenas os dois últimos dígitos.
3. Clicar no item abre a vista original do elemento (preferindo a planta do nível dele, nunca cobertura se houver planta), seleciona e aproxima com `ZoomAndCenterRectangle` (ou abre a folha para itens direto na folha). Em `FOL-13`, há um link por vista e tipo de cota (selecionando todas as cotas daquele tipo na vista), e `Metros e centímetros` (`UnitTypeId.MetersCentimeters`) também é aceito como metros.
4. **Passo 1B — primeira parte concluída:** entraram `NIV-1` (com confirmação da garagem exibida mesmo havendo outros achados), `ESC-2`, `VAG-2`, `PER-3`, `REC-4`, o cartão único `Acessibilidade` (`ACE-2`, `ACE-3`, `ACE-4`) e `FOL-13` (cotas em metros nas vistas principais), com leitura de `SpotElevation` (`DentroDeAmbiente`, `Origin.Z`), `IndependentTag` e `AnnotationSymbol` em grupo separado (`Anotacoes`), escolha obrigatória do tipo de projeto sem dado salvo/estudo, altura do estudo gravado e tempo de leitura na barra de status.
5. **Passo 1B — segunda parte concluída:** conferência manual (`Já conferi` com observação opcional em `Conferir à mão`, `Não se aplica` com motivo obrigatório em `Conferir à mão` e `Corrigir`, grupo recolhido `"Conferidos por você"` com data, motivo e `Desfazer`, salvo em Extensible Storage por assinatura SHA-256 versionada sobre a base completa de cada regra — incluindo valores lidos, descrições de locais e textos do quadro antigo quando identificáveis, avisando quando não for possível identificá-los — sem gravar a base, dados pessoais nem mensagem; registros de versão anterior voltam a pendente com aviso e registros ilegíveis avisam sem sobrescrever; aviso sem perder o texto em documento somente leitura ou em uso por outra pessoa); campos `"Largura do passeio (m)"` e `"Distância até a esquina (m)"`; e os cartões `Passeio` (`PAS-1` a `PAS-5`, absorvendo `PAS-5`, largura confirmada só em situação, localização e térreo — indeterminada em `"Possível, confirme se é do passeio"` e demais pavimentos ignorados — exigindo menção a passeio/calçada para confirmar piso e inclinação e incluindo a cota de 0,60 m nos links), `Muros e fechamentos` (`FEC-1` a `FEC-3`, aceitando alturas em `cm`), `Situação` (`SIT-2` a `SIT-4`, comparando o núcleo da rua do endereço mesmo sem `Rua/Av.`, sem contar nome de rua com `"Norte"` como norte e deduplicando logradouros entre textos e vistas; `SIT-1` já coberta por `SIT-5`), `PER-1` (com relação por proximidade de posição para pisos/regiões) e `FOL-6`. Na janela, a linha `"Encontrado"` é ocultada quando só repete a mensagem e quebras de linha nos rótulos dos links viram espaço, sem alterar a assinatura.
6. **Passo 1B — lote final concluído (1B completo; próximo passo: Passo 4 — marcações):** cartões agrupados em `Conferir à mão` (busca por palavra inteira, limites e termos em `pelotas.projeto-legal.json` com `"conferidoNaLei": false` e divisor de balanço lido de `pelotas.json`, citando CO 102 em Casa para `PAR-1`, `ESQ-2` e `PED-1`): `Recuos e divisas` (`REC-1` a `REC-4`, `BAL-1`, `JAN-1`, absorvendo `REC-4` com 2,60 m e 3,00 m e sem pedir Viabilidade em Casa), `Alturas e proteções` (`PED-1`, `GUA-1`, `SAC-1`, `PAR-1` com leitura de paredes externas função Exterior < 0,22 m sem cortina/muros, e `ALT-1` em Multifamiliar/Comercial contra o estudo gravado), `Vagas` (`VAG-1`, `VAG-3` com famílias `OST_Parking` e cotas ≥ 5,00 m; `VAG-2` mantido), `Quadro: unidades e vagas` (`QUA-2` em Multifamiliar conferindo automaticamente os grupos `Unidades` e `Vagas` no quadro do plugin — `Conferir à mão` sem campos preenchidos, `Corrigir` se o quadro divergir dos dados salvos, `Conferir à mão` se unidades PcD estiver abaixo do mínimo de 3 % arredondado para cima pelo critério do escritório sem citar artigo ou se vagas divergirem do `VAG-1`, e `OK` quando tudo estiver coerente, sem comparar unidades com o desenho; `QUA-3` em Comercial e `QUA-4` em reforma mantidos; absorvidos no cartão único do quadro antigo quando não é do plugin), `Acessibilidade` absorvendo `ACE-1` e `SAN-1` (Comercial), `Lembretes finais` (`FOT-1` com imagens nas folhas e `ESQ-2` sem calcular nem citar fração) e `FOL-3` (comparando título/conteúdo do selo com os tipos de vista da folha, ignorando a capa, `Não se aplica` sem diferença e avisando uma única vez quando o campo não é encontrado).
7. Texto fixo: "Esta conferência não substitui a análise da prefeitura."

## Passo 4: marcações

1. Só ao clicar em **"Marcar nas folhas"**. Analisar não marca.
2. Item com posição: círculo ou retângulo, linha de chamada e texto curto com o ID ("ESC-1: 15 × 17,5 cm = 2,63 m; desnível 2,65 m").
3. Item sem posição (algo que falta): lista ao lado da folha, **fora da borda do selo**.
4. Vermelho para "Corrigir" e laranja para "Conferir". Estilo de linha e tipo de texto próprios, "Prancheta - Revisão".
5. Criar na folha, não na vista, para não aparecer em outros lugares. Converter a posição da vista para a folha considerando escala, recorte e rotação. Se a conversão não for confiável, usar a lista lateral.
6. Marcar de novo substitui as marcações anteriores do plugin.
7. **"Limpar marcações"** remove todas as do plugin e só elas. Enquanto houver marcações, a janela avisa: "limpe antes de emitir".
8. Uma transação por ação, para um único Ctrl+Z. Folha em uso por outra pessoa: pular e informar.

**Pronto quando:** marcar, salvar, reabrir e limpar deixa as folhas como antes, inclusive com um círculo desenhado à mão que não pode sumir; e a marca cai no lugar certo em vista girada e em 1:50 e 1:100.

## Fora desta versão

- Corrigir o projeto automaticamente.
- Ler PDF, imagem ou DWG, e acessar o sistema da prefeitura.
- Unir os dados com o quadro de áreas. Deixar só uma interface para receber áreas medidas; hoje os valores são lidos do quadro que está na folha.

## Recuo de fundos: o que a lei diz

- PD 123, V (até 10 m): fundos de no mínimo 3,00 m.
- PD 124, §1º, a (até 13 m): R = (0,4 × H) / 2 nos dois lados **e nos fundos**. H é a "altura final da edificação", apurada pelos critérios do Código de Obras (§3º). A Lei 6.636/2018 manteve essa alínea.
- Leitura adotada: as folgas do CO não entram em H; com 13 m, R = 2,60 m. É o que a Viabilidade já faz. **Não mudar o motor.**
- Quem usa a altura real chega a um recuo maior. Por isso o aviso em REC-4.

## Em aberto

1. **Permeabilidade:** há orientações diferentes sobre exigir os 20 % só em área vegetada ou aceitar piso drenante no total. Por isso PER-3 é "Conferir à mão".
2. **Multifamiliar:** a prefeitura mencionou novas diretrizes, ainda não conhecidas.

## Ordem de entrega

| Passo | Entrega | Quem confere |
|---|---|---|
| 0 | Inventário das folhas | Arquiteto, com dois projetos |
| 1A | Motor e regras de coerência, com testes | Dev |
| 1B | Demais regras, com testes | Dev |
| 2 e 3 | Leitura e janela (primeiro com as 20 regras do 1A; depois 1B e "Não se aplica" manual) | Arquiteto, no Revit |
| 4 | Marcar e limpar | Arquiteto, numa cópia do projeto |
