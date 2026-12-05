using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ResetExplode.Modular;

namespace ResetExplode;

/// <summary>
/// Barra superior: a trilha "GRUPO › página" (onde estou) e uma busca de funções que vale em qualquer tela.
/// Enter ou clique abre o resultado; Esc limpa.
/// </summary>
public partial class MainWindow
{
    private TextBox? _topSearch;
    private Popup? _topPopup;
    private StackPanel? _topResults;

    /// <summary>Mostra a trilha na barra de título: grupo em roxo e a página em destaque (no tema Legacy, só o nome, como antes).</summary>
    private void SetBreadcrumb(string group, string page)
    {
        if (group.Length == 0 || ThemeManager.Legacy)
        {
            TitlePage.Text = PageTitle(page);
            return;
        }
        TitlePage.Inlines.Clear();
        TitlePage.Inlines.Add(new Run(group) { Foreground = (Brush)FindResource("Accent"), FontWeight = FontWeights.SemiBold });
        TitlePage.Inlines.Add(new Run("  ›  ") { Foreground = (Brush)FindResource("Faint") });
        TitlePage.Inlines.Add(new Run(PageTitle(page)) { Foreground = (Brush)FindResource("Fg"), FontWeight = FontWeights.SemiBold });
    }

    /// <summary>Cria a busca do topo e a coloca antes dos botões da janela. Chamado uma vez, depois do InitializeComponent.</summary>
    private void InitTopSearch()
    {
        if (_topSearch != null) return;

        _topSearch = new TextBox
        {
            Tag = "Buscar função…",
            Width = 230,
            Height = 28,
            FontSize = 12,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "Procura qualquer função do app. Enter abre a primeira; Esc limpa."
        };
        _topResults = new StackPanel();
        _topPopup = new Popup
        {
            PlacementTarget = _topSearch,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            Width = 360,
            AllowsTransparency = true,
            Child = new Border
            {
                Background = (Brush)FindResource("Panel"),
                BorderBrush = (Brush)FindResource("Line"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6),
                Child = _topResults
            }
        };

        _topSearch.TextChanged += (_, _) => ShowTopResults(_topSearch.Text);
        _topSearch.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && PageCatalog.Search(_topSearch.Text, Advanced).FirstOrDefault() is { } first)
                OpenFromTop(first.Nav);
            else if (e.Key == Key.Escape)
            {
                _topSearch.Text = "";
                _topPopup.IsOpen = false;
            }
        };

        TitleActions.Children.Insert(0, _topSearch);
    }

    private void ShowTopResults(string query)
    {
        if (_topResults == null || _topPopup == null) return;
        _topResults.Children.Clear();
        if (query.Trim().Length == 0)
        {
            _topPopup.IsOpen = false;
            return;
        }

        var found = PageCatalog.Search(query, Advanced).Take(8).ToList();
        if (found.Count == 0)
        {
            _topResults.Children.Add(new TextBlock { Text = "Nada encontrado. Tente outra palavra.", Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(6) });
        }
        foreach (var p in found)
        {
            var row = new StackPanel { Margin = new Thickness(6, 5, 6, 5), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            row.Children.Add(new TextBlock { Text = p.Title, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Fg") });
            if (p.Group.Length > 0)
                row.Children.Add(new TextBlock { Text = p.Group, FontSize = 10.5, Foreground = (Brush)FindResource("Muted") });
            string nav = p.Nav;
            row.MouseLeftButtonUp += (_, _) => OpenFromTop(nav);
            _topResults.Children.Add(row);
        }
        _topPopup.IsOpen = true;
    }

    /// <summary>Um bloco por grupo do menu, no Início. Cada um abre a primeira página do grupo.</summary>
    private static readonly HomeTask[] GroupTasks =
    {
        new("MASTER", "Peças, sensores, placa de vídeo, discos, energia e rede.", "NavSystem", "", "Accent"),
        new("MANUTENÇÃO", "Reparos do Windows e revisão.", "NavMaint", "", "AccentCyan"),
        new("TWEAKING", "Passo a passo para depois de formatar, de 01 a 16.", "NavOptStart", "", "TempWarn"),
        new("JOGOS", "Seus jogos, promoções, FPS estimado e overlay.", "NavLauncher", "", "ChartGpu"),
        new("DESEMPENHO", "Benchmark, stress test e overclock.", "NavBench", "", "TempHot"),
        new("FERRAMENTAS", "Inicialização, apps, desinstalar e utilidades.", "NavStartup", "", "Accent"),
        new("MAKER", "Portas e drivers seriais para Arduino e ESP.", "NavMakerPorts", "", "AccentCyan"),
    };

    /// <summary>Deixa aberto só o grupo da página atual; os outros recolhem para o menu ficar curto.</summary>
    private void CollapseOtherGroups(ToggleButton keep)
    {
        foreach (var g in new[] { GrpExplode, GrpMaint, GrpTweak, GrpGames, GrpPerf, GrpTools, GrpMaker })
            if (g != keep) g.IsChecked = false;
    }

    /// <summary>Cor do ícone de cada grupo do menu, como os blocos coloridos do painel de referência.</summary>
    private static readonly (string Group, string Key)[] GroupIconColors =
    {
        ("MASTER", "ChartGpu"), ("MANUTENÇÃO", "AccentCyan"), ("TWEAKING", "TempHot"), ("JOGOS", "Accent"),
        ("DESEMPENHO", "TempWarn"), ("FERRAMENTAS", "TempCool"), ("MAKER", "NavHover"),
    };

    /// <summary>Pinta o ícone de cada item do menu com a cor do seu grupo. Itens sem ícone (Início, Visão geral) ficam como estão.</summary>
    private void ColorNavIcons()
    {
        if (ThemeManager.Legacy) return; // o tema Legacy fica como estava
        foreach (var p in PageCatalog.Pages)
        {
            var key = GroupIconColors.FirstOrDefault(g => g.Group == p.Group).Key;
            if (key == null || FindName(p.Nav) is not RadioButton r || r.Content is not StackPanel sp) continue;
            if (sp.Children.OfType<TextBlock>().FirstOrDefault() is { } icon && icon.FontFamily?.Source?.Contains("Fluent", StringComparison.OrdinalIgnoreCase) == true)
            {
                icon.Foreground = (Brush)FindResource(key);
                // Grupo MASTER: ícone de linha desenhado (como a referência) no lugar da fonte do Windows.
                if (p.Group == "MASTER" && LineIcons.TryGetValue(p.Nav, out var data))
                {
                    int at = sp.Children.IndexOf(icon);
                    sp.Children[at] = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse(data), Stroke = (Brush)FindResource(key), StrokeThickness = 2.2,
                        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                        Stretch = Stretch.Uniform, Width = 18, Height = 18, Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center
                    };
                }
            }
        }
    }

    /// <summary>Desenhos de linha (grade de 24 × 24) dos itens do grupo MASTER.</summary>
    private static readonly Dictionary<string, string> LineIcons = new()
    {
        // Sistema: monitor com base
        ["NavSystem"] = "M3,4 H21 V16 H3 Z M9,20 H15 M12,16 V20",
        // Sensores: termômetro
        ["NavSensors"] = "M12,3 A2,2 0 0 0 10,5 V14.5 A4,4 0 1 0 14,14.5 V5 A2,2 0 0 0 12,3 Z M12,10 V17",
        // Placa de vídeo: placa com dois ventiladores
        ["NavGpu"] = "M2,7 H22 V17 H2 Z M5,12 A3,3 0 1 0 11,12 A3,3 0 1 0 5,12 Z M13,12 A3,3 0 1 0 19,12 A3,3 0 1 0 13,12 Z",
        // Discos: cilindro
        ["NavDisks"] = "M4,6 A8,3 0 1 0 20,6 A8,3 0 1 0 4,6 Z M4,6 V18 A8,3 0 0 0 20,18 V6 M4,12 A8,3 0 0 0 20,12",
        // Energia: raio
        ["NavEnergy"] = "M13,2 L5,14 H11 L10,22 L19,10 H13 Z",
        // Rede: três nós ligados
        ["NavNet"] = "M12,3 V8 M5,8 H19 M5,8 V12 M19,8 V12 M2,12 H8 V18 H2 Z M16,12 H22 V18 H16 Z M9,12 H15 V18 H9 Z",
    };

    /// <summary>Ao passar o mouse sobre um item do menu, mostra o que a página faz (a mesma descrição do catálogo da busca).</summary>
    private void InitNavTooltips()
    {
        foreach (var p in PageCatalog.Pages)
        {
            if (FindName(p.Nav) is RadioButton r && r.ToolTip == null && p.Description.Length > 0)
                r.ToolTip = $"{p.Title}: {p.Description}";
        }
    }

    private void OpenFromTop(string nav)
    {
        if (_topPopup != null) _topPopup.IsOpen = false;
        if (_topSearch != null) _topSearch.Text = "";
        GoTo(nav);
    }
}
