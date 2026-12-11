using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace ResetExplode;

/// <summary>
/// Ícones em blocos neutros, no estilo das Configurações do Windows 11: o glifo de linha da fonte do sistema
/// (Segoe Fluent Icons) numa cor só (IconA) sobre um quadrado discreto (IconB). No menu, o bloco da página aberta
/// acende na cor de destaque. As cores vêm do tema por DynamicResource, então trocar em "Cores do programa" vale na hora.
/// No tema Legacy nada muda: ficam os glifos soltos, como na 0.12.0.
/// </summary>
public static class FlatIcons
{
    /// <summary>Canto dos blocos. Fixo (fora dos tokens R, que valem 0 no tema atual) porque o bloco é arredondado de propósito.</summary>
    public static CornerRadius TileCorner(double size) => new(Math.Round(size * 0.23));

    private static TextBlock Glyph(string glyph, double size)
    {
        var tb = new TextBlock { Text = glyph, FontSize = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        tb.SetResourceReference(TextBlock.FontFamilyProperty, "Icons");
        return tb;
    }

    /// <summary>Só o glifo, na cor dos ícones, para quem já tem o próprio quadrado (cabeçalhos de cartão e blocos do Início).</summary>
    public static FrameworkElement ForGlyph(string glyph, double size)
    {
        var tb = Glyph(glyph, size);
        tb.SetResourceReference(TextBlock.ForegroundProperty, "IconA");
        return tb;
    }

    /// <summary>O glifo dentro do bloco neutro, no tamanho pedido.</summary>
    public static Border Tile(string glyph, double size)
    {
        var tile = new Border
        {
            Width = size, Height = size, CornerRadius = TileCorner(size), VerticalAlignment = VerticalAlignment.Center,
            Child = ForGlyph(glyph, Math.Round(size * 0.58)),
        };
        tile.SetResourceReference(Border.BackgroundProperty, "IconB");
        return tile;
    }

    /// <summary>Bloco do menu: igual ao <see cref="Tile"/>, mas acende no destaque quando o item está marcado.
    /// As cores vão por Style (e não direto no elemento) para o gatilho conseguir trocá-las.</summary>
    private static Border NavTile(string glyph, RadioButton item)
    {
        var isChecked = new Binding(nameof(RadioButton.IsChecked)) { Source = item };

        var tileStyle = new Style(typeof(Border));
        tileStyle.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("IconB")));
        var tileOn = new DataTrigger { Binding = isChecked, Value = true };
        tileOn.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Accent")));
        tileStyle.Triggers.Add(tileOn);

        var textStyle = new Style(typeof(TextBlock));
        textStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("IconA")));
        var textOn = new DataTrigger { Binding = isChecked, Value = true };
        textOn.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("Ink")));
        textStyle.Triggers.Add(textOn);

        var text = Glyph(glyph, 14);
        text.Style = textStyle;
        return new Border { Width = 24, Height = 24, CornerRadius = TileCorner(24), Style = tileStyle, Child = text };
    }

    /// <summary>Coloca num bloco o glifo do primeiro TextBlock de cada item do menu.</summary>
    public static void ApplyToNav(Panel root)
    {
        if (ThemeManager.Legacy) return;
        foreach (var rb in Descendants<RadioButton>(root).ToList())
        {
            if (rb.Content is not StackPanel sp || sp.Children.Count == 0 || sp.Children[0] is not TextBlock glyph) continue;
            var icon = NavTile(glyph.Text, rb);
            icon.Margin = new Thickness(0, 0, 11, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.RemoveAt(0); // trocar direto pelo índice falha no WPF (o filho antigo ainda está ligado)
            sp.Children.Insert(0, icon);
        }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }
}
