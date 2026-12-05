using System.Windows;
using ResetExplode.Modular;

namespace ResetExplode;

/// <summary>FERRAMENTAS · Antivírus (Defender): status, atualização de assinaturas, varreduras com confirmação e detecções recentes.</summary>
public partial class MainWindow
{
    private readonly PowerShellRunner _defPs = new();
    private CancellationTokenSource? _defCts;

    private void InitDefender() => _ = DefRefreshStatus();

    private async Task DefRefreshStatus()
    {
        if (_defCts != null) return;
        try
        {
            string output = await _defPs.RunAsync(DefenderCore.StatusScript(), null, CancellationToken.None);
            var st = DefenderCore.ParseStatus(output);
            if (st == null)
            {
                DefStatusText.Text = "Não foi possível ler o status do Defender.";
                DefSigText.Text = "";
                DefScanText.Text = "Confira se o Windows Security está ativo e tente de novo.";
                return;
            }
            DefStatusText.Text = $"Antivírus {(st.AntivirusEnabled ? "ligado" : "desligado")} · proteção em tempo real {(st.RealTimeEnabled ? "ligada" : "desligada")}";
            DefSigText.Text = "Assinaturas " + st.SignatureVersion
                + (st.SignatureUpdated is DateTime u ? $" · atualizadas em {u:dd/MM/yyyy HH:mm}" : "");
            DefScanText.Text = "Última verificação rápida: " + (st.LastQuickScan is DateTime q ? $"{q:dd/MM/yyyy HH:mm}" : "nenhuma")
                + " · completa: " + (st.LastFullScan is DateTime f ? $"{f:dd/MM/yyyy HH:mm}" : "nenhuma");
        }
        catch (Exception ex)
        {
            DefStatusText.Text = "Erro ao ler o status: " + ex.Message;
        }
    }

    private void BtnDefQuick_Click(object sender, RoutedEventArgs e) => _ = DefRunScan("QuickScan", "verificação rápida",
        "Verifica as áreas mais usadas por vírus. Costuma levar alguns minutos.");

    private void BtnDefFull_Click(object sender, RoutedEventArgs e) => _ = DefRunScan("FullScan", "verificação completa",
        "Verifica o computador inteiro. Pode levar muito tempo e usar bastante o disco.");

    private async void BtnDefUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_defCts != null || !RequireAdmin()) return;
        _defCts = new CancellationTokenSource();
        SetDefBusy(true, "Atualizando as assinaturas…");
        DefLog.Clear();
        try
        {
            await DefExecute(DefenderCore.UpdateSignaturesScript(), _defCts.Token);
            DefRunStatus.Text = "Assinaturas atualizadas.";
        }
        catch (OperationCanceledException) { DefRunStatus.Text = "Cancelado."; }
        catch (Exception ex) { DefRunStatus.Text = "Erro: " + ex.Message; }
        finally { FinishDefRun(); }
        await DefRefreshStatus();
    }

    private async void BtnDefThreats_Click(object sender, RoutedEventArgs e)
    {
        if (_defCts != null || !RequireAdmin()) return;
        _defCts = new CancellationTokenSource();
        SetDefBusy(true, "Lendo as detecções…");
        DefLog.Clear();
        try
        {
            string output = await DefExecute(DefenderCore.ThreatsScript(), _defCts.Token);
            var list = DefenderCore.ParseThreats(output);
            if (list.Count == 0)
            {
                DefRunStatus.Text = "Nenhuma detecção registrada.";
            }
            else
            {
                DefRunStatus.Text = $"{list.Count} detecção(ões) recente(s), da mais nova para a mais antiga:";
                foreach (var t in list)
                    DefLog.AppendText($"{(t.Detected is DateTime d ? d.ToString("dd/MM/yyyy HH:mm") : "--")}  {t.ThreatId}  {t.Process}  {(t.ActionSucceeded ? "ação feita" : "ação pendente")}{Environment.NewLine}");
            }
        }
        catch (OperationCanceledException) { DefRunStatus.Text = "Cancelado."; }
        catch (Exception ex) { DefRunStatus.Text = "Erro: " + ex.Message; }
        finally { FinishDefRun(); }
    }

    private void BtnDefCancel_Click(object sender, RoutedEventArgs e)
    {
        _defCts?.Cancel();
        // Para a varredura no próprio Defender, senão ela continua rodando depois que o PowerShell foi encerrado.
        _ = _defPs.RunAsync(DefenderCore.StopScanScript(), null, CancellationToken.None);
    }

    private async Task DefRunScan(string scanType, string label, string warning)
    {
        if (_defCts != null || !RequireAdmin()) return;
        if (MessageBox.Show(this, $"Fazer uma {label}?\n\n{warning}", "Antivírus (Defender)",
                            MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;

        _defCts = new CancellationTokenSource();
        SetDefBusy(true, $"Rodando a {label}… pode continuar usando o PC.");
        DefLog.Clear();
        var started = DateTime.Now;
        try
        {
            await DefExecute(DefenderCore.ScanScript(scanType), _defCts.Token);
            DefRunStatus.Text = $"{char.ToUpper(label[0])}{label[1..]} concluída em {DateTime.Now - started:mm\\:ss}.";
        }
        catch (OperationCanceledException) { DefRunStatus.Text = "Cancelado. A varredura foi interrompida."; }
        catch (Exception ex) { DefRunStatus.Text = "Erro: " + ex.Message; }
        finally { FinishDefRun(); }
        AddEvent("", "ANTIVÍRUS", label, DefRunStatus.Text.StartsWith("Erro") ? "com erro" : "concluído");
        await DefRefreshStatus();
    }

    /// <summary>Roda um script do Defender mostrando a saída no log e devolvendo o texto completo.</summary>
    private Task<string> DefExecute(string script, CancellationToken ct)
    {
        var log = new Progress<string>(line =>
        {
            DefLog.AppendText(line + Environment.NewLine);
            if (DefLog.LineCount > 3000) DefLog.Text = DefLog.Text[^60000..];
            DefLog.ScrollToEnd();
        });
        return _defPs.RunAsync(script, log, ct);
    }

    private void SetDefBusy(bool busy, string status)
    {
        foreach (var b in new[] { BtnDefQuick, BtnDefFull, BtnDefUpdate, BtnDefThreats }) b.IsEnabled = !busy;
        BtnDefCancel.IsEnabled = busy;
        DefRunStatus.Text = status;
    }

    private void FinishDefRun()
    {
        SetDefBusy(false, DefRunStatus.Text);
        _defCts?.Dispose();
        _defCts = null;
    }
}
