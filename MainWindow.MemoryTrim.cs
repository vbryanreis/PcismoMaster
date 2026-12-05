using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>
/// Uso de memória em segundo plano: quando a janela fica minimizada por 10 s, coleta o lixo da memória e devolve
/// as páginas não usadas ao Windows (o programa volta a ocupar só o necessário). Ao restaurar, nada muda para o uso.
/// </summary>
public partial class MainWindow
{
    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    private DispatcherTimer? _trimTimer;

    private void MemoryWindowStateChanged(bool minimized)
    {
        if (!minimized)
        {
            _trimTimer?.Stop();
            return;
        }
        if (_trimTimer == null)
        {
            _trimTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _trimTimer.Tick += (_, _) => { _trimTimer.Stop(); TrimWorkingSet(); };
        }
        _trimTimer.Stop();
        _trimTimer.Start();
    }

    private static void TrimWorkingSet()
    {
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using var self = Process.GetCurrentProcess();
            EmptyWorkingSet(self.Handle);
        }
        catch { /* sem efeito visível se falhar: o programa continua normal */ }
    }
}
