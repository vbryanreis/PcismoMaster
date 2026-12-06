using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MonoTorrent.Client;
using ResetExplode.Modular;

namespace ResetExplode;

/// <summary>FERRAMENTAS · Torrent: adicionar por link magnet ou arquivo .torrent, acompanhar, pausar, retomar e remover.</summary>
public partial class MainWindow
{
    private TorrentEngine? _torrent;
    private DispatcherTimer? _torrentTimer;

    private void InitTorrent()
    {
        if (TorrentPortBox.Text.Length == 0) TorrentPortBox.Text = _settings.TorrentPort.ToString();
        if (TorrentFolder.Text.Length == 0)
            TorrentFolder.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Torrents");
        if (_torrentTimer == null)
        {
            _torrentTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _torrentTimer.Tick += (_, _) => RefreshTorrents();
            _torrentTimer.Start();
        }
        RefreshTorrents();
    }

    private TorrentEngine Engine() => _torrent ??= new TorrentEngine(TorrentCore.IsValidPort(_settings.TorrentPort) ? _settings.TorrentPort : 6881);

    /// <summary>Porta de escuta: vale a partir do próximo início do programa (o motor sobe uma vez).</summary>
    private void TorrentPortBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TorrentPortBox.Text.Trim(), out int port) || !TorrentCore.IsValidPort(port))
        {
            TorrentPortBox.Text = _settings.TorrentPort.ToString();
            MessageBox.Show(this, "Use uma porta entre 1024 e 65535. Mantive a anterior.", "Torrent", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (port == _settings.TorrentPort) return;
        _settings.TorrentPort = port;
        try { _settings.Save(); } catch { }
        TorrentStatus.Text = $"Porta {port} salva. Feche e abra o programa para ela valer e libere-a no roteador.";
    }

    private void BtnTorrentBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Escolha a pasta para salvar os downloads", InitialDirectory = TorrentFolder.Text };
        if (dlg.ShowDialog(this) == true) TorrentFolder.Text = dlg.FolderName;
    }

    private async void BtnTorrentAddMagnet_Click(object sender, RoutedEventArgs e)
    {
        string link = TorrentMagnet.Text.Trim();
        if (!TorrentCore.IsMagnet(link))
        {
            MessageBox.Show(this, "Esse não parece um link magnet válido. Ele começa com magnet:?xt=urn:btih:", "Torrent", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var entry = new TorrentEntry { Magnet = link, SavePath = TorrentFolder.Text.Trim() };
        await AddTorrentAsync(() => Engine().AddMagnetAsync(link, entry.SavePath), "link magnet", entry);
        TorrentMagnet.Clear();
    }

    private async void BtnTorrentAddFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Escolha o arquivo .torrent", Filter = "Arquivo torrent (*.torrent)|*.torrent" };
        if (dlg.ShowDialog(this) != true) return;
        string file;
        try { file = CopyTorrentToAppFolder(dlg.FileName); }
        catch (Exception ex) { MessageBox.Show(this, "Não consegui copiar o arquivo .torrent: " + ex.Message, "Torrent", MessageBoxButton.OK, MessageBoxImage.Error); return; }
        var entry = new TorrentEntry { TorrentFile = file, SavePath = TorrentFolder.Text.Trim() };
        await AddTorrentAsync(() => Engine().AddFileAsync(file, entry.SavePath), "arquivo .torrent", entry);
    }

    /// <summary>Pasta própria do programa com a cópia dos .torrent: o download continua mesmo que o arquivo original seja apagado.</summary>
    private static string TorrentsFolder() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PcismoMaster", "torrents");

    private static string CopyTorrentToAppFolder(string source)
    {
        Directory.CreateDirectory(TorrentsFolder());
        string target = Path.Combine(TorrentsFolder(), Guid.NewGuid().ToString("N") + ".torrent");
        File.Copy(source, target);
        return target;
    }

    private void SaveTorrents() { try { _settings.Save(); } catch { } }

    /// <summary>Ao abrir o programa, volta com os downloads da lista (pausados continuam pausados).</summary>
    private async Task RestoreTorrentsAsync()
    {
        var problemas = new List<string>();
        foreach (var e in _settings.Torrents.ToList())
        {
            try
            {
                var m = e.Magnet.Length > 0
                    ? await Engine().AddMagnetAsync(e.Magnet, e.SavePath)
                    : await Engine().AddFileAsync(e.TorrentFile, e.SavePath);
                if (e.Paused) await Engine().PauseAsync(m);
            }
            catch (Exception ex) { problemas.Add($"{(e.Magnet.Length > 0 ? "link magnet" : "arquivo .torrent")}: {ex.Message}"); }
        }
        RefreshTorrents();
        if (problemas.Count > 0 && TorrentStatus != null)
            TorrentStatus.Text = "Não consegui retomar " + problemas.Count + " download(s): " + string.Join(" · ", problemas);
    }

    private async Task AddTorrentAsync(Func<Task<TorrentManager>> add, string origem, TorrentEntry entry)
    {
        string? erro = TorrentCore.ValidateSavePath(TorrentFolder.Text);
        if (erro != null)
        {
            MessageBox.Show(this, erro, "Torrent", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            var m = await add();
            entry.Id = TorrentEngine.IdOf(m);
            if (!_settings.Torrents.Any(t => t.Id == entry.Id)) { _settings.Torrents.Add(entry); SaveTorrents(); }
            TorrentStatus.Text = $"Adicionado pelo {origem}. Os arquivos vão para {TorrentFolder.Text.Trim()}.";
            AddEvent("", "TORRENT", "Download adicionado", origem);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível adicionar: " + ex.Message, "Torrent", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        RefreshTorrents();
    }

    // Handlers async void: sem try/catch, qualquer exceção do MonoTorrent derruba o programa inteiro.
    private async void BtnTorrentPause_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTorrent() is not TorrentManager m || _torrent == null) return;
        try
        {
            await _torrent.PauseAsync(m);
            SetPausedSaved(m, true);
        }
        catch (Exception ex) { TorrentStatus.Text = "Não consegui pausar: " + ex.Message; }
        RefreshTorrents();
    }

    private async void BtnTorrentResume_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTorrent() is not TorrentManager m || _torrent == null) return;
        try
        {
            await _torrent.ResumeAsync(m);
            SetPausedSaved(m, false);
        }
        catch (Exception ex) { TorrentStatus.Text = "Não consegui retomar: " + ex.Message; }
        RefreshTorrents();
    }

    private async void BtnTorrentRemove_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTorrent() is not TorrentManager m || _torrent == null) return;
        if (MessageBox.Show(this, $"Remover \"{m.Name}\" da lista?\n\nOs arquivos já baixados continuam na pasta.", "Torrent",
                            MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        string id = TorrentEngine.IdOf(m);
        try
        {
            await _torrent.RemoveAsync(m);
            _settings.Torrents.RemoveAll(t => t.Id == id);
            SaveTorrents();
        }
        catch (Exception ex) { TorrentStatus.Text = "Não consegui remover: " + ex.Message; }
        RefreshTorrents();
    }

    private void SetPausedSaved(TorrentManager m, bool paused)
    {
        string id = TorrentEngine.IdOf(m);
        var e = _settings.Torrents.FirstOrDefault(t => t.Id == id);
        if (e == null) return;
        e.Paused = paused;
        SaveTorrents();
    }

    private TorrentManager? SelectedTorrent() => (TorrentList.SelectedItem as TorrentRow)?.Manager;

    private void RefreshTorrents()
    {
        if (_torrent == null)
        {
            TorrentList.ItemsSource = new List<TorrentRow>();
            TorrentStatus.Text = "Nenhum download ainda. Cole um link magnet ou escolha um arquivo .torrent.";
            TorrentSummary.Text = "";
            return;
        }
        // Guarda a linha escolhida para voltar a selecioná-la depois de atualizar a lista.
        var keep = SelectedTorrent();
        var rows = _torrent.Torrents.Select(TorrentRow.From).ToList();
        TorrentList.ItemsSource = rows;
        if (keep != null) TorrentList.SelectedItem = rows.FirstOrDefault(r => r.Manager == keep);

        if (rows.Count == 0)
        {
            TorrentStatus.Text = "Nenhum download na lista.";
            TorrentSummary.Text = "";
            return;
        }
        TorrentSummary.Text = $"{rows.Count} na lista · {rows.Count(r => r.Status == "Baixando")} baixando · {rows.Count(r => r.Status == "Pausado")} pausado(s)";
        // Totais no rodapé, como a barra de status do qBittorrent.
        long down = _torrent.Torrents.Sum(m => m.Monitor.DownloadRate);
        long up = _torrent.Torrents.Sum(m => m.Monitor.UploadRate);
        int seeds = _torrent.Torrents.Sum(m => m.Peers.Seeds);
        int peers = _torrent.Torrents.Sum(m => m.Peers.Leechs);
        TorrentStatus.Text = $"{rows.Count} download(s) · ↓ {TorrentCore.FormatRate(down)} · ↑ {TorrentCore.FormatRate(up)} · " +
                             $"{seeds} seed(s) e {peers} peer(s) conectados";
    }
}

/// <summary>Uma linha da lista de torrents: já com os textos prontos para a tabela.</summary>
public sealed class TorrentRow
{
    public required TorrentManager Manager { get; init; }
    public string Name { get; init; } = "";
    public string Size { get; init; } = "";
    public double Fraction { get; init; }
    public string Progress { get; init; } = "";
    public string Status { get; init; } = "";
    public string Down { get; init; } = "";
    public string Up { get; init; } = "";
    public string Eta { get; init; } = "";
    public string Ratio { get; init; } = "";
    public string Seeds { get; init; } = "";
    public string Peers { get; init; } = "";
    public string Known { get; init; } = "";

    public static TorrentRow From(TorrentManager m)
    {
        // Antes dos metadados de um link magnet o tamanho ainda é desconhecido.
        long size = m.Torrent?.Size ?? 0;
        double fraction = Math.Clamp(m.Progress / 100.0, 0, 1);
        long remaining = size > 0 ? (long)(size * (1 - fraction)) : 0;
        long down = m.Monitor.DownloadRate;
        string eta = m.Complete ? "Concluído"
                   : size <= 0 ? "Obtendo dados…"
                   : TorrentCore.FormatEta(remaining, down);
        return new TorrentRow
        {
            Manager = m,
            Name = m.Name,
            Size = TorrentCore.FormatSize(size),
            Fraction = fraction,
            Progress = TorrentCore.FormatProgress(fraction),
            Status = StatusText(m.State.ToString()),
            Down = TorrentCore.FormatRate(down),
            Up = TorrentCore.FormatRate(m.Monitor.UploadRate),
            Eta = eta,
            Ratio = TorrentCore.FormatRatio(m.Monitor.DataBytesSent, size),
            Seeds = m.Peers.Seeds.ToString(),
            Peers = m.Peers.Leechs.ToString(),
            Known = (m.Peers.Seeds + m.Peers.Leechs + m.Peers.Available).ToString(),
        };
    }

    private static string StatusText(string state) => state switch
    {
        "Downloading" => "Baixando",
        "Seeding" => "Semeando",
        "Paused" => "Pausado",
        "Stopped" => "Parado",
        "Stopping" => "Parando",
        "Starting" => "Iniciando",
        "Hashing" => "Verificando",
        "Error" => "Erro",
        "Metadata" => "Obtendo metadados",
        _ => state
    };
}
