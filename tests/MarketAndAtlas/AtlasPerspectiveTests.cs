using NotEnoughExiles2.Core.Game;

internal static class AtlasPerspectiveTests
{
    public static void Run(Action<bool, string> check)
    {
        // Close to the perspective measured live on 2026-12-23, including the jitter of node positions.
        const float cx = 1400, cy = 900;
        var random = new Random(7);
        var nodes = new List<(int GridX, int GridY, float X, float Y)>();
        var behind = new List<bool>();
        for (var gx = -110; gx <= 80; gx += 5)
            for (var gy = -40; gy <= 95; gy += 5)
            {
                double u = (gx - 54 + random.NextDouble() - 0.5) / 50, v = (gy - 28 + random.NextDouble() - 0.5) / 50;
                var w = 0.563 * u + 0.558 * v + 1;
                if (Math.Abs(w) < 0.02) continue;
                nodes.Add((gx, gy, (float)((2.10 * u - 1.18 * v) / w * 2000 + cx), (float)((-1.05 * u - 1.06 * v) / w * 2000 + cy)));
                behind.Add(w < 0);
            }
        var ordinary = nodes.Count;
        // Hidden Crux nodes keep a linear position, so they must stay as they are even behind the camera.
        foreach (var (gx, gy) in new[] { (-93, 2), (-111, 25), (-78, 4), (-59, 1), (66, 34) })
            nodes.Add((gx, gy, (float)((2.10 * (gx - 54) - 1.18 * (gy - 28)) / 50 * 1500 + cx),
                (float)((-1.05 * (gx - 54) - 1.06 * (gy - 28)) / 50 * 1500 + cy)));

        var mirrored = AtlasPerspective.Mirrored(nodes, cx, cy);
        check(behind.Contains(true) && behind.Contains(false) && mirrored.Take(ordinary).SequenceEqual(behind),
            "Exactly the Atlas nodes behind the camera are mirrored");
        check(!mirrored.Skip(ordinary).Contains(true), "Hidden nodes with linear positions are left alone");
        check(!AtlasPerspective.Mirrored(nodes.Take(10).ToList(), cx, cy).Contains(true) &&
            AtlasPerspective.Mirrored([], cx, cy).Length == 0, "Too few nodes mark nothing");
        var toward = AtlasPerspective.Directions(nodes, cx, cy)!;
        check(new[] { (120, 28), (54, 140), (-160, 28), (54, -90), (-150, 120) }.All(g =>
        {
            double u = (g.Item1 - 54) / 50.0, v = (g.Item2 - 28) / 50.0, x = 2.10 * u - 1.18 * v, y = -1.05 * u - 1.06 * v;
            var (px, py) = toward(g);
            return ((px - cx) * x + (py - cy) * y) / (Math.Sqrt(x * x + y * y) * 20000) > 0.995;
        }), "Unloaded places point the right way, even behind the camera");
        check(AtlasPerspective.Directions(nodes.Take(10).ToList(), cx, cy) == null, "No direction without a fit");
        var flat = nodes.Select(n => (n.GridX, n.GridY, n.GridX * 60f, n.GridY * 50f)).ToList();
        check(!AtlasPerspective.Mirrored(flat, 0, 0).Contains(true), "A flat map mirrors nothing");
    }
}
