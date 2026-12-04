using System;
using System.Drawing;
using System.Windows.Forms;

class FancyButton : Control
{
    public string Title = "", Sub = "";
    public Color Accent = MainForm.Gold;
    public Font TitleFont, SubFont;
    public bool Small;
    bool hover, down;

    public FancyButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); Update(); ClickSound.Play(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); Update(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.R * t + b.R * (1 - t)), (int)(a.G * t + b.G * (1 - t)), (int)(a.B * t + b.B * (1 - t)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : MainForm.BgColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float scale = g.DpiX / 96f;
        int rad = (int)(6 * scale);
        var r = new Rectangle(1, 1, Width - 3, Height - 3);
        if (down && Enabled) r.Inflate(-(int)(2 * scale), -(int)(2 * scale));
        Color acc = Enabled ? Accent : Color.FromArgb(190, 190, 190);
        Color fill, border, tc;
        if (Small)
        {
            fill = !Enabled ? Color.FromArgb(236, 236, 236) : down ? Mix(acc, Color.White, 0.25f) : hover ? Mix(acc, Color.White, 0.10f) : Color.White;
            border = acc;
            tc = Enabled ? MainForm.Light : Color.FromArgb(150, 150, 150);
        }
        else
        {
            fill = !Enabled ? Color.FromArgb(205, 205, 205) : down ? Mix(acc, Color.Black, 0.80f) : hover ? Mix(acc, Color.White, 0.85f) : acc;
            border = fill;
            tc = Color.White;
        }
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        {
            path.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            path.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            path.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            path.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            path.CloseFigure();
            using (var br = new SolidBrush(fill)) g.FillPath(br, path);
            using (var p = new Pen(border, 1.5f * scale)) g.DrawPath(p, path);
        }
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        Font tf = TitleFont ?? Font;
        if (string.IsNullOrEmpty(Sub))
        {
            TextRenderer.DrawText(g, Title, tf, r, tc, flags);
        }
        else
        {
            int mid = Height / 2;
            TextRenderer.DrawText(g, Title, tf, new Rectangle(0, 0, Width, mid + (int)(6 * scale)), tc, flags);
            TextRenderer.DrawText(g, Sub, SubFont ?? Font, new Rectangle(0, mid + (int)(4 * scale), Width, mid - (int)(14 * scale)),
                Color.FromArgb(235, 255, 255, 255), flags);
        }
    }
}

class ThinProgress : Control
{
    int max = 1, val;
    public int Maximum { get { return max; } set { max = Math.Max(1, value); Invalidate(); } }
    public int Value { get { return val; } set { val = Math.Max(0, Math.Min(value, max)); Invalidate(); Update(); } }
    public ThinProgress() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.FromArgb(228, 228, 228));
        int w = (int)((long)Width * val / max);
        if (w > 0)
            using (var b = new SolidBrush(MainForm.Gold))
                e.Graphics.FillRectangle(b, 0, 0, w, Height);
    }
}

static class ClickSound
{
    public static bool Enabled = true;
    static System.Media.SoundPlayer click, silence;
    static bool awake;
    static Timer resume;

    static byte[] MakeWav(int ms, bool withClick)
    {
        int rate = 44100, n = rate * ms / 1000;
        var mem = new System.IO.MemoryStream();
        var w = new System.IO.BinaryWriter(mem);
        w.Write(new char[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2);
        w.Write(new char[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(new char[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
        for (int i = 0; i < n; i++)
        {
            double v = 0;
            if (withClick)
            {
                double t = (double)i / rate;
                v = Math.Sin(2 * Math.PI * 1700 * t) * Math.Exp(-t / 0.005) * 0.44;
            }
            w.Write((short)(v * 32767));
        }
        w.Flush();
        return mem.ToArray();
    }

    static void Init()
    {
        if (click != null) return;
        click = new System.Media.SoundPlayer(new System.IO.MemoryStream(MakeWav(40, true)));
        click.Load();
        silence = new System.Media.SoundPlayer(new System.IO.MemoryStream(MakeWav(500, false)));
        silence.Load();
        resume = new Timer { Interval = 150 };
        resume.Tick += (s, e) => { resume.Stop(); try { if (awake && Enabled) silence.PlayLooping(); } catch { } };
    }

    // 視窗在前景時持續播放無聲音訊，讓音效裝置不要進入省電而吃掉喀聲
    public static void KeepAwake(bool on)
    {
        try
        {
            Init();
            awake = on && Enabled;
            if (awake) silence.PlayLooping();
            else { resume.Stop(); silence.Stop(); }
        }
        catch { }
    }

    public static void Play()
    {
        if (!Enabled) return;
        try
        {
            Init();
            click.Play();
            if (awake) { resume.Stop(); resume.Start(); }
        }
        catch { }
    }
}
