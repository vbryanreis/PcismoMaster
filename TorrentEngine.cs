using System.IO;
using MonoTorrent;
using MonoTorrent.Client;
using ResetExplode.Modular;

namespace ResetExplode;

/// <summary>
/// Motor de torrent do PcismoMaster, sobre a biblioteca MonoTorrent (MIT). Mantém um único ClientEngine
/// e expõe só o que a aba precisa: adicionar, pausar, retomar, remover e ler o progresso.
/// </summary>
public sealed class TorrentEngine : IAsyncDisposable
{
    private readonly ClientEngine _engine;

    public TorrentEngine()
    {
        var settings = new EngineSettingsBuilder().ToSettings();
        _engine = new ClientEngine(settings);
    }

    public IList<TorrentManager> Torrents => _engine.Torrents;

    /// <summary>Adiciona por link magnet. A pasta já deve ter passado por <see cref="TorrentCore.ValidateSavePath"/>.</summary>
    public async Task<TorrentManager> AddMagnetAsync(string magnet, string savePath)
    {
        if (!TorrentCore.IsMagnet(magnet)) throw new ArgumentException("Link magnet inválido.", nameof(magnet));
        Directory.CreateDirectory(savePath);
        var manager = await _engine.AddAsync(MagnetLink.Parse(magnet.Trim()), savePath);
        await manager.StartAsync();
        return manager;
    }

    /// <summary>Adiciona a partir de um arquivo .torrent já existente no disco.</summary>
    public async Task<TorrentManager> AddFileAsync(string torrentPath, string savePath)
    {
        if (!File.Exists(torrentPath)) throw new FileNotFoundException("Arquivo .torrent não encontrado.", torrentPath);
        Directory.CreateDirectory(savePath);
        var manager = await _engine.AddAsync(Torrent.Load(torrentPath), savePath);
        await manager.StartAsync();
        return manager;
    }

    public Task PauseAsync(TorrentManager manager) => manager.PauseAsync();

    public Task ResumeAsync(TorrentManager manager) => manager.StartAsync();

    /// <summary>Remove da lista e para o download. Os arquivos já baixados ficam na pasta.</summary>
    public async Task RemoveAsync(TorrentManager manager)
    {
        await manager.StopAsync();
        await _engine.RemoveAsync(manager);
    }

    public async ValueTask DisposeAsync()
    {
        await _engine.StopAllAsync();
        _engine.Dispose();
    }
}
