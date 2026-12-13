namespace Broomstick.Core.DiskMap;

public readonly record struct TreemapRect(double X, double Y, double Width, double Height)
{
    public double Area => Width * Height;
    public bool Contains(double x, double y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
}

/// <summary>
/// Layout "squarified" (Bruls, Huizing, van Wijk): áreas proporcionais aos tamanhos, retângulos o mais
/// próximo possível de quadrados. Espera tamanhos em ordem decrescente; itens com tamanho 0 recebem retângulo vazio.
/// </summary>
public static class TreemapLayout
{
    public static TreemapRect[] Squarify(IReadOnlyList<long> sizes, TreemapRect bounds)
    {
        var result = new TreemapRect[sizes.Count];
        double total = sizes.Where(s => s > 0).Sum(s => (double)s);
        if (total <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return result;

        var scale = bounds.Area / total;
        var items = Enumerable.Range(0, sizes.Count).Where(i => sizes[i] > 0).ToList();
        var free = bounds;
        int start = 0;

        while (start < items.Count)
        {
            var side = Math.Min(free.Width, free.Height);
            int end = start + 1;
            double rowSum = Area(start);
            double worst = Worst(start, end, rowSum, side);

            while (end < items.Count)
            {
                var nextSum = rowSum + Area(end);
                var nextWorst = Worst(start, end + 1, nextSum, side);
                if (nextWorst > worst) break;
                rowSum = nextSum;
                worst = nextWorst;
                end++;
            }

            // Último grupo ocupa todo o espaço restante (evita frestas por arredondamento).
            bool last = end == items.Count;
            if (free.Width >= free.Height)
            {
                var thickness = last ? free.Width : rowSum / free.Height;
                double y = free.Y;
                for (int k = start; k < end; k++)
                {
                    var h = k == end - 1 ? free.Y + free.Height - y : Area(k) / thickness;
                    result[items[k]] = new TreemapRect(free.X, y, thickness, h);
                    y += h;
                }
                free = new TreemapRect(free.X + thickness, free.Y, Math.Max(0, free.Width - thickness), free.Height);
            }
            else
            {
                var thickness = last ? free.Height : rowSum / free.Width;
                double x = free.X;
                for (int k = start; k < end; k++)
                {
                    var w = k == end - 1 ? free.X + free.Width - x : Area(k) / thickness;
                    result[items[k]] = new TreemapRect(x, free.Y, w, thickness);
                    x += w;
                }
                free = new TreemapRect(free.X, free.Y + thickness, free.Width, Math.Max(0, free.Height - thickness));
            }
            start = end;
        }
        return result;

        double Area(int k) => sizes[items[k]] * scale;

        // Pior proporção (lado maior / lado menor) da linha [from, to) se disposta ao longo de um lado de comprimento side.
        double Worst(int from, int to, double sum, double side)
        {
            double max = 0, min = double.MaxValue;
            for (int k = from; k < to; k++) { var a = Area(k); max = Math.Max(max, a); min = Math.Min(min, a); }
            var s2 = sum * sum;
            var w2 = side * side;
            return Math.Max(w2 * max / s2, s2 / (w2 * min));
        }
    }
}
