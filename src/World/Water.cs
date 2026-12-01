using System.IO.Compression;
using System.Numerics;
namespace UntitledGame;

/// Water that flows. Every tile holds some amount of water (1 = full; a little more than 1 deep down, where it is pressed
/// together, which is what lets levels even out through U-bends). Each step water falls, spreads sideways and is pushed up,
/// near the player only, so far-away water simply waits. The sea at either end never runs out: its tiles are sources.
public sealed partial class World
{
    public readonly float[] Mass = new float[W * H];
    /// How much water moved through each tile lately, for currents: + is right / down.
    public readonly float[] FlowX = new float[W * H], FlowY = new float[W * H];
    readonly float[] next = new float[W * H]; readonly bool[] source = new bool[W * H]; byte[] mass0 = Array.Empty<byte>();
    const float MaxM = 1, Comp = .02f, MinM = .004f, MinF = .01f, MaxSpeed = 1;
    /// Places where falling water lands in other water this step, for splashes and waves.
    public readonly List<(int x, float f)> Impacts = new();
    public Action<int, int, int, int> WaterChanged;
    float waterT;

    static float Stable(float total) => total <= MaxM ? MaxM : total < 2 * MaxM + Comp ? (MaxM * MaxM + total * Comp) / (MaxM + Comp) : (total + Comp) / 2;
    bool Open(int i) => Tile[i] == T.Air;

    /// From the grown world's pools: full tiles, a partly full top row, and a little extra pressure the deeper it goes.
    void InitWater()
    {
        Array.Clear(Mass); Array.Clear(source);
        for (int x = 0; x < W; x++)
        {
            int depth = 0;
            for (int y = 0; y < H; y++)
            {
                int i = y * W + x; if (Wet[i] == 0 || Tile[i] != T.Air) { depth = 0; continue; }
                var p = Pools[Wet[i] - 1]; float m = depth == 0 ? M.Clamp(((y + 1) * TS - p.Surf) / TS, .05f, 1) : 1 + Comp * depth; Mass[i] = m; depth++;
                if (p.Kind == Water.Sea) source[i] = true;
            }
        }
        mass0 = new byte[W * H]; for (int i = 0; i < W * H; i++) mass0[i] = Q(Mass[i]);
    }
    static byte Q(float m) => (byte)Math.Clamp((int)MathF.Round(m * 200), 0, 255);
    /// Old saves never stored water: holes they dug next to water were flooded as they loaded. Keep that look.
    void SyncFlooded() { for (int i = 0; i < W * H; i++) if (Wet[i] != 0 && Mass[i] <= 0 && Tile[i] == T.Air) Mass[i] = 1; }

    /// One step of flow over a box of tiles.
    public void StepWater(int x0, int y0, int x1, int y1)
    {
        x0 = Math.Max(1, x0); y0 = Math.Max(1, y0); x1 = Math.Min(W - 2, x1); y1 = Math.Min(H - 2, y1); Impacts.Clear();
        for (int y = y0; y <= y1; y++) Array.Copy(Mass, y * W + x0, next, y * W + x0, x1 - x0 + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int i = y * W + x; float m = Mass[i]; if (m <= 0 || !Open(i)) continue; float rem = m;
                int b = i + W; if (y < y1 && Open(b))
                {
                    float f = Stable(rem + Mass[b]) - Mass[b]; if (f > MinF) f *= .5f; f = M.Clamp(f, 0, MathF.Min(MaxSpeed, rem));
                    if (f > 0) { Move(i, b, f); rem -= f; FlowY[i] += f; if (f > .08f && Mass[b] > .6f && Mass[b - W] < .3f + f) Impacts.Add((x, f)); }
                }
                if (rem <= 0) continue;
                int l = i - 1; if (x > x0 && Open(l)) { float f = (m - Mass[l]) / 4; if (f > MinF) f *= .5f; f = M.Clamp(f, 0, rem); if (f > 0) { Move(i, l, f); rem -= f; FlowX[i] -= f; } }
                if (rem <= 0) continue;
                int r = i + 1; if (x < x1 && Open(r)) { float f = (m - Mass[r]) / 4; if (f > MinF) f *= .5f; f = M.Clamp(f, 0, rem); if (f > 0) { Move(i, r, f); rem -= f; FlowX[i] += f; } }
                if (rem <= 0) continue;
                int u = i - W; if (y > y0 && Open(u)) { float f = rem - Stable(rem + Mass[u]); if (f > MinF) f *= .5f; f = M.Clamp(f, 0, MathF.Min(MaxSpeed, rem)); if (f > 0) { Move(i, u, f); rem -= f; FlowY[i] -= f; } }
            }
        int dx0 = W, dy0 = H, dx1 = -1, dy1 = -1;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int i = y * W + x; float o = Mass[i], n = next[i];
                if (source[i]) n = MathF.Max(n, mass0[i] / 200f); // the sea never runs out
                if (n < MinM) { n = 0; if (Wet[i] != 0 && !source[i]) Wet[i] = 0; } else if (Wet[i] == 0) Wet[i] = 1;
                Mass[i] = n; FlowX[i] *= .82f; FlowY[i] *= .82f;
                if (Q(o) != Q(n)) { dx0 = Math.Min(dx0, x); dx1 = Math.Max(dx1, x); dy0 = Math.Min(dy0, y); dy1 = Math.Max(dy1, y); }
            }
        if (dx1 >= 0) WaterChanged?.Invoke(dx0, dy0, dx1, dy1);
    }
    void Move(int a, int b, float f) { next[a] -= f; next[b] += f; if (Wet[b] == 0 || Mass[b] < MinM) Wet[b] = Wet[a]; }

    /// Steps the water around the player at a steady rate.
    void FlowWater(float dt, float px, float py)
    {
        waterT += dt; int n = 0; int cx = (int)(px / TS), cy = (int)(py / TS);
        while (waterT >= 1 / 40f && n < 3) { waterT -= 1 / 40f; n++; StepWater(cx - 90, cy - 55, cx + 90, cy + 55); }
        if (waterT > .2f) waterT = 0;
    }

    // ---------------------------------------------------------------- reading
    /// The water surface above a wet tile, in pixels.
    public float SurfaceOf(int tx, int ty)
    {
        int y = ty; for (int k = 0; k < 40 && y > 0 && Mass[(y - 1) * W + tx] >= MinM && Tile[(y - 1) * W + tx] == T.Air; k++) y--;
        return y * TS + (1 - MathF.Min(Mass[y * W + tx], 1)) * TS;
    }
    /// The surface of the water at a point, or NaN when the point is not in water.
    public float SurfaceAt(float x, float y)
    {
        int tx = (int)MathF.Floor(x / TS), ty = (int)MathF.Floor(y / TS); if (tx < 0 || ty < 0 || tx >= W || ty >= H) return float.NaN; int i = ty * W + tx;
        if (Mass[i] < MinM || Tile[i] != T.Air) return float.NaN; float s = SurfaceOf(tx, ty); return y > s ? s : float.NaN;
    }
    /// The water body at a point (for its colours and kind), or null when the point is dry.
    public Pool PoolAt(float x, float y)
    {
        if (float.IsNaN(SurfaceAt(x, y))) return null; int i = (int)MathF.Floor(y / TS) * W + (int)MathF.Floor(x / TS); int id = Wet[i]; return id > 0 && id <= Pools.Count ? Pools[id - 1] : Pools.Count > 0 ? Pools[0] : null;
    }
    /// The first water surface at or below a point within a few tiles, or NaN.
    public float SurfaceBelow(float x, float y, int tiles = 6) { for (int k = 0; k <= tiles; k++) { float s = SurfaceAt(x, y + k * TS + 2); if (!float.IsNaN(s)) return s; } return float.NaN; }
    /// How the water is moving at a point, in pixels a second.
    public Vector2 CurrentAt(float x, float y)
    {
        int tx = (int)MathF.Floor(x / TS), ty = (int)MathF.Floor(y / TS); if (tx < 1 || ty < 1 || tx >= W - 1 || ty >= H - 1) return default; int i = ty * W + tx;
        return new Vector2(FlowX[i] + (FlowX[i - 1] + FlowX[i + 1]) * .5f, FlowY[i] + FlowY[i - W] * .5f) * 24 * 40 * .5f;
    }
    /// A block placed into water pushes that water up into the tile above.
    void Displace(int i) { if (Mass[i] <= 0) return; int u = i - W; if (u > 0 && Tile[u] == T.Air) { Mass[u] += Mass[i]; if (Wet[u] == 0) Wet[u] = Wet[i]; } Mass[i] = 0; WaterChanged?.Invoke(i % W, i / W - 1, i % W, i / W); }

    // ---------------------------------------------------------------- saving
    /// Every tile whose water differs from the grown world, packed small.
    public string SaveWater()
    {
        using var ms = new MemoryStream(); int n = 0;
        using (var df = new DeflateStream(ms, CompressionLevel.Optimal, true)) using (var bw = new BinaryWriter(df))
        {
            var list = new List<int>(); for (int i = 0; i < W * H; i++) if (Q(Mass[i]) != mass0[i]) list.Add(i); bw.Write(list.Count); int last = 0;
            foreach (int i in list) { bw.Write7BitEncodedInt(i - last); bw.Write(Q(Mass[i])); bw.Write(Wet[i]); last = i; n++; }
        }
        return n == 0 ? "" : Convert.ToBase64String(ms.ToArray());
    }
    void LoadWater(string s)
    {
        if (string.IsNullOrEmpty(s)) return;
        try
        {
            using var df = new DeflateStream(new MemoryStream(Convert.FromBase64String(s)), CompressionMode.Decompress); using var br = new BinaryReader(df); int n = br.ReadInt32(), i = 0;
            for (int k = 0; k < n; k++) { i += br.Read7BitEncodedInt(); byte m = br.ReadByte(), id = br.ReadByte(); if (i <= 0 || i >= W * H) break; if (Tile[i] != T.Air) continue; Mass[i] = m / 200f; Wet[i] = m == 0 ? (byte)0 : id; }
        }
        catch { }
    }
}
