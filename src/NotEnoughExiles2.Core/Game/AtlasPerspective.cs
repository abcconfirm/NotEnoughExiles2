namespace NotEnoughExiles2.Core.Game;

/// <summary>The game draws the Atlas in perspective. Dividing by a negative depth mirrors every node behind
/// the camera, so its position points away from where it really is.</summary>
public static class AtlasPerspective
{
    /// <summary>Where an off-screen grid position lies, seen from the screen centre: a point far outside the
    /// screen in the right direction. Null when the nodes do not fit a perspective. Solves the fit once.</summary>
    public static Func<(int X, int Y), (float X, float Y)>? Directions(
        IReadOnlyList<(int GridX, int GridY, float X, float Y)> nodes, float cx, float cy)
    {
        double[]? h = null;
        var origin = -1;
        Mirrored(nodes, cx, cy, ref h, ref origin);
        if (h is not { } m) return null;
        return grid =>
        {
            // The numerator alone keeps its direction in front of and behind the camera.
            double u = (grid.X - nodes[origin].GridX) / 50.0, v = (grid.Y - nodes[origin].GridY) / 50.0;
            double x = m[0] * u + m[1] * v + m[2], y = m[3] * u + m[4] * v + m[5];
            var scale = 20000 / Math.Max(1e-6, Math.Sqrt(x * x + y * y));
            return ((float)(cx + x * scale), (float)(cy + y * scale));
        };
    }

    /// <summary>Finds the mirrored nodes by fitting grid → position (a homography) over all nodes.
    /// <paramref name="cx"/>/<paramref name="cy"/> is the screen centre in the nodes' own units.
    /// Marks nothing when the positions do not fit a perspective.</summary>
    public static bool[] Mirrored(IReadOnlyList<(int GridX, int GridY, float X, float Y)> nodes, float cx, float cy)
    {
        double[]? h = null;
        var origin = -1;
        return Mirrored(nodes, cx, cy, ref h, ref origin);
    }

    private static bool[] Mirrored(IReadOnlyList<(int GridX, int GridY, float X, float Y)> nodes, float cx, float cy,
        ref double[]? fit, ref int origin)
    {
        var mirrored = new bool[nodes.Count];
        // Scaled to keep the equations well conditioned. The origin is the node nearest to the screen centre,
        // which is always in front of the camera, so its depth can be fixed to 1.
        var nearest = double.MaxValue;
        var p = new (double X, double Y, double Length)[nodes.Count];
        for (var i = 0; i < nodes.Count; i++)
        {
            double x = (nodes[i].X - cx) / 2000, y = (nodes[i].Y - cy) / 2000;
            p[i] = (x, y, Math.Sqrt(x * x + y * y));
            if (p[i].Length < nearest) { nearest = p[i].Length; origin = i; }
        }
        if (origin < 0) return mirrored;
        var center = origin;
        (double U, double V) Grid(int i) =>
            ((nodes[i].GridX - nodes[center].GridX) / 50.0, (nodes[i].GridY - nodes[center].GridY) / 50.0);

        double[]? h = null;
        var limit = double.PositiveInfinity;
        // Refit without the outliers: some hidden nodes keep a linear position and are never mirrored.
        for (var round = 0; round < 5; round++)
        {
            var a = new double[8, 9];
            var used = 0;
            for (var i = 0; i < nodes.Count; i++)
            {
                if (!double.IsFinite(p[i].Length) || (h != null && Residual(h, i) > limit)) continue;
                used++;
                var (u, v) = Grid(i);
                var weight = 1 / Math.Max(1, p[i].Length * p[i].Length);
                Add(a, [u, v, 1, 0, 0, 0, -p[i].X * u, -p[i].X * v, p[i].X], weight);
                Add(a, [0, 0, 0, u, v, 1, -p[i].Y * u, -p[i].Y * v, p[i].Y], weight);
            }
            if (used < 30 || Solve(a) is not { } next) return mirrored;
            h = next;
            var errors = Enumerable.Range(0, nodes.Count).Where(i => double.IsFinite(p[i].Length))
                .Select(i => Residual(h, i)).Order().ToArray();
            limit = Math.Max(errors[errors.Length / 2] * 4, 1e-4);
        }
        if (limit > 0.4) return mirrored; // typical error above 10 percent: not this projection
        fit = h;

        for (var i = 0; i < nodes.Count; i++)
        {
            var (u, v) = Grid(i);
            var towardX = h![0] * u + h[1] * v + h[2];
            var towardY = h[3] * u + h[4] * v + h[5];
            mirrored[i] = towardX * p[i].X + towardY * p[i].Y < 0 && h[6] * u + h[7] * v + 1 < 0;
        }
        return mirrored;

        // Relative to the distance, because far positions grow without bound.
        double Residual(double[] m, int i)
        {
            var (u, v) = Grid(i);
            var w = m[6] * u + m[7] * v + 1;
            var ex = m[0] * u + m[1] * v + m[2] - p[i].X * w;
            var ey = m[3] * u + m[4] * v + m[5] - p[i].Y * w;
            return Math.Sqrt(ex * ex + ey * ey) / Math.Max(1, p[i].Length);
        }
    }

    /// <summary>Adds one weighted equation to the normal equations.</summary>
    private static void Add(double[,] a, ReadOnlySpan<double> row, double weight)
    {
        for (var i = 0; i < 8; i++)
            for (var j = 0; j < 9; j++) a[i, j] += weight * row[i] * row[j];
    }

    private static double[]? Solve(double[,] a)
    {
        for (var i = 0; i < 8; i++)
        {
            var pivot = i;
            for (var r = i + 1; r < 8; r++) if (Math.Abs(a[r, i]) > Math.Abs(a[pivot, i])) pivot = r;
            if (!(Math.Abs(a[pivot, i]) > 1e-12)) return null;
            for (var c = 0; c < 9; c++) (a[i, c], a[pivot, c]) = (a[pivot, c], a[i, c]);
            for (var r = 0; r < 8; r++)
            {
                if (r == i) continue;
                var f = a[r, i] / a[i, i];
                for (var c = i; c < 9; c++) a[r, c] -= f * a[i, c];
            }
        }
        var x = new double[8];
        for (var i = 0; i < 8; i++) x[i] = a[i, 8] / a[i, i];
        return x;
    }
}
