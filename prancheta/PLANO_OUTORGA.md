# Plano: outorga onerosa por número de pavimentos

A tela da viabilidade ganha uma seção "Outorga", recolhida por padrão, abaixo do estudo principal. A pessoa sobe ou desce o número de pavimentos com setas e o plugin recalcula na hora a altura, os recuos, a área, o que passa do coeficiente básico e, se ela informar o valor do m² do terreno, a contrapartida.

## Decisões

| Assunto | Decisão |
|---|---|
| O que mostra | **Só números.** O "Desenhar" continua desenhando o estudo principal (EV). A outorga não desenha nada no Revit |
| Valor do m² do terreno (Vt) | Campo **opcional**. Sem ele, mostra a área excedente e o índice I. Com ele, mostra também o valor em R$ |
| Altura básica do CA básico | **20 m**, com 6 pavimentos. O art. 132 ainda diz 19 m, mas o art. 125 passou para 20 m. Mostrar a observação e levar a inconsistência à comissão do Plano Diretor |
| Recuos acima do regime | Mesmo fator `k` da zona (0,35 no art. 125 e 125-A; 0,30 no art. 126), com a altura nova: R = k × H / 2. Marcar como "confirmar" |
| Art. 125-A | **Mantém** a outorga, mas com a observação "confirmar se a outorga vale nas vias do art. 125-A: os arts. 130 a 135 citam só os arts. 125 e 126" |
| Cidade | Só Pelotas. Os números ficam no `pelotas.json`, com artigo |

## Regras (Plano Diretor, arts. 130 a 135)

- **Quando aparece:** zona com `outorga: true` **e** testada somada ≥ 18 m. Fora disso, a seção mostra uma linha só: "Não se aplica: zona sem outorga" ou "Não se aplica: testada menor que 18 m". Lotes vizinhos estreitos só somam testada depois de unificados: manter o aviso de unificação que já existe.
- **Teto de altura:**
  - Art. 125 e 125-A: até 25 m com outorga. As setas param no último pavimento que cabe em 25 m.
  - Art. 126: altura livre com outorga. Acima de 25 m, aviso de **EIV obrigatório**.
- **CA básico** = (projeção com recuos de H = 20 m e TO de 70 %) × 6 ÷ área do terreno.
- **CA máximo** = (projeção com recuos de H = 25 m e TO de 70 %) × 8 ÷ área do terreno.
- **Índice:** I = 1 + (CA máximo − CA básico).
- **Área excedente** = área construída do cenário − CA básico × área do terreno (mínimo 0).
- **Contrapartida** (só com Vt) = área excedente × Vt × I. Marcar como "confirmar": a skill resume a lei como "Vo = Vt × I, sobre a área que excede o CA básico", e esta é a leitura adotada.
- **Garagem:** pavimentos de garagem de uso exclusivo não pagam outorga, mas contam na altura. Nesta versão o plugin não separa garagem: mostrar a observação "pavimentos de garagem de uso exclusivo não entram na área excedente".
- **A partir de quando se paga:** a lei manda comparar com o CA básico (20 m e 6 pavimentos), mas os arts. 125 e 126 já permitem 20 e 25 m sem outorga. Não está claro se a outorga incide desde o CA básico ou só acima da altura do regime. O plugin mostra a área acima do CA básico como número neutro, com a observação "confirmar com a prefeitura a partir de qual altura a outorga é cobrada". Mais um ponto para a comissão.
- **Projeção:** usar a mesma rotina do estudo principal (recuos, TO e forma do lote, inclusive irregular), só trocando a altura. Nada de conta paralela de retângulo.
- **Altura de cada cenário:** térreo + (N − 1) × tipo, com as mesmas alturas de pavimento do estudo principal. A altura que entra nos recuos é a computada, sem as folgas de 5 % e 10 %, como já é feito.

## Passo 1: motor (`Prancheta.Regras`)

1. No `pelotas.json`, um bloco `outorga` com artigo em cada número:
   `testadaMinima: 18`, `alturaBasica: 20`, `pavimentosBasicos: 6`, `alturaMaxima: 25`, `pavimentosMaximos: 8`, `limiteEiv: 25`, e por zona `tetoOutorga` (25 para art125 e art125a; ausente para art126 = livre). Validar no carregamento da cidade, como as outras zonas.
2. Uma função pura `Outorga.Calcular(cidade, entrada, estudo, pavimentos, vt?)` que devolve:
   - `Aplica` e `Motivo` (quando não aplica);
   - `PavimentosMinimo` (os do estudo principal) e `PavimentosMaximo` (pelo teto; para altura livre, um limite prático de 30);
   - `Altura`, `RecuoLateralFundos`, `Projecao`, `AreaConstruida`;
   - `CaBasico`, `CaMaximo`, `Indice`, `AreaExcedente`, `Contrapartida` (null sem Vt);
   - `Passos` (mesmo formato dos passos do estudo, com conta e artigo) e `Observacoes` (as marcadas acima como "confirmar", mais EIV, aeroporto e elevador).
3. Se a projeção ficar zero (recuos maiores que o lote), devolver `Aplica = true` com aviso "o lote não comporta essa altura" e parar o cálculo.
4. Trocar o aviso atual "Este plugin ainda não calcula a outorga" (`Calculadora.cs`, linha 53) por "Veja a seção Outorga".

**Testes** (lote fictício de 20 × 40 m, 800 m², art. 126, sem esquina):
- H = 20 m: R = 3,00; projeção 14 × 33 = 462 m²; CA básico = 462 × 6 ÷ 800 = 3,465.
- H = 25 m: R = 3,75; projeção 12,5 × 32,25 = 403,125 m²; CA máximo = 403,125 × 8 ÷ 800 = 4,03125.
- I = 1,56625.
- Com Vt = 1.000 R$/m², a contrapartida bate com área excedente × 1.000 × 1,56625.
- Mesmo lote com testada de 15 m: `Aplica = false`, motivo da testada.
- Zona geral: `Aplica = false`, motivo da zona.
- Art. 125: as setas não passam de 25 m.
- Art. 126 acima de 25 m: observação de EIV.

**Pronto quando:** os testes acima passam e os números conferem com a conta à mão.

## Passo 2: tela

1. **Seção "Outorga"** abaixo do resultado do estudo principal, **recolhida ao abrir**. O título mostra o resumo mesmo fechada: "Outorga: não se aplica" ou "Outorga: disponível até 25 m".
2. Aberta:
   - Campo "Pavimentos" com setas, começando no número do estudo principal, limitado a mínimo e máximo do motor.
   - Campo opcional "Valor do m² do terreno (R$)", com a ajuda "Definido pela comissão de avaliação da prefeitura. Opcional."
   - Quadro com altura, recuo, projeção, área construída, CA básico, CA máximo, I, área excedente e contrapartida (ou "informe o valor do m² para calcular").
   - Observações em texto discreto; EIV em destaque.
3. Mensagem nova `outorga` na `Janela.cs`, que só chama o motor. Não usa ExternalEvent nem mexe no modelo.
4. Os valores da outorga não entram no estudo gravado, no "Desenhar" nem no quadro de áreas. Trocar a zona, o lote ou a coordenada volta as setas para o número do estudo principal.

**Pronto quando:** num lote do art. 126, subir os pavimentos mostra a projeção diminuindo e a área excedente crescendo; num lote da regra geral, a seção diz "não se aplica" e não abre campos.

## Para levar à comissão do Plano Diretor

1. Altura básica do CA básico: 19 m (art. 132) ou 20 m (art. 125 depois de 2018)?
2. A outorga incide desde o CA básico ou só acima da altura permitida pelo regime da zona?
3. A outorga vale nas vias do art. 125-A?
4. A contrapartida é área excedente × Vt × I?
5. Fator de recuo acima de 20 m (art. 125) e acima de 25 m (art. 126).
