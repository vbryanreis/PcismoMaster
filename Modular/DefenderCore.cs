using System.Globalization;
using System.Text.Json;

namespace ResetExplode.Modular;

/// <summary>Estado do Microsoft Defender lido por Get-MpComputerStatus.</summary>
public sealed record DefenderStatus(
    bool AntivirusEnabled,
    bool RealTimeEnabled,
    string SignatureVersion,
    DateTime? SignatureUpdated,
    DateTime? LastQuickScan,
    DateTime? LastFullScan);

/// <summary>Uma detecção registrada pelo Defender (Get-MpThreatDetection).</summary>
public sealed record DefenderThreat(string ThreatId, DateTime? Detected, string Process, bool ActionSucceeded);

/// <summary>
/// Lógica do módulo Defender sem efeito colateral: monta os scripts, lê a saída e valida os tipos de varredura.
/// Os scripts só leem estado ou disparam varreduras e atualização de assinaturas. Nada aqui desliga a proteção
/// nem altera exclusões (AGENTS.md: não enfraquecer controles de segurança).
/// </summary>
public static class DefenderCore
{
    /// <summary>Prefixo da linha de saída que traz o JSON. Linhas com "@@" não aparecem no log.</summary>
    public const string JsonPrefix = "@@JSON ";

    /// <summary>Tipos de varredura permitidos. Qualquer outro valor é recusado antes de virar script.</summary>
    public static readonly string[] ScanTypes = { "QuickScan", "FullScan" };

    private const string DateFn = "function D($d){ if ($d) { $d.ToString('o') } else { $null } }";

    public static string StatusScript() => DateFn + @"
$s = Get-MpComputerStatus
$o = [ordered]@{
  AntivirusEnabled = [bool]$s.AntivirusEnabled
  RealTimeEnabled  = [bool]$s.RealTimeProtectionEnabled
  SignatureVersion = [string]$s.AntivirusSignatureVersion
  SignatureUpdated = D $s.AntivirusSignatureLastUpdated
  LastQuickScan    = D $s.QuickScanEndTime
  LastFullScan     = D $s.FullScanEndTime
}
'" + JsonPrefix + @"' + ($o | ConvertTo-Json -Compress)
";

    public static string ScanScript(string scanType)
    {
        if (Array.IndexOf(ScanTypes, scanType) < 0)
            throw new ArgumentException("Tipo de varredura não permitido: " + scanType, nameof(scanType));
        return $"Start-MpScan -ScanType {scanType}\r\n'{JsonPrefix}{{\"done\":true}}'\r\n";
    }

    public static string UpdateSignaturesScript() => @"
Update-MpSignature
$s = Get-MpComputerStatus
'" + JsonPrefix + @"' + ([ordered]@{ SignatureVersion = [string]$s.AntivirusSignatureVersion } | ConvertTo-Json -Compress)
";

    public static string StopScanScript() => "Stop-MpScan -ErrorAction SilentlyContinue\r\n";

    public static string ThreatsScript() => DateFn + @"
$t = Get-MpThreatDetection | Sort-Object InitialDetectionTime -Descending | Select-Object -First 20
$o = @($t | ForEach-Object { [ordered]@{
  ThreatId = [string]$_.ThreatID
  Detected = D $_.InitialDetectionTime
  Process  = [string]$_.ProcessName
  ActionSucceeded = [bool]($_.ActionSuccess)
} })
'" + JsonPrefix + @"' + (ConvertTo-Json -InputObject $o -Compress -Depth 3)
";

    /// <summary>Lê o status a partir da saída do script. Null quando a linha JSON não existe ou não está válida.</summary>
    public static DefenderStatus? ParseStatus(string output)
    {
        var json = FindJson(output);
        if (json == null) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            return new DefenderStatus(
                AntivirusEnabled: Bool(r, "AntivirusEnabled"),
                RealTimeEnabled: Bool(r, "RealTimeEnabled"),
                SignatureVersion: Str(r, "SignatureVersion"),
                SignatureUpdated: Date(r, "SignatureUpdated"),
                LastQuickScan: Date(r, "LastQuickScan"),
                LastFullScan: Date(r, "LastFullScan"));
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Lê a lista de detecções. Lista vazia quando não há nada registrado ou a saída não é válida.</summary>
    public static List<DefenderThreat> ParseThreats(string output)
    {
        var list = new List<DefenderThreat>();
        var json = FindJson(output);
        if (json == null) return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
            foreach (var t in doc.RootElement.EnumerateArray())
                list.Add(new DefenderThreat(Str(t, "ThreatId"), Date(t, "Detected"), Str(t, "Process"), Bool(t, "ActionSucceeded")));
        }
        catch (JsonException) { }
        return list;
    }

    private static string? FindJson(string output)
    {
        if (string.IsNullOrEmpty(output)) return null;
        foreach (var line in output.Split('\n'))
        {
            var t = line.Trim();
            if (t.StartsWith(JsonPrefix, StringComparison.Ordinal)) return t[JsonPrefix.Length..];
        }
        return null;
    }

    private static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static DateTime? Date(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String) return null;
        return DateTime.TryParse(v.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d.ToLocalTime() : null;
    }
}
