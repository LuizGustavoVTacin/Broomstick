using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Broomstick.Core;
using Broomstick.Core.DiskMap;

namespace Broomstick.App.Controls;

/// <summary>
/// Desenha os filhos de <see cref="Root"/> como treemap, com um nível de aninhamento para pastas grandes.
/// Cor = tipo (pasta / arquivo / arquivos menores agrupados): só 3 cores, todas distinguíveis entre si e no escuro.
/// Clique numa pasta executa <see cref="NodeClickCommand"/>; passar o mouse mostra os detalhes.
/// </summary>
public sealed class TreemapControl : FrameworkElement
{
    // Paleta validada (categórica, modo escuro, todos os pares): azul e laranja + cinza neutro para o agrupado.
    private static readonly Brush FolderFill = Frozen("#338ced");
    private static readonly Brush FileFill = Frozen("#e76624");
    private static readonly Brush SmallFilesFill = Frozen("#7a7a7a");
    private static readonly Brush ContainerFill = Frozen("#262626");
    private static readonly Brush TextOnFill = Frozen("#191919");
    private static readonly Brush TextPrimary = Frozen("#efefef");
    private static readonly Pen HoverPen = new(Frozen("#efefef"), 2);

    private const double Gap = 2;          // espaço entre blocos
    private const double HeaderHeight = 18; // faixa com o nome da pasta aninhada
    private const double Radius = 2;

    private readonly List<(TreemapRect Rect, DiskNode Node)> _hits = [];
    private readonly ToolTip _tip = new() { Placement = System.Windows.Controls.Primitives.PlacementMode.Relative };
    private DiskNode? _hovered;
    private readonly Typeface _typeface = new("Segoe UI");
    private readonly Typeface _bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    static TreemapControl() => HoverPen.Freeze();

    public TreemapControl()
    {
        _tip.PlacementTarget = this;
        ClipToBounds = true;
        Cursor = Cursors.Arrow;
    }

    public static readonly DependencyProperty RootProperty = DependencyProperty.Register(
        nameof(Root), typeof(DiskNode), typeof(TreemapControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public DiskNode? Root
    {
        get => (DiskNode?)GetValue(RootProperty);
        set => SetValue(RootProperty, value);
    }

    public static readonly DependencyProperty NodeClickCommandProperty = DependencyProperty.Register(
        nameof(NodeClickCommand), typeof(ICommand), typeof(TreemapControl));

    public ICommand? NodeClickCommand
    {
        get => (ICommand?)GetValue(NodeClickCommandProperty);
        set => SetValue(NodeClickCommandProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        _hits.Clear();
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // recebe eventos de mouse em toda a área
        if (Root is not { } root || ActualWidth < 4 || ActualHeight < 4) return;

        var bounds = new TreemapRect(0, 0, ActualWidth, ActualHeight);
        var rects = TreemapLayout.Squarify(root.Children.Select(c => c.Size).ToList(), bounds);
        for (int i = 0; i < rects.Length; i++)
        {
            var node = root.Children[i];
            var r = Inset(rects[i], Gap / 2);
            if (r.Width < 1 || r.Height < 1) continue;

            if (node.IsDirectory && node.Size > 0 && r.Width >= 90 && r.Height >= 60 && node.Children.Count > 0)
                DrawContainer(dc, node, r);
            else
                DrawTile(dc, node, r);
        }

        if (_hovered is not null && _hits.FirstOrDefault(h => h.Node == _hovered) is { Node: not null } hit)
            dc.DrawRoundedRectangle(null, HoverPen, ToRect(Inset(hit.Rect, 1)), Radius, Radius);
    }

    private void DrawContainer(DrawingContext dc, DiskNode dir, TreemapRect r)
    {
        dc.DrawRoundedRectangle(ContainerFill, null, ToRect(r), Radius, Radius);
        _hits.Add((r, dir)); // registrado antes: os filhos, mais específicos, são testados primeiro (busca de trás pra frente)
        DrawLabel(dc, $"{dir.Name} · {ByteSize.Format(dir.Size)}", r.X + 6, r.Y + 2, r.Width - 12, TextPrimary, _bold);

        var inner = new TreemapRect(r.X + Gap, r.Y + HeaderHeight, r.Width - 2 * Gap, r.Height - HeaderHeight - Gap);
        var rects = TreemapLayout.Squarify(dir.Children.Select(c => c.Size).ToList(), inner);
        for (int i = 0; i < rects.Length; i++)
        {
            var child = Inset(rects[i], Gap / 2);
            if (child.Width >= 1 && child.Height >= 1) DrawTile(dc, dir.Children[i], child);
        }
    }

    private void DrawTile(DrawingContext dc, DiskNode node, TreemapRect r)
    {
        var fill = node.Kind switch
        {
            DiskNodeKind.Directory => FolderFill,
            DiskNodeKind.File => FileFill,
            _ => SmallFilesFill,
        };
        dc.DrawRoundedRectangle(fill, null, ToRect(r), Radius, Radius);
        _hits.Add((r, node));

        if (r.Width >= 48 && r.Height >= 18)
            DrawLabel(dc, node.Name, r.X + 4, r.Y + 2, r.Width - 8, TextOnFill, _bold);
        if (r.Width >= 48 && r.Height >= 34)
            DrawLabel(dc, ByteSize.Format(node.Size), r.X + 4, r.Y + 17, r.Width - 8, TextOnFill, _typeface);
    }

    private void DrawLabel(DrawingContext dc, string text, double x, double y, double maxWidth, Brush brush, Typeface face)
    {
        if (maxWidth < 10) return;
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 12, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = maxWidth,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        dc.DrawText(ft, new Point(x, y));
    }

    private DiskNode? HitTest(Point p)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].Rect.Contains(p.X, p.Y)) return _hits[i].Node;
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        var node = HitTest(p);
        if (node != _hovered)
        {
            _hovered = node;
            InvalidateVisual();
            Cursor = node is { IsDirectory: true } ? Cursors.Hand : Cursors.Arrow;
        }

        if (node is null || Root is null) { _tip.IsOpen = false; return; }
        _tip.Content = Describe(node, Root);
        _tip.HorizontalOffset = p.X + 16;
        _tip.VerticalOffset = p.Y + 16;
        _tip.IsOpen = true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _tip.IsOpen = false;
        _hovered = null;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (HitTest(e.GetPosition(this)) is { IsDirectory: true } node && NodeClickCommand?.CanExecute(node) == true)
        {
            _tip.IsOpen = false;
            _hovered = null;
            NodeClickCommand.Execute(node);
        }
    }

    private static string Describe(DiskNode node, DiskNode root)
    {
        var share = root.Size > 0 ? 100.0 * node.Size / root.Size : 0;
        var kind = node.Kind switch
        {
            DiskNodeKind.Directory => $"Pasta · {node.FileCount:N0} arquivos · clique para abrir",
            DiskNodeKind.File => "Arquivo",
            _ => "Arquivos pequenos agrupados",
        };
        return $"{node.Name}\n{ByteSize.Format(node.Size)} ({share:0.0}% de {root.Name})\n{kind}";
    }

    private static TreemapRect Inset(TreemapRect r, double d) =>
        new(r.X + d, r.Y + d, Math.Max(0, r.Width - 2 * d), Math.Max(0, r.Height - 2 * d));

    private static Rect ToRect(TreemapRect r) => new(r.X, r.Y, r.Width, r.Height);

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
