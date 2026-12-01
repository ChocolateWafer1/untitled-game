using System.Numerics;
using Raylib_cs;
namespace UntitledGame;

/// Character select: nine save files, each showing the one character it belongs to.
public sealed class SelectScreen
{
    readonly AvatarAnim[] an = new AvatarAnim[Saves.Max]; readonly Painter[] pt = new Painter[Saves.Max]; readonly Texture2D[] tex = new Texture2D[Saves.Max]; readonly AvatarPainter ap = new(); float openT; Saves.Slot asking; float askT; readonly float[] wave = new float[Saves.Max];
    const float CW = 188, CH = 88, Gap = 6, Top = 52;
    public void Open() { openT = 0; asking = null; Saves.Refresh(); for (int i = 0; i < Saves.Max; i++) { an[i] ??= new AvatarAnim(); an[i].Set(Anim.Idle); if (pt[i] == null) { pt[i] = new Painter(110, 150); tex[i] = pt[i].ToTexture(); } pt[i].Clear(); pt[i].Upload(tex[i]); } for (int i = 0; i < Saves.All.Count; i++) Paint(i); }
    // Each character's size is worked out once, standing still, so waving or walking never makes them shrink and grow.
    readonly float[] fit = new float[Saves.Max]; readonly AvatarData[] fitFor = new AvatarData[Saves.Max];
    void Paint(int i)
    {
        var d = Saves.All[i].Data.Avatar;
        if (fitFor[i] != d)
        {
            fitFor[i] = d; fit[i] = 1.02f; pt[i].Clear(); ap.Draw(pt[i], d, Pose.Stand, 1.02f, 55, 142, outlinePx: 1);
            int half = 0, top = 142; for (int y = 0; y < pt[i].H; y++) for (int x = 0; x < pt[i].W; x++) if (pt[i].Px[y * pt[i].W + x].A > 0) { half = Math.Max(half, Math.Abs(x - 55)); top = Math.Min(top, y); } // the frame shows 29 px either side and 102 above the feet
            fit[i] = 1.02f * MathF.Min(1, MathF.Min(27f / MathF.Max(1, half), 102f / MathF.Max(1, 142 - top)));
        }
        pt[i].Clear(); ap.Draw(pt[i], d, an[i].Pose, fit[i], 55, 142, outlinePx: 1); pt[i].Upload(tex[i]);
    }
    static string Time(double s) => s < 60 ? "just started" : s < 3600 ? (int)(s / 60) + "m played" : (int)(s / 3600) + "h " + (int)(s / 60 % 60) + "m played";
    public void Update(float dt)
    {
        openT += dt; for (int i = 0; i < Saves.All.Count; i++) { var d = Saves.All[i].Data.Avatar; an[i].IdleStyle = d.Idle; an[i].Wind = .3f; wave[i] -= dt; if (wave[i] <= 0) an[i].Set(Anim.Idle); if (an[i].Update(dt)) Paint(i); }
        if (In.Press(Act.Menu) || In.PadBack) { if (asking != null) { asking = null; Snd.Play("close", .7f); } else Program.BackToTitle(); }
    }
    public void Draw()
    {
        float W = Ui.VW, H = Ui.VH; Raylib.DrawRectangle(-2, -2, (int)W + 4, (int)H + 4, new Color(34, 18, 26, (int)(M.Clamp(openT * 3) * 130))); Font.Draw("Choose a character", W / 2, 18, Ui.Cream, 2.4f, .5f, Ui.Ink, 1); Font.Draw(Saves.All.Count + " of " + Saves.Max + " save files", W / 2, 43, new Color(240, 214, 176, 255), 1, .5f, Ui.Ink);
        float k3 = MathF.Min(1, (W - 20) / (CW * 3 + 24)); float gx = (W - CW * 3 - 24) / 2, gy = Top; bool en = Ui.Enabled; if (asking != null) Ui.Enabled = false;
        for (int i = 0; i < Saves.Max; i++)
        {
            float x = gx + i % 3 * (CW + 12), y = gy + i / 3 * (CH + Gap); float born = Store.Cfg.ReduceMotion ? 1 : Ease.OutBack(M.Clamp(openT * 2.6f - i * .08f)); if (born <= 0) continue; Ui.PushScale(x + CW / 2, y + CH / 2, born, born);
            if (i < Saves.All.Count) Card(i, x, y); else Empty(i, x, y); Ui.PopScale();
        }
        if (Ui.Button("selback", "Back", 12, 12, 72, 24, "btn", "left", text: 1.25f)) Program.BackToTitle(); Ui.Enabled = en; if (asking != null) Ask(); Font.Draw("Version " + Saves.GameVer, W - 6, H - 13, new Color(240, 214, 176, 170), 1, 1);
    }
    void Card(int i, float x, float y)
    {
        var s = Saves.All[i]; var d = s.Data; var a = Ui.A("sel" + i); bool over = Ui.Over(x, y, CW, CH); a.Hover.Update(over ? 1 : 0, 300, 18, Ui.DT); if (over && !a.Was) { Snd.Play("hover", .4f); an[i].Set(Anim.Wave); an[i].StateT = 0; wave[i] = 1.5f; } a.Was = over; y += MathF.Round(-a.Hover.X * 3 * (Store.Cfg.ReduceMotion ? 0 : 1));
        Ui.Nine("panel", x, y, CW, CH, Color.White); Raylib.DrawRectangleGradientV((int)x + 12, (int)y + 11, 62, (int)CH - 22, new Color(250, 222, 170, 255), new Color(224, 176, 124, 255)); Raylib.BeginBlendMode(BlendMode.Additive); Ui.GlowAt(x + 43, y + 40, 40, new Color(255, 220, 150, (int)(50 + 40 * M.Clamp(a.Hover.X)))); Raylib.EndBlendMode(); Ui.Clip(x + 12, y + 3, 62, CH - 14); Ui.Tex(tex[i], x + 43 - 55, y + 6 - 38, 1, Color.White); Ui.Unclip();
        Font.Draw(d.Avatar.Name, x + 84, y + 11, Ui.Ink, Font.Width(d.Avatar.Name, 1.5f) > CW - 98 ? 1.15f : 1.5f); Font.Draw("Day " + d.Day + "   " + d.Mined + " dug", x + 84, y + 27, Ui.Soft); Font.Draw(s.Newer ? "Made in version " + d.Ver : Time(d.Seconds), x + 84, y + 38, s.Newer ? Ui.Red : Ui.Soft);
        if (Ui.Button("play" + i, "Play", x + 83, y + CH - 33, 42, 24, "btnG", text: 1.25f, tip: s.Newer ? "Update the game to play this save" : null, disabled: s.Newer)) { an[i].Set(Anim.Cheer); wave[i] = 3; Program.PlaySave(s, new(x + 45, y + CH / 2)); }
        if (Ui.Button("edit" + i, null, x + 128, y + CH - 33, 24, 24, "btnB", "top", "Edit avatar", disabled: s.Newer)) Program.EditAvatar(s, new(x + 45, y + CH / 2), false);
        if (Ui.Button("del" + i, null, x + CW - 35, y + CH - 33, 24, 24, "btnR", "x", "Delete")) { asking = s; askT = 0; Snd.Play("open", .7f); }
    }
    void Empty(int i, float x, float y)
    {
        var (a, hit, over) = Ui.Widget("new" + i, x, y, CW, CH); float p = M.Clamp(a.Press.X, -.5f, .5f) * .3f; Ui.PushScale(x + CW / 2, y + CH / 2, 1 + a.Hover.X * .03f + p, 1 + a.Hover.X * .03f - p); Ui.Nine("paper", x, y, CW, CH, new Color(255, 255, 255, (int)(150 + 80 * M.Clamp(a.Hover.X)))); float b = M.Sin(Ui.T * 2.4f + i) * 2; Font.Draw("+", x + CW / 2, y + 18 + b, over ? Ui.Orange : Ui.Soft, 4, .5f); Font.Draw("New character", x + CW / 2, y + 58, over ? Ui.Ink : Ui.Soft, 1.25f, .5f); Ui.PopScale(); if (hit) Program.NewCharacter();
    }
    void Ask()
    {
        askT += Ui.DT; float W = Ui.VW, H = Ui.VH, k = Store.Cfg.ReduceMotion ? 1 : Ease.OutBack(M.Clamp(askT * 5)); Raylib.DrawRectangle(-2, -2, (int)W + 4, (int)H + 4, new Color(24, 10, 14, (int)(130 * M.Clamp(askT * 6)))); float w = 260, h = 112, x = (W - w) / 2, y = (H - h) / 2; Ui.PushScale(W / 2, H / 2, MathF.Max(.01f, k), MathF.Max(.01f, k)); Ui.Nine("panel", x, y, w, h, Color.White); Font.Draw("Delete " + asking.Data.Avatar.Name + "?", W / 2, y + 16, Ui.Ink, 1.75f, .5f); Font.Draw("This character and their whole world", W / 2, y + 38, Ui.Soft, 1, .5f); Font.Draw("will be removed from the game.", W / 2, y + 49, Ui.Soft, 1, .5f);
        if (Ui.Button("askno", "Keep", x + 22, y + h - 42, 104, 27, "btnG", "check", text: 1.25f)) { asking = null; Snd.Play("close", .7f); } else if (Ui.Button("askyes", "Delete", x + w - 126, y + h - 42, 104, 27, "btnR", "x", text: 1.25f, disabled: askT < .7f)) { Saves.Delete(asking); asking = null; Snd.Play("undo", 1, .7f); for (int i = 0; i < Saves.All.Count; i++) Paint(i); }
        Ui.PopScale();
    }
}
