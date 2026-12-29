using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Prancheta.Revit
{
    /// <summary>Configura janelas do plugin (posicionamento sobre o Revit, fechamento conjunto e retorno de foco).</summary>
    internal static class AuxiliarJanelaRevit
    {
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        public static void Reativar(Window janela)
        {
            if (janela == null) return;
            if (janela.WindowState == WindowState.Minimized)
                janela.WindowState = WindowState.Normal;
            janela.Activate();
        }

        public static void ConfigurarJanelaNaoModal(Window janela, IntPtr revitHandle, Action aoEncerrarRevit = null)
        {
            if (janela == null) return;
            janela.ShowInTaskbar = true;
            CentralizarSobreRevit(janela, revitHandle);

            void AoEncerrar()
            {
                if (janela.Dispatcher.HasShutdownStarted) return;
                try
                {
                    janela.Dispatcher.Invoke(() =>
                    {
                        aoEncerrarRevit?.Invoke();
                        janela.Close();
                    });
                }
                catch { }
            }

            Aplicativo.AoEncerrarRevit += AoEncerrar;
            janela.Closed += (s, e) => Aplicativo.AoEncerrarRevit -= AoEncerrar;

            RegistrarRetornoFoco(janela, revitHandle);
        }

        public static void ConfigurarJanelaModal(Window janela, IntPtr revitHandle)
        {
            if (janela == null) return;
            if (revitHandle != IntPtr.Zero)
                new WindowInteropHelper(janela).Owner = revitHandle;
            RegistrarRetornoFoco(janela, revitHandle);
        }

        public static void RegistrarRetornoFoco(Window janela, IntPtr revitHandle)
        {
            if (janela == null) return;
            var estavaAtivaAoFechar = false;

            janela.Closing += (s, e) =>
            {
                if (e.Cancel)
                {
                    estavaAtivaAoFechar = false;
                    return;
                }
                var hwnd = new WindowInteropHelper(janela).Handle;
                estavaAtivaAoFechar = janela.IsActive || (hwnd != IntPtr.Zero && GetForegroundWindow() == hwnd);
            };

            janela.Closed += (s, e) =>
            {
                if (!estavaAtivaAoFechar || Aplicativo.Encerrando) return;
                if (revitHandle == IntPtr.Zero || !IsWindow(revitHandle) || IsIconic(revitHandle)) return;
                SetForegroundWindow(revitHandle);
            };
        }

        private static void CentralizarSobreRevit(Window janela, IntPtr revitHandle)
        {
            if (revitHandle == IntPtr.Zero || !GetWindowRect(revitHandle, out var r))
                return;

            var dpi = 96.0;
            try
            {
                var d = GetDpiForWindow(revitHandle);
                if (d > 0) dpi = d;
            }
            catch { }
            var escala = 96.0 / dpi;

            var wJanela = double.IsNaN(janela.Width) || janela.Width <= 0 ? 900 : janela.Width;
            var hJanela = double.IsNaN(janela.Height) || janela.Height <= 0 ? 700 : janela.Height;

            var revitLeft = r.Left * escala;
            var revitTop = r.Top * escala;
            var revitWidth = (r.Right - r.Left) * escala;
            var revitHeight = (r.Bottom - r.Top) * escala;

            var left = revitLeft + (revitWidth - wJanela) / 2.0;
            var top = revitTop + (revitHeight - hJanela) / 2.0;

            var monitor = MonitorFromWindow(revitHandle, MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(monitor, ref mi))
                {
                    var wLeft = mi.rcWork.Left * escala;
                    var wTop = mi.rcWork.Top * escala;
                    var wRight = mi.rcWork.Right * escala;
                    var wBottom = mi.rcWork.Bottom * escala;
                    left = Math.Max(wLeft, Math.Min(left, wRight - wJanela));
                    top = Math.Max(wTop, Math.Min(top, wBottom - hJanela));
                }
            }

            janela.WindowStartupLocation = WindowStartupLocation.Manual;
            janela.Left = left;
            janela.Top = top;
        }
    }
}
