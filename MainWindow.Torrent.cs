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

    private TorrentEngine Engine() => _torrent ??= new TorrentEngine();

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
        await AddTorrentAsync(() => Engine().AddMagnetAsync(link, TorrentFolder.Text.Trim()), "link magnet");
        TorrentMagnet.Clear();
    }

    private async void BtnTorrentAddFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Escolha o arquivo .torrent", Filter = "Arquivo torrent (*.torrent)|*.torrent" };
        if (dlg.ShowDialog(this) != true) return;
        string file = dlg.FileName;
        await AddTorrentAsync(() => Engine().AddFileAsync(file, TorrentFolder.Text.Trim()), "arquivo .torrent");
    }

    private async Task AddTorrentAsync(Func<Task<TorrentManager>> add, string origem)
    {
        string? erro = TorrentCore.ValidateSavePath(TorrentFolder.Text);
        if (erro != null)
        {
            MessageBox.Show(this, erro, "Torrent", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            await add();
            TorrentStatus.Text = $"Adicionado pelo {origem}. Os arquivos vão para {TorrentFolder.Text.Trim()}.";
            AddEvent("", "TORRENT", "Download adicionado", origem);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível adicionar: " + ex.Message, "Torrent", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        RefreshTorrents();
    }

    private async void BtnTorrentPause_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTorrent() is not TorrentManager m || _torrent == null) return;
        await _torrent.PauseAsync(m);
        RefreshTorrents();
    }

    private async void BtnTorrentResume_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTorrent() is not TorrentManager m || _torrent == null) return;
        await _torrent.ResumeAsync(m);
        RefreshTorrents();
    }

    private async void BtnTorrentRemove_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTorrent() is not TorrentManager m || _torrent == null) return;
        if (MessageBox.Show(this, $"Remover \"{m.Name}\" da lista?\n\nOs arquivos já baixados continuam na pasta.", "Torrent",
                            MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        await _torrent.RemoveAsync(m);
        RefreshTorrents();
    }

    private TorrentManager? SelectedTorrent()
    {
        if (_torrent == null || TorrentList.SelectedIndex < 0) return null;
        var list = _torrent.Torrents;
        return TorrentList.SelectedIndex < list.Count ? list[TorrentList.SelectedIndex] : null;
    }

    private void RefreshTorrents()
    {
        if (_torrent == null)
        {
            TorrentList.ItemsSource = new List<string>();
            TorrentStatus.Text = "Nenhum download ainda. Cole um link magnet ou escolha um arquivo .torrent.";
            return;
        }
        int selected = TorrentList.SelectedIndex;
        var rows = new List<string>();
        foreach (var m in _torrent.Torrents)
        {
            string estado = m.State.ToString();
            rows.Add($"{m.Name}  ·  {TorrentCore.FormatProgress(m.Progress / 100.0)}  ·  ↓ {TorrentCore.FormatRate(m.Monitor.DownloadRate)}  ·  ↑ {TorrentCore.FormatRate(m.Monitor.UploadRate)}  ·  {estado}");
        }
        TorrentList.ItemsSource = rows;
        if (selected >= 0 && selected < rows.Count) TorrentList.SelectedIndex = selected;
        TorrentStatus.Text = rows.Count == 0 ? "Nenhum download na lista." : $"{rows.Count} download(s) na lista.";
    }
}
