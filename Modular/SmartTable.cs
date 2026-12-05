namespace ResetExplode.Modular;

/// <summary>Um atributo S.M.A.R.T. de um disco, no formato da tabela do CrystalDiskInfo.</summary>
public sealed record SmartAttribute(int Id, string Name, int Current, int Worst, int Threshold, long Raw, string Status)
{
    public string RawHex => $"{Raw:X}";
}

/// <summary>
/// Lê a tabela de atributos S.M.A.R.T. ATA (512 bytes → 30 entradas de 12 bytes) e os limites do fabricante.
/// Só leitura e cálculo: não grava nada no disco. Função pura, então dá para testar com bytes sintéticos.
/// </summary>
public static class SmartTable
{
    public const string Ok = "OK", Caution = "Atenção", Bad = "Ruim";

    // Atributos que, com valor bruto acima de zero, já indicam setores ou erros a observar.
    private static readonly HashSet<int> CautionIfRaw = new() { 5, 187, 196, 197, 198 };

    /// <summary>
    /// vendor: bytes da tabela de atributos (VendorSpecific do WMI, 2 de versão + 30 × 12).
    /// thresholds: bytes da tabela de limites (VendorSpecific do WMI, mesmo layout), ou null se não houver.
    /// </summary>
    public static List<SmartAttribute> Parse(byte[]? vendor, byte[]? thresholds)
    {
        var list = new List<SmartAttribute>();
        if (vendor == null || vendor.Length < 2 + 12) return list;

        var limits = new Dictionary<int, int>();
        if (thresholds != null && thresholds.Length >= 2 + 12)
            for (int off = 2; off + 12 <= thresholds.Length; off += 12)
            {
                int tid = thresholds[off];
                if (tid != 0) limits[tid] = thresholds[off + 1];
            }

        for (int off = 2; off + 12 <= vendor.Length; off += 12)
        {
            int id = vendor[off];
            if (id == 0) continue;
            int current = vendor[off + 3];
            int worst = vendor[off + 4];
            long raw = 0;
            for (int b = 5; b >= 0; b--) raw = (raw << 8) | vendor[off + 5 + b]; // 6 bytes, little-endian
            int threshold = limits.TryGetValue(id, out var lim) ? lim : 0;

            string status = Ok;
            if (threshold > 0 && current > 0 && current <= threshold) status = Bad;
            else if (CautionIfRaw.Contains(id) && raw > 0) status = Caution;

            list.Add(new SmartAttribute(id, NameOf(id), current, worst, threshold, raw, status));
        }
        return list;
    }

    /// <summary>Nome dos atributos mais comuns. Os fabricantes usam números diferentes; o restante aparece como "Atributo N".</summary>
    public static string NameOf(int id) => id switch
    {
        1 => "Taxa de erro de leitura bruta",
        3 => "Tempo para girar o prato",
        4 => "Contagem de partidas",
        5 => "Setores realocados",
        9 => "Horas ligado",
        10 => "Tentativas de partida",
        12 => "Ciclos liga/desliga",
        170 => "Blocos reserva disponíveis",
        171 => "Falhas de programação",
        172 => "Falhas de apagamento",
        173 => "Desgaste médio dos blocos",
        174 => "Desligamentos inesperados",
        177 => "Nivelamento de desgaste",
        179 => "Blocos de troca usados",
        181 => "Erros de programação",
        182 => "Erros de apagamento",
        183 => "Erros de interface",
        187 => "Erros não corrigíveis reportados",
        188 => "Tempo de comando esgotado",
        189 => "Erros de cabeça de leitura",
        190 => "Temperatura do ar",
        191 => "Erros por impacto/vibração",
        192 => "Desligamentos inesperados (energia)",
        193 => "Ciclos de carga e descarga da cabeça",
        194 => "Temperatura",
        195 => "Erros ECC corrigidos",
        196 => "Eventos de realocação",
        197 => "Setores pendentes",
        198 => "Setores não corrigíveis",
        199 => "Erros de CRC (cabo)",
        230 => "Carga de desgaste",
        231 => "Temperatura (SSD)",
        232 => "Vida útil restante (SSD)",
        233 => "Escritas na memória (NAND)",
        234 => "Escritas do controlador",
        235 => "Blocos com erro",
        241 => "Total de dados escritos",
        242 => "Total de dados lidos",
        _ => $"Atributo {id}",
    };
}
