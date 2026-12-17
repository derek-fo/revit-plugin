# Prancheta: viabilidade no Revit

Versão 0.2.1. Compara cenários de construção para lotes de Pelotas e desenha a envoltória no Revit.
"Prancheta" é um nome provisório.

## Instalar
1. Instale o .NET SDK 10: https://dotnet.microsoft.com/download
2. Feche o Revit e dê dois cliques em `instalar.bat`.
3. Abra o Revit. Se ele perguntar, permita carregar o suplemento "Prancheta".
4. Na aba **Prancheta**, clique em **Viabilidade**.

### Terreno irregular
1. Vincule ou importe o DWG/DXF do levantamento e deixe uma planta aberta.
2. Em "Forma do terreno", escolha **Irregular** e clique em **Marcar terreno no Revit**.
3. Comece pela **frente**: canto esquerdo e depois o direito, visto da rua. Siga contornando os outros cantos.
4. Depois do último canto, aperte Esc. Também dá para clicar de novo no primeiro.
5. Confira na tela o tipo de cada lado e compare a área com a da matrícula.

Curvas devem ser marcadas com vários pontos. O terreno marcado é tratado como um lote só.

### Nível da calçada e piso do térreo
Antes de desenhar, escolha o nível da calçada, que é o zero do estudo. O plugin sugere o nível com "calçada" ou "passeio" no nome; sem ele, o nível com "terreno"; sem nenhum dos dois, o mais próximo da cota zero.

Em "Piso acabado do térreo", informe quanto o térreo fica acima da calçada (negativo se ficar abaixo). O volume começa nesse piso.
- Prédio recuado: a altura é medida da soleira e vale inteira (Código de Obras, art. 17, §1º). Fica marcado como "a confirmar".
- Prédio no alinhamento: a altura é medida da calçada. Até 5% da altura de desnível não conta; o que passar disso é descontado da altura do prédio (art. 17).
- O plugin mostra o comprimento da rampa acessível (8,33%) necessária para vencer o desnível dentro do lote.

### Terreno retangular
Digite as medidas. Para desenhar, clique nos dois cantos da frente do lote, da esquerda para a direita, visto da rua.

Para desinstalar, apague `Prancheta.addin` e a pasta `Prancheta` em `%AppData%\Autodesk\Revit\Addins\<ano>`.

## Cotas em planta
Abra uma planta e clique em **Cotas** na aba Prancheta. O terreno precisa estar desenhado com linhas de modelo ou de detalhe.

1. Escolha o tipo de cota, o tipo de texto e as linhas do terreno (um estilo de linha ou a seleção na tela).
2. O plugin descobre a frente pela marcação da viabilidade ou pelo texto "Alinhamento predial". Se não conseguir, pede um clique na divisa.
3. Ele cota o perímetro e os recuos até a face de acabamento mais próxima e escreve "Recuo Frontal" e "Alinhamento predial".

Rodar de novo na mesma vista substitui só o que o plugin criou. Parede não paralela à divisa, parede curva e prédio em vínculo não são cotados.

## Ver a tela sem o Revit
Na pasta `previa`, rode `dotnet run` e abra http://localhost:5080.

## Pastas
| Pasta | Conteúdo |
|---|---|
| `cidades` | Regras de cada cidade, com o artigo de cada regime |
| `src/Prancheta.Regras` | Cálculo em C#, sem depender do Revit |
| `src/Prancheta.Revit` | Aba, janela e desenho no Revit |
| `ui` | Tela em React/TypeScript (`npm install` e `npm run build` para alterar) |
| `testes` | Casos validados. Rode `dotnet run` depois de mudar qualquer regra |
| `previa` | Servidor local para ver a tela no navegador |

## Adicionar uma cidade
Copie `cidades/pelotas.json`, troque as regras e deixe `"situacao": "rascunho"`. A tela avisa que as regras não foram conferidas.
Mude para `"validado"` só depois de um arquiteto comparar cada número com a lei.
O formato atual cobre altura, taxa de ocupação, índice máximo, recuos fixos e recuos por altura (R = k × H / 2). Regras de outro tipo exigem mudança no código.

## O que esta versão não faz
Consulta ao GeoPelotas, leitura automática do contorno no DWG, usos e vagas, outorga, recuo lateral fracionado, estudo de sombras, AEIAN, Sítio Charqueador e as demais AEIAC/FEIC.
