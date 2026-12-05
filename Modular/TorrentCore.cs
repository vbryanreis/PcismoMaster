using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ResetExplode.Modular;

/// <summary>
/// Regras do módulo de torrent que não dependem da biblioteca: validar o link magnet e a pasta de destino,
/// e formatar velocidade e progresso. Nada aqui baixa nada nem abre portas.
/// </summary>
public static class TorrentCore
{
    // magnet:?xt=urn:btih:<hash> com hash em hexadecimal (40) ou base32 (32), seguido de parâmetros opcionais.
    private static readonly Regex MagnetRx = new(
        @"^magnet:\?xt=urn:btih:([0-9a-f]{40}|[a-z2-7]{32})(&[^\s]*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Pastas do sistema onde o torrent não pode salvar nada (comparação sem diferenciar maiúsculas).</summary>
    private static readonly string[] ProtectedRoots =
    {
        @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData",
    };

    public static bool IsMagnet(string? link) => link != null && MagnetRx.IsMatch(link.Trim());

    /// <summary>Porta de escuta aceitável: 1024 a 65535 (portas abaixo são do sistema).</summary>
    public static bool IsValidPort(int port) => port >= 1024 && port <= 65535;

    /// <summary>Confere a pasta de destino. Devolve a mensagem de erro para mostrar ao usuário, ou null quando está ok.</summary>
    public static string? ValidateSavePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "Escolha uma pasta para salvar os arquivos.";
        string trimmed = path.Trim();
        if (!Path.IsPathFullyQualified(trimmed)) return "Use um caminho completo, como D:\\Downloads\\Torrents.";
        string full = Path.GetFullPath(trimmed).TrimEnd('\\');
        if (full.EndsWith(':') || Path.GetPathRoot(full) == full + "\\" || Path.GetPathRoot(full) == full)
            return "Escolha uma pasta dentro do disco, não a raiz dele.";
        foreach (var root in ProtectedRoots)
            if (full.Equals(root, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
                return "Essa pasta é do sistema. Escolha outra para os downloads.";
        return null;
    }

    /// <summary>Velocidade legível, por exemplo "512 KB/s" ou "1,4 MB/s".</summary>
    public static string FormatRate(long bytesPerSecond)
    {
        if (bytesPerSecond < 0) bytesPerSecond = 0;
        if (bytesPerSecond < 1024 * 1024) return (bytesPerSecond / 1024.0).ToString("F0", CultureInfo.CurrentCulture) + " KB/s";
        if (bytesPerSecond < 1024L * 1024 * 1024) return (bytesPerSecond / 1048576.0).ToString("F1", CultureInfo.CurrentCulture) + " MB/s";
        return (bytesPerSecond / 1073741824.0).ToString("F2", CultureInfo.CurrentCulture) + " GB/s";
    }

    /// <summary>Tamanho legível, por exemplo "845 MB" ou "2,31 GB". Zero ou negativo vira "—".</summary>
    public static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "—";
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes;
        int i = 0;
        while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
        string digits = v < 10 ? "F2" : v < 100 ? "F1" : "F0";
        return v.ToString(digits, CultureInfo.CurrentCulture) + " " + units[i];
    }

    /// <summary>
    /// Tempo que falta para terminar, no estilo do qBittorrent: "45 s", "3 min 10 s", "2 h 05 min", "1 d 4 h".
    /// Sem velocidade mostra "∞"; sem nada para baixar mostra "—".
    /// </summary>
    public static string FormatEta(long remainingBytes, long bytesPerSecond)
    {
        if (remainingBytes <= 0) return "—";
        if (bytesPerSecond <= 0) return "∞";
        long s = remainingBytes / bytesPerSecond;
        long d = s / 86400, h = s % 86400 / 3600, m = s % 3600 / 60, sec = s % 60;
        if (d > 0) return $"{d} d {h} h";
        if (h > 0) return $"{h} h {m:00} min";
        if (m > 0) return $"{m} min {sec:00} s";
        return $"{sec} s";
    }

    /// <summary>Razão de compartilhamento (enviado ÷ tamanho), com duas casas: "1,25".</summary>
    public static string FormatRatio(long uploadedBytes, long sizeBytes)
    {
        if (sizeBytes <= 0 || uploadedBytes <= 0) return "0,00";
        return ((double)uploadedBytes / sizeBytes).ToString("F2", CultureInfo.CurrentCulture);
    }

    /// <summary>Progresso de 0 a 1 mostrado como "45,2%". Valores fora da faixa são limitados.</summary>
    public static string FormatProgress(double fraction)
    {
        double pct = Math.Clamp(double.IsNaN(fraction) ? 0 : fraction, 0, 1) * 100;
        return pct.ToString("F1", CultureInfo.CurrentCulture) + "%";
    }
}
