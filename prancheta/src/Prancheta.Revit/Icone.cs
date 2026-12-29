using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Prancheta.Revit
{
    /// <summary>Desenha o ícone do botão Viabilidade no estilo das elevações da tela.</summary>
    internal static class Icone
    {
        private const int Escala = 2;
        private const double Dpi = 96.0 * Escala;

        public static BitmapSource Viabilidade(int tamanho, bool escuro) =>
            Gerar(tamanho, dc =>
            {
                if (tamanho <= 16) DesenharPequeno(dc, escuro);
                else DesenharGrande(dc, escuro);
            });

        public static BitmapSource PlanosArea(int tamanho, bool escuro) =>
            Gerar(tamanho, dc =>
            {
                if (tamanho <= 16) DesenharAreaPequeno(dc, escuro);
                else DesenharAreaGrande(dc, escuro);
            });

        public static BitmapSource AtualizarQuadro(int tamanho, bool escuro) =>
            Gerar(tamanho, dc => DesenharQuadro(dc, tamanho, escuro));

        public static BitmapSource Inventario(int tamanho, bool escuro) =>
            Gerar(tamanho, dc =>
            {
                if (tamanho <= 16) DesenharInventarioPequeno(dc, escuro);
                else DesenharInventarioGrande(dc, escuro);
            });

        private static BitmapSource Gerar(int tamanho, System.Action<DrawingContext> desenhar)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) desenhar(dc);

            var bmp = new RenderTargetBitmap(tamanho * Escala, tamanho * Escala, Dpi, Dpi, PixelFormats.Pbgra32);
            bmp.Render(visual);

            // Converte para BitmapFrame PNG em memória para funcionar igual a um arquivo .png
            // tanto na faixa de opções e barra rápida do Revit quanto no ícone da janela WPF.
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var ms = new MemoryStream();
            enc.Save(ms);
            ms.Position = 0;

            var frame = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            frame.Freeze();
            return frame;
        }

        private static void DesenharAreaGrande(DrawingContext dc, bool escuro)
        {
            var corPreench = Cor(0x2E, 0x84, 0xB8);
            var corInterna = Cor(0x5C, 0xC3, 0xF2);
            var corBorda = escuro ? Cor(0xD8, 0xE2, 0xEC) : Cor(0x1D, 0x24, 0x2E);
            var corDivisa = escuro ? Cor(0x9A, 0xA7, 0xB8) : Cor(0x5A, 0x6B, 0x7E);

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(5.0, 5.0), true, true);
                g.LineTo(new Point(27.0, 5.0), true, true);
                g.LineTo(new Point(27.0, 17.0), true, true);
                g.LineTo(new Point(17.0, 17.0), true, true);
                g.LineTo(new Point(17.0, 27.0), true, true);
                g.LineTo(new Point(5.0, 27.0), true, true);
            }
            geo.Freeze();

            var fill = new SolidColorBrush(Color.FromArgb(140, 0x2E, 0x84, 0xB8));
            fill.Freeze();
            dc.DrawGeometry(fill, Caneta(corPreench, 1.5), geo);
            dc.DrawGeometry(null, Caneta(corBorda, 1.1), geo);
            dc.DrawLine(Caneta(corDivisa, 1.0, new[] { 2.0, 2.0 }), new Point(5.0, 17.0), new Point(17.0, 17.0));
            dc.DrawRectangle(corInterna, Caneta(corBorda, 0.8), new Rect(20.0, 20.0, 7.0, 7.0));
        }

        private static void DesenharAreaPequeno(DrawingContext dc, bool escuro)
        {
            var corPreench = Cor(0x2E, 0x84, 0xB8);
            var corBorda = escuro ? Cor(0xD8, 0xE2, 0xEC) : Cor(0x1D, 0x24, 0x2E);
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(2.5, 2.5), true, true);
                g.LineTo(new Point(13.5, 2.5), true, true);
                g.LineTo(new Point(13.5, 8.5), true, true);
                g.LineTo(new Point(8.5, 8.5), true, true);
                g.LineTo(new Point(8.5, 13.5), true, true);
                g.LineTo(new Point(2.5, 13.5), true, true);
            }
            geo.Freeze();
            var fill = new SolidColorBrush(Color.FromArgb(140, 0x2E, 0x84, 0xB8));
            fill.Freeze();
            dc.DrawGeometry(fill, Caneta(corPreench, 1.2), geo);
            dc.DrawGeometry(null, Caneta(corBorda, 1.0), geo);
        }

        private static void DesenharInventarioGrande(DrawingContext dc, bool escuro)
        {
            var corFolha = escuro ? Cor(0x2B, 0x35, 0x42) : Cor(0xF4, 0xF7, 0xFA);
            var corBorda = escuro ? Cor(0xD8, 0xE2, 0xEC) : Cor(0x1D, 0x24, 0x2E);
            var corAcento = Cor(0x2E, 0x84, 0xB8);
            var corLinha = escuro ? Cor(0x9A, 0xA7, 0xB8) : Cor(0x5A, 0x6B, 0x7E);

            // Prancha horizontal com selo à direita (representa folha PL-).
            var folha = new Rect(3.0, 6.0, 26.0, 20.0);
            dc.DrawRectangle(corFolha, Caneta(corBorda, 1.2), folha);

            // Faixa do selo à direita.
            var selo = new Rect(22.5, 6.5, 6.0, 19.0);
            dc.DrawRectangle(corAcento, null, selo);
            dc.DrawLine(Caneta(corBorda, 1.0), new Point(22.5, 6.0), new Point(22.5, 26.0));

            // Linhas de inventário dentro da prancha.
            var canetaLinha = Caneta(corLinha, 1.2);
            dc.DrawLine(canetaLinha, new Point(6.5, 11.0), new Point(19.0, 11.0));
            dc.DrawLine(canetaLinha, new Point(6.5, 16.0), new Point(19.0, 16.0));
            dc.DrawLine(canetaLinha, new Point(6.5, 21.0), new Point(15.5, 21.0));
        }

        private static void DesenharInventarioPequeno(DrawingContext dc, bool escuro)
        {
            var corFolha = escuro ? Cor(0x2B, 0x35, 0x42) : Cor(0xF4, 0xF7, 0xFA);
            var corBorda = escuro ? Cor(0xD8, 0xE2, 0xEC) : Cor(0x1D, 0x24, 0x2E);
            var corAcento = Cor(0x2E, 0x84, 0xB8);
            var corLinha = escuro ? Cor(0x9A, 0xA7, 0xB8) : Cor(0x5A, 0x6B, 0x7E);

            var folha = new Rect(1.5, 3.0, 13.0, 10.0);
            dc.DrawRectangle(corFolha, Caneta(corBorda, 1.0), folha);
            dc.DrawRectangle(corAcento, null, new Rect(11.0, 3.5, 3.0, 9.0));
            dc.DrawLine(Caneta(corBorda, 0.8), new Point(11.0, 3.0), new Point(11.0, 13.0));

            var canetaLinha = Caneta(corLinha, 1.0);
            dc.DrawLine(canetaLinha, new Point(3.5, 6.0), new Point(9.5, 6.0));
            dc.DrawLine(canetaLinha, new Point(3.5, 9.5), new Point(8.0, 9.5));
        }

        private static void DesenharGrande(DrawingContext dc, bool escuro)
        {
            var corPredio = Cor(0x2E, 0x84, 0xB8);
            var corVitrine = Cor(0x5C, 0xC3, 0xF2);
            var corPiso = Cor(0x1D, 0x24, 0x2E);
            var corBorda = escuro ? Cor(0xD8, 0xE2, 0xEC) : Cor(0x1D, 0x24, 0x2E);
            var corChao = escuro ? Cor(0xC6, 0xD2, 0xDF) : Cor(0x2B, 0x34, 0x40);
            var corDivisa = escuro ? Cor(0x9A, 0xA7, 0xB8) : Cor(0x5A, 0x6B, 0x7E);
            var corLimite = escuro ? Cor(0x8F, 0xA1, 0xB8) : Cor(0x62, 0x74, 0x8A);

            // Linha tracejada do limite de altura no topo (6 traços simétricos em 28 DIP).
            var canetaLimite = Caneta(corLimite, 1.0, tracejado: new[] { 3.0, 2.0 });
            dc.DrawLine(canetaLimite, new Point(2.0, 3.5), new Point(30.0, 3.5));

            // Corpo do edifício (5 pavimentos: térreo mais alto + 4 pavimentos tipo).
            var predio = new Rect(8.5, 5.5, 15.0, 22.0);
            dc.DrawRectangle(corPredio, null, predio);

            // Lajes entre pavimentos.
            var canetaPiso = Caneta(corPiso, 0.75);
            foreach (var y in new[] { 9.5, 13.5, 17.5, 21.5 })
                dc.DrawLine(canetaPiso, new Point(9.0, y), new Point(23.0, y));

            // Fachada ativa / vitrine no térreo.
            var vitrine = new Rect(10.5, 23.0, 11.0, 4.5);
            dc.DrawRectangle(corVitrine, Caneta(corPiso, 0.7), vitrine);

            // Contorno do edifício por cima das lajes para ficar nítido.
            dc.DrawRectangle(null, Caneta(corBorda, 1.0), predio);

            // Marcas das divisas laterais do lote (mostrando os recuos).
            var canetaDivisa = Caneta(corDivisa, 1.0);
            dc.DrawLine(canetaDivisa, new Point(4.5, 25.0), new Point(4.5, 30.0));
            dc.DrawLine(canetaDivisa, new Point(27.5, 25.0), new Point(27.5, 30.0));

            // Linha do chão / calçada (alinhada em pixels inteiros: y = 27..29).
            dc.DrawLine(Caneta(corChao, 2.0), new Point(2.0, 28.0), new Point(30.0, 28.0));
        }

        private static void DesenharPequeno(DrawingContext dc, bool escuro)
        {
            var corPredio = Cor(0x2E, 0x84, 0xB8);
            var corVitrine = Cor(0x5C, 0xC3, 0xF2);
            var corPiso = Cor(0x1D, 0x24, 0x2E);
            var corBorda = escuro ? Cor(0xD8, 0xE2, 0xEC) : Cor(0x1D, 0x24, 0x2E);
            var corChao = escuro ? Cor(0xC6, 0xD2, 0xDF) : Cor(0x2B, 0x34, 0x40);
            var corDivisa = escuro ? Cor(0x9A, 0xA7, 0xB8) : Cor(0x5A, 0x6B, 0x7E);
            var corLimite = escuro ? Cor(0x8F, 0xA1, 0xB8) : Cor(0x62, 0x74, 0x8A);

            // 4 traços simétricos em 14 DIP: 2+2+2+2+2+2+2 = 14.
            dc.DrawLine(Caneta(corLimite, 1.0, tracejado: new[] { 2.0, 2.0 }), new Point(1.0, 1.5), new Point(15.0, 1.5));

            var predio = new Rect(4.5, 3.5, 7.0, 10.0);
            dc.DrawRectangle(corPredio, null, predio);

            var canetaPiso = Caneta(corPiso, 0.7);
            dc.DrawLine(canetaPiso, new Point(5.0, 6.5), new Point(11.0, 6.5));
            dc.DrawLine(canetaPiso, new Point(5.0, 9.5), new Point(11.0, 9.5));

            dc.DrawRectangle(corVitrine, Caneta(corPiso, 0.6), new Rect(6.0, 11.0, 4.0, 2.5));
            dc.DrawRectangle(null, Caneta(corBorda, 1.0), predio);

            var canetaDivisa = Caneta(corDivisa, 1.0);
            dc.DrawLine(canetaDivisa, new Point(2.5, 11.5), new Point(2.5, 15.0));
            dc.DrawLine(canetaDivisa, new Point(13.5, 11.5), new Point(13.5, 15.0));

            dc.DrawLine(Caneta(corChao, 1.5), new Point(1.0, 13.75), new Point(15.0, 13.75));
        }

        private static void DesenharQuadro(DrawingContext dc, int tamanho, bool escuro)
        {
            var s = tamanho / 16.0;
            var corFundo = escuro ? Cor(0x2B, 0x34, 0x40) : Cor(0xF0, 0xF4, 0xF8);
            var corCabecalho = Cor(0x06, 0x96, 0xD7);
            var corBorda = escuro ? Cor(0x8D, 0x9D, 0xB0) : Cor(0x47, 0x55, 0x69);
            var corLinha = escuro ? Cor(0x52, 0x60, 0x71) : Cor(0x94, 0xA3, 0xB8);

            var quadro = new Rect(2.0 * s, 2.0 * s, 12.0 * s, 12.0 * s);
            dc.DrawRectangle(corFundo, null, quadro);
            dc.DrawRectangle(corCabecalho, null, new Rect(2.0 * s, 2.0 * s, 12.0 * s, 3.0 * s));

            var canetaGrade = Caneta(corLinha, 0.8 * s);
            dc.DrawLine(canetaGrade, new Point(2.0 * s, 8.0 * s), new Point(14.0 * s, 8.0 * s));
            dc.DrawLine(canetaGrade, new Point(2.0 * s, 11.0 * s), new Point(14.0 * s, 11.0 * s));
            dc.DrawLine(canetaGrade, new Point(9.0 * s, 5.0 * s), new Point(9.0 * s, 14.0 * s));

            dc.DrawRectangle(null, Caneta(corBorda, 1.0 * s), quadro);
        }

        private static SolidColorBrush Cor(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Pen Caneta(Brush brush, double espessura, double[] tracejado = null)
        {
            var pen = new Pen(brush, espessura);
            if (tracejado != null) pen.DashStyle = new DashStyle(tracejado, 0);
            pen.Freeze();
            return pen;
        }
    }
}
