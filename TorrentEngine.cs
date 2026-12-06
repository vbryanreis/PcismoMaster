using System.IO;
using System.Net;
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

    /// <summary>
    /// Ajustes de velocidade: porta de escuta fixa (para peers conseguirem conectar em você), mais tentativas de
    /// conexão ao mesmo tempo (o padrão, 8, deixa o início lento com dezenas de peers), cache de disco maior e
    /// mais arquivos abertos. Sem limite de velocidade: quem limita é o enxame e a sua internet.
    /// </summary>
    public TorrentEngine(int port)
    {
        var settings = new EngineSettingsBuilder
        {
            ListenEndPoints = new Dictionary<string, IPEndPoint> { ["ipv4"] = new IPEndPoint(IPAddress.Any, port) },
            AllowPortForwarding = true,
            MaximumConnections = 100,
            MaximumHalfOpenConnections = 50,
            DiskCacheBytes = 96 * 1024 * 1024,
            MaximumOpenFiles = 200,
        }.ToSettings();
        _engine = new ClientEngine(settings);
    }

    public IList<TorrentManager> Torrents => _engine.Torrents;

    /// <summary>Identificador do torrent (hash em hexadecimal). Serve para achar a entrada salva.</summary>
    public static string IdOf(TorrentManager manager) => manager.InfoHashes.V1OrV2.ToHex();

    /// <summary>Conexões simultâneas por torrent (o padrão da biblioteca é 60). Mais peers significam mais blocos
    /// pequenos gravados ao mesmo tempo, o que lota o disco (100%) sem ganho proporcional de velocidade.</summary>
    private static TorrentSettings PerTorrent() => new TorrentSettingsBuilder { MaximumConnections = 40 }.ToSettings();

    /// <summary>Adiciona por link magnet. A pasta já deve ter passado por <see cref="TorrentCore.ValidateSavePath"/>.</summary>
    public async Task<TorrentManager> AddMagnetAsync(string magnet, string savePath)
    {
        if (!TorrentCore.IsMagnet(magnet)) throw new ArgumentException("Link magnet inválido.", nameof(magnet));
        Directory.CreateDirectory(savePath);
        var manager = await _engine.AddAsync(MagnetLink.Parse(magnet.Trim()), savePath, PerTorrent());
        await manager.StartAsync();
        return manager;
    }

    /// <summary>Adiciona a partir de um arquivo .torrent já existente no disco.</summary>
    public async Task<TorrentManager> AddFileAsync(string torrentPath, string savePath)
    {
        if (!File.Exists(torrentPath)) throw new FileNotFoundException("Arquivo .torrent não encontrado.", torrentPath);
        Directory.CreateDirectory(savePath);
        var manager = await _engine.AddAsync(Torrent.Load(torrentPath), savePath, PerTorrent());
        await manager.StartAsync();
        return manager;
    }

    /// <summary>Espera o torrent sair do estado "Stopping" (uma parada em andamento). O MonoTorrent não aceita
    /// iniciar, parar ou remover enquanto ele ainda está parando: um clique rápido em Pausar/Remover estourava erro.</summary>
    private static async Task WaitWhileStoppingAsync(TorrentManager manager)
    {
        var limite = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (manager.State == TorrentState.Stopping && DateTime.UtcNow < limite)
            await Task.Delay(100);
    }

    /// <summary>Pausa só se ainda estiver rodando. Chamar duas vezes (ou em um torrent parado) não faz nada.</summary>
    public async Task PauseAsync(TorrentManager manager)
    {
        await WaitWhileStoppingAsync(manager);
        if (manager.State is TorrentState.Stopped or TorrentState.Stopping) return;
        await manager.PauseAsync();
    }

    /// <summary>Retoma só se estiver pausado ou parado. Um torrent já em andamento não é iniciado de novo.</summary>
    public async Task ResumeAsync(TorrentManager manager)
    {
        await WaitWhileStoppingAsync(manager);
        if (manager.State is TorrentState.Paused or TorrentState.Stopped or TorrentState.Error)
            await manager.StartAsync();
    }

    /// <summary>Remove da lista e para o download. Os arquivos já baixados ficam na pasta.</summary>
    public async Task RemoveAsync(TorrentManager manager)
    {
        await WaitWhileStoppingAsync(manager);
        if (manager.State != TorrentState.Stopped) await manager.StopAsync();
        await _engine.RemoveAsync(manager);
    }

    public async ValueTask DisposeAsync()
    {
        await _engine.StopAllAsync();
        _engine.Dispose();
    }
}
