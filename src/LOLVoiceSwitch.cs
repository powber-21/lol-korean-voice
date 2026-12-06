// LOL 語音切換（自動版）：介面維持中文，英雄語音與廣播換成韓文，全部自動。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: AssemblyTitle("LOL語音切換")]
[assembly: AssemblyProduct("LOL語音切換")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

class Pair { public string Src, Dst; public long Len; }

class MainForm : Form
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    const string Title = "LOL 語音切換";
    const string Version = "1.3"; // 發布新版時，這裡和最上面的 AssemblyVersion 要跟 GitHub Release 版號一起改
    const string DefaultLolDir = @"C:\Riot Games\League of Legends";
    const string ProductSettings = @"C:\ProgramData\Riot Games\Metadata\league_of_legends.live\league_of_legends.live.product_settings.yaml";
    static readonly string[] SubDirs = { "Champions", @"Maps\Shipping" };
    static readonly string[] LeagueProcs = { "LeagueClient", "LeagueClientUx", "LeagueClientUxRender", "League of Legends" };

    public static readonly Color BgColor = Color.FromArgb(246, 246, 246);
    public static readonly Color CardColor = Color.White;
    public static readonly Color Gold = Color.FromArgb(45, 50, 56);
    public static readonly Color GoldDark = Color.FromArgb(225, 225, 225);
    public static readonly Color Light = Color.FromArgb(30, 35, 40);
    public static readonly Color Grey = Color.FromArgb(110, 106, 96);
    public static readonly Color Teal = Color.FromArgb(45, 50, 56);
    public static readonly Color Red = Color.FromArgb(200, 55, 45);
    const string FontName = "Microsoft JhengHei UI";

    readonly string Root, KrDir, TwDir;
    string lolDir;
    bool preferKr = true, startupOn = true;
    Control[] moveCtrls; int[] baseTops; int baseHeight, warnShift; bool layoutReady;
    string Final { get { return Path.Combine(lolDir, @"Game\DATA\FINAL"); } }
    string Meta { get { return Path.Combine(lolDir, @"Game\content-metadata.json"); } }
    string SettingsPath { get { return Path.Combine(Root, "settings.txt"); } }

    Label lblPath, lblVoice, lblWarn, status;
    ToolTip pathTip;
    FancyButton btnTw, btnKr, btnUpdTw, btnUpdKr, btnPath, btnCheck;
    ThinProgress progress;
    NotifyIcon tray;
    Timer timer;
    bool working, reallyExit, startHidden, wasRunning, krDone, trayHintShown, startupRestore;
    DateTime uxSince = DateTime.MinValue, restoreAt = DateTime.MinValue;

    Label MakeLabel(Control parent, string text, int x, int y, int w, int h, float size, FontStyle style, Color fore)
    {
        var l = new Label { Text = text, Location = new Point(x, y), Size = new Size(w, h), ForeColor = fore, BackColor = parent.BackColor, Font = new Font(FontName, size, style) };
        parent.Controls.Add(l);
        return l;
    }

    public MainForm(bool hidden)
    {
        startHidden = hidden;
        Root = Path.GetDirectoryName(Application.ExecutablePath);
        KrDir = Path.Combine(Root, "LOL韓文語音備份");
        TwDir = Path.Combine(Root, "LOL中文語音備份");
        lolDir = LoadLolDir();

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = Title + " v" + Version;
        ClientSize = new Size(440, 388);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = BgColor;
        Font = new Font(FontName, 10);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        MakeLabel(this, "LOL 語音切換", 18, 12, 340, 36, 17, FontStyle.Bold, Gold);
        var gear = new GearButton { Location = new Point(386, 14), Size = new Size(34, 34) };
        Controls.Add(gear);
        gear.Click += (s, e) => Safe(OpenSettings);

        var card = new Panel { Location = new Point(20, 56), Size = new Size(400, 108), BackColor = CardColor };
        card.Paint += (s, e) =>
        {
            using (var pen = new Pen(GoldDark)) e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        Controls.Add(card);
        MakeLabel(card, "LOL 路徑", 16, 12, 80, 22, 10, FontStyle.Regular, Grey);
        lblPath = MakeLabel(card, "", 16, 38, 370, 22, 9.5f, FontStyle.Regular, Light);
        lblPath.AutoEllipsis = true;
        pathTip = new ToolTip();
        btnPath = new FancyButton { Location = new Point(328, 8), Size = new Size(60, 28), Accent = Gold, Title = "變更", TitleFont = new Font(FontName, 9.5f, FontStyle.Bold), Small = true };
        card.Controls.Add(btnPath);
        MakeLabel(card, "目前語音", 16, 72, 80, 28, 10, FontStyle.Regular, Grey);
        lblVoice = MakeLabel(card, "", 96, 68, 220, 32, 14, FontStyle.Bold, Light);
        btnCheck = new FancyButton { Location = new Point(328, 70), Size = new Size(60, 28), Accent = Gold, Title = "檢查", TitleFont = new Font(FontName, 9.5f, FontStyle.Bold), Small = true };
        card.Controls.Add(btnCheck);

        lblWarn = MakeLabel(this, "", 20, 174, 400, 30, 9.5f, FontStyle.Bold, Red);
        lblWarn.BackColor = Color.FromArgb(253, 230, 226);
        lblWarn.TextAlign = ContentAlignment.MiddleLeft;
        lblWarn.Padding = new Padding(10, 0, 0, 0);
        lblWarn.Visible = false;

        var big = new Font(FontName, 15, FontStyle.Bold);
        btnTw = new FancyButton { Location = new Point(20, 212), Size = new Size(192, 70), Accent = Gold, Title = "中文", TitleFont = big };
        btnKr = new FancyButton { Location = new Point(228, 212), Size = new Size(192, 70), Accent = Teal, Title = "韓文", TitleFont = big };
        var small = new Font(FontName, 10, FontStyle.Bold);
        btnUpdTw = new FancyButton { Location = new Point(20, 292), Size = new Size(192, 40), Accent = Gold, Title = "更新中文", TitleFont = small, Small = true };
        btnUpdKr = new FancyButton { Location = new Point(228, 292), Size = new Size(192, 40), Accent = Teal, Title = "更新韓文", TitleFont = small, Small = true };
        Controls.AddRange(new Control[] { btnTw, btnKr, btnUpdTw, btnUpdKr });

        progress = new ThinProgress { Location = new Point(20, 348), Size = new Size(400, 6) };
        Controls.Add(progress);
        status = MakeLabel(this, "", 20, 358, 400, 24, 9, FontStyle.Regular, Grey);

        btnTw.Click += (s, e) => Safe(ToChinese);
        btnKr.Click += (s, e) => Safe(ToKorean);
        btnUpdTw.Click += (s, e) => Safe(UpdateTw);
        btnUpdKr.Click += (s, e) => Safe(UpdateKr);
        btnPath.Click += (s, e) => Safe(ChoosePath);
        btnCheck.Click += (s, e) => Safe(CheckVoice);
        Shown += (s, e) =>
        {
            moveCtrls = new Control[] { btnTw, btnKr, btnUpdTw, btnUpdKr, progress, status };
            baseTops = new int[moveCtrls.Length];
            for (int i = 0; i < moveCtrls.Length; i++) baseTops[i] = moveCtrls[i].Top;
            baseHeight = ClientSize.Height;
            warnShift = btnTw.Top - lblWarn.Top;
            layoutReady = true;
            Safe(RefreshStatus);
        };

        tray = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = Title + " v" + Version, Visible = true };
        var menu = new ContextMenuStrip();
        menu.Items.Add("開啟", null, (s, e) => ShowWindow());
        menu.Items.Add("設定", null, (s, e) => { ShowWindow(); Safe(OpenSettings); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("結束", null, (s, e) => { reallyExit = true; Close(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => ShowWindow();
        FormClosing += OnClosingToTray;
        Activated += (s, e) => ClickSound.KeepAwake(true);
        Deactivate += (s, e) => { if (!ContainsFocus) ClickSound.KeepAwake(false); };
        VisibleChanged += (s, e) => { if (!Visible) ClickSound.KeepAwake(false); };
        FormClosed += (s, e) => { tray.Visible = false; tray.Dispose(); };

        SetStartup();
        // 上次可能沒正常關（例如遊戲開著就直接關機），語音檔還是韓文。
        // 程式啟動 5 秒後若 LOL 沒在執行，就先換回中文，免得 Riot Client 以為檔案壞掉而重新下載。
        restoreAt = DateTime.Now.AddSeconds(5);
        startupRestore = true;
        timer = new Timer { Interval = 3000 };
        timer.Tick += (s, e) => { try { AutoTick(); } catch { } };
        timer.Start();
    }

    // ---------- 共用 ----------
    void Safe(Action a)
    {
        bool prev = working;
        working = true;
        try { a(); }
        catch (Exception ex) { SetBusy(false); Warn("發生錯誤：" + ex.Message); }
        finally { working = prev; }
    }
    void Info(string t) { MessageBox.Show(this, t, Title, MessageBoxButtons.OK, MessageBoxIcon.Information); }
    void Warn(string t) { MessageBox.Show(this, t, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    void Balloon(string text) { tray.ShowBalloonTip(4000, Title, text, ToolTipIcon.Info); }

    static bool IsLolDir(string d) { return !string.IsNullOrEmpty(d) && Directory.Exists(Path.Combine(d, @"Game\DATA\FINAL")); }

    string LoadLolDir()
    {
        string found = null;
        try
        {
            if (File.Exists(SettingsPath))
                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    if (line.StartsWith("pref=")) preferKr = !line.EndsWith("tw");
                    if (line.StartsWith("startup=")) startupOn = line.EndsWith("1");
                    if (line.StartsWith("sound=")) ClickSound.Enabled = line.EndsWith("1");
                    if (line.StartsWith("lolPath="))
                    {
                        var p = line.Substring("lolPath=".Length).Trim();
                        if (IsLolDir(p)) found = p;
                    }
                }
        }
        catch { }
        if (found != null) return found;
        try
        {
            if (File.Exists(ProductSettings))
            {
                var m = Regex.Match(File.ReadAllText(ProductSettings), "product_install_full_path:\\s*\"([^\"]+)\"");
                if (m.Success)
                {
                    var p = m.Groups[1].Value.Replace('/', '\\');
                    if (IsLolDir(p)) return p;
                }
            }
        }
        catch { }
        return DefaultLolDir;
    }

    void SaveSettings()
    {
        try
        {
            File.WriteAllText(SettingsPath, "lolPath=" + lolDir + "\r\npref=" + (preferKr ? "kr" : "tw") +
                "\r\nstartup=" + (startupOn ? "1" : "0") + "\r\nsound=" + (ClickSound.Enabled ? "1" : "0") + "\r\n");
        }
        catch { }
    }

    string GameVersion()
    {
        try
        {
            var m = Regex.Match(File.ReadAllText(Meta), "\"version\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }
        catch { return null; }
    }
    static string BackupVersion(string dir)
    {
        var f = Path.Combine(dir, "version.txt");
        return File.Exists(f) ? File.ReadAllText(f).Trim() : null;
    }

    List<Pair> GetPairs(string srcBase, string srcLoc, string dstBase, string dstLoc, bool onlyExisting)
    {
        var list = new List<Pair>();
        string suffix = "." + srcLoc + ".wad.client";
        foreach (var sub in SubDirs)
        {
            var sd = Path.Combine(srcBase, sub);
            if (!Directory.Exists(sd)) continue;
            foreach (var f in new DirectoryInfo(sd).GetFiles())
            {
                if (!f.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                var name = f.Name.Substring(0, f.Name.Length - suffix.Length) + "." + dstLoc + ".wad.client";
                var dst = Path.Combine(Path.Combine(dstBase, sub), name);
                if (onlyExisting && !File.Exists(dst)) continue;
                list.Add(new Pair { Src = f.FullName, Dst = dst, Len = f.Length });
            }
        }
        return list;
    }

    // 遊戲裡的中文語音檔是否已被換成韓文
    bool IsKorean()
    {
        // 有些小檔案中韓文大小剛好一樣，所以要過半數的語音檔跟韓文備份一樣才算韓文
        int total = 0, same = 0;
        foreach (var p in GetPairs(Final, "zh_TW", KrDir, "ko_KR", false))
        {
            total++;
            if (File.Exists(p.Dst) && new FileInfo(p.Dst).Length == p.Len) same++;
        }
        return total > 0 && same * 2 > total;
    }
    // 更新中文備份前用的嚴格檢查：只要有任何一個（非極小的）語音檔是韓文就不行
    bool HasAnyKorean()
    {
        foreach (var p in GetPairs(Final, "zh_TW", KrDir, "ko_KR", false))
            if (p.Len > 4096 && File.Exists(p.Dst) && new FileInfo(p.Dst).Length == p.Len) return true;
        return false;
    }
    bool HasChineseFiles() { return GetPairs(Final, "zh_TW", Final, "zh_TW", false).Count > 0; }

    static bool Running(params string[] names)
    {
        foreach (var n in names) if (Process.GetProcessesByName(n).Length > 0) return true;
        return false;
    }

    void SetBusy(bool busy)
    {
        foreach (var b in new FancyButton[] { btnTw, btnKr, btnUpdTw, btnUpdKr, btnPath }) b.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    bool CopyPairs(List<Pair> pairs, string label)
    {
        int fail = 0;
        progress.Maximum = Math.Max(1, pairs.Count);
        progress.Value = 0;
        status.Text = label + "…";
        SetBusy(true);
        foreach (var p in pairs)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(p.Dst));
                File.Copy(p.Src, p.Dst, true);
            }
            catch { fail++; }
            progress.Value++;
            Application.DoEvents();
        }
        progress.Value = 0;
        SetBusy(false);
        return fail == 0;
    }

    // 重新檢查遊戲裡的語音檔，更新「目前語音」
    void UpdateVoiceLabel()
    {
        if (!IsLolDir(lolDir)) { lblVoice.Text = "—"; lblVoice.ForeColor = Grey; return; }
        lblVoice.Text = IsKorean() ? "韓文" : "中文";
        lblVoice.ForeColor = Light;
    }
    void CheckVoice()
    {
        UpdateVoiceLabel();
        status.Text = IsLolDir(lolDir) ? "已檢查（" + DateTime.Now.ToString("HH:mm:ss") + "）：目前是" + lblVoice.Text + "語音" : "找不到 LOL，請先按「變更」選擇安裝路徑";
    }

    void RefreshStatus()
    {
        UpdatePrefButtons();
        lblPath.Text = lolDir;
        pathTip.SetToolTip(lblPath, lolDir);
        UpdateVoiceLabel();
        if (!IsLolDir(lolDir))
        {
            ShowWarn("找不到 LOL，請按「變更」選擇安裝路徑");
            return;
        }
        string gv = GameVersion(), kv = BackupVersion(KrDir), tv = BackupVersion(TwDir);
        bool twOk = gv != null && tv == gv, krOk = gv != null && kv == gv;
        bool needUpdate = gv != null && (!twOk || !krOk);
        if (kv == null && tv == null) ShowWarn("第一次使用：請先按「更新中文」和「更新韓文」");
        else if (needUpdate) ShowWarn("遊戲已改版：請按「更新中文」和「更新韓文」");
        else ShowOk("✓  備份已是最新版本，不需要更新");
        btnUpdTw.Title = twOk ? "更新中文  ✓" : "更新中文";
        btnUpdKr.Title = krOk ? "更新韓文  ✓" : "更新韓文";
        btnUpdTw.Invalidate(); btnUpdKr.Invalidate();
    }
    void UpdatePrefButtons()
    {
        btnKr.Small = !preferKr; btnTw.Small = preferKr;
        btnKr.Invalidate(); btnTw.Invalidate();
    }
    void ShowOk(string t)
    {
        ShowWarn(t);
        lblWarn.Text = t;
        lblWarn.ForeColor = Grey;
        lblWarn.BackColor = Color.FromArgb(234, 234, 234);
    }
    void ShowWarn(string t)
    {
        lblWarn.Text = t == null ? "" : "⚠  " + t;
        lblWarn.ForeColor = Red;
        lblWarn.BackColor = Color.FromArgb(253, 230, 226);
        lblWarn.Visible = t != null;
        if (!layoutReady) return;
        int dy = t == null ? warnShift : 0;
        for (int i = 0; i < moveCtrls.Length; i++) moveCtrls[i].Top = baseTops[i] - dy;
        ClientSize = new Size(ClientSize.Width, baseHeight - dy);
    }

    // ---------- 按鈕 ----------
    void ToKorean()
    {
        preferKr = true; SaveSettings(); UpdatePrefButtons();
        if (!IsLolDir(lolDir)) { Warn("找不到 LOL，請先按「變更」選擇安裝路徑。"); return; }
        if (BackupVersion(KrDir) != GameVersion()) { Warn("已設定為韓文，但要先按「更新韓文」才能切換。"); RefreshStatus(); return; }
        if (!Running("LeagueClientUx") || Running("League of Legends") || IsKorean())
        {
            status.Text = IsKorean() ? "已設定為韓文" : "已設定為韓文，進大廳後會自動切換";
            RefreshStatus();
            return;
        }
        if (CopyPairs(GetPairs(KrDir, "ko_KR", Final, "zh_TW", true), "切換成韓文"))
        { krDone = true; status.Text = "已切換成韓文"; }
        else Warn("部分檔案切換失敗，請再按一次。");
        RefreshStatus();
    }

    void ToChinese()
    {
        preferKr = false; SaveSettings(); UpdatePrefButtons();
        if (!IsLolDir(lolDir)) { Warn("找不到 LOL，請先按「變更」選擇安裝路徑。"); return; }
        if (!IsKorean()) { status.Text = "已設定為中文"; RefreshStatus(); return; }
        if (Running("League of Legends")) { status.Text = "已設定為中文，這場結束關閉遊戲後會恢復中文"; RefreshStatus(); return; }
        if (BackupVersion(TwDir) != GameVersion()) { status.Text = "已設定為中文，重開遊戲就會恢復中文"; RefreshStatus(); return; }
        if (CopyPairs(GetPairs(TwDir, "zh_TW", Final, "zh_TW", true), "切換成中文"))
            status.Text = "已切換成中文";
        else Warn("部分檔案切換失敗，請再按一次。");
        RefreshStatus();
    }

    bool UpdateBackup(string loc, string dir)
    {
        string tmp = dir + "_new";
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        if (!CopyPairs(GetPairs(Final, loc, tmp, loc, false), "更新備份"))
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Warn("更新失敗，請關閉遊戲後再試一次。");
            return false;
        }
        File.WriteAllText(Path.Combine(tmp, "version.txt"), GameVersion() ?? "");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.Move(tmp, dir);
        RefreshStatus();
        status.Text = (BackupVersion(KrDir) == GameVersion() && BackupVersion(TwDir) == GameVersion()) ? "✓ 備份都已更新完成" : "✓ 備份已更新";
        return true;
    }

    // 某語言的英雄語音是否齊全：0 = 完全沒有，1 = 不完整（還在下載），2 = 完整
    int LangState(string loc)
    {
        var dir = Path.Combine(Final, "Champions");
        if (!Directory.Exists(dir)) return 0;
        int bases = 0, have = 0;
        foreach (var f in new DirectoryInfo(dir).GetFiles("*.wad.client"))
        {
            if (f.Name.Split(new char[] { '.' }).Length != 3) continue; // 只看 Ahri.wad.client 這種共用檔
            bases++;
            if (File.Exists(Path.Combine(dir, f.Name.Substring(0, f.Name.Length - ".wad.client".Length) + "." + loc + ".wad.client"))) have++;
        }
        if (have == 0) return 0;
        return have < bases ? 1 : 2;
    }

    const string HowToSwitch = "1. 打開 Riot Client 並登入\n2. 進入英雄聯盟設定\n3. 把遊戲語言改成「{0}」\n4. 等它下載完成（按鈕從「更新」變回「遊玩」）\n5. 回到這裡按「{1}」";

    void UpdateTw()
    {
        if (!IsLolDir(lolDir)) { Warn("找不到 LOL，請先按「變更」選擇安裝路徑。"); return; }
        int st = LangState("zh_TW");
        if (st == 0) { Warn("遊戲裡還沒有中文語音，請照以下步驟：\n\n" + string.Format(HowToSwitch, "中文（台灣）", "更新中文")); return; }
        if (st == 1) { Warn("中文語音還沒下載完成。\n\n請等 Riot Client 下載完成（按鈕變回「遊玩」）後，再按「更新中文」。"); return; }
        if (HasAnyKorean()) { Warn("目前是韓文語音，請先按「中文」再更新。"); return; }
        if (UpdateBackup("zh_TW", TwDir))
            Info(BackupVersion(KrDir) == GameVersion()
                ? "✓ 中文備份已更新。"
                : "✓ 中文備份已更新。\n\n接下來更新韓文：\n\n" + string.Format(HowToSwitch, "韓文", "更新韓文"));
    }

    void UpdateKr()
    {
        if (!IsLolDir(lolDir)) { Warn("找不到 LOL，請先按「變更」選擇安裝路徑。"); return; }
        int st = LangState("ko_KR");
        if (st == 0) { Warn("遊戲裡還沒有韓文語音，請照以下步驟：\n\n" + string.Format(HowToSwitch, "韓文", "更新韓文")); return; }
        if (st == 1) { Warn("韓文語音還沒下載完成。\n\n請等 Riot Client 下載完成（按鈕變回「遊玩」）後，再按「更新韓文」。"); return; }
        if (UpdateBackup("ko_KR", KrDir))
            Info(BackupVersion(TwDir) == GameVersion()
                ? "✓ 韓文備份已更新。\n\n最後一步：進入英雄聯盟設定，把遊戲語言改回「中文（台灣）」，等下載完成就好了。"
                : "✓ 韓文備份已更新。\n\n接下來更新中文：\n\n" + string.Format(HowToSwitch, "中文（台灣）", "更新中文"));
    }

    void ChoosePath()
    {
        using (var dlg = new FolderBrowserDialog())
        {
            dlg.Description = "請選擇 League of Legends 資料夾";
            dlg.ShowNewFolderButton = false;
            if (Directory.Exists(lolDir)) dlg.SelectedPath = lolDir;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string p = dlg.SelectedPath;
            if (!IsLolDir(p) && IsLolDir(Path.Combine(p, "League of Legends"))) p = Path.Combine(p, "League of Legends");
            if (!IsLolDir(p)) { Warn("這個資料夾不是 LOL 的安裝位置。\n請選擇裡面有「Game」資料夾的 League of Legends 資料夾。"); return; }
            lolDir = p;
            SaveSettings();
            RefreshStatus();
        }
    }

    // ---------- 自動 ----------
    void AutoTick()
    {
        if (working) return;
        // 視窗開著時，每次檢查都順便更新「目前語音」
        if (Visible && WindowState != FormWindowState.Minimized) UpdateVoiceLabel();
        if (!IsLolDir(lolDir)) return;
        bool running = Running(LeagueProcs);
        if (running) { wasRunning = true; restoreAt = DateTime.MinValue; startupRestore = false; }
        else if (wasRunning)
        {
            wasRunning = false; krDone = false; uxSince = DateTime.MinValue;
            restoreAt = DateTime.Now.AddSeconds(5);
        }
        if (!running && restoreAt != DateTime.MinValue && DateTime.Now >= restoreAt)
        {
            restoreAt = DateTime.MinValue;
            AutoRun(AutoChinese);
            return;
        }
        bool ux = Running("LeagueClientUx");
        if (!ux) { uxSince = DateTime.MinValue; return; }
        if (!preferKr || krDone || Running("League of Legends")) return;
        if (uxSince == DateTime.MinValue) { uxSince = DateTime.Now; return; }
        if ((DateTime.Now - uxSince).TotalSeconds < 12) return;
        krDone = true;
        AutoRun(AutoKorean);
    }

    void AutoRun(Action a)
    {
        working = true;
        try { a(); } catch { SetBusy(false); }
        finally { working = false; }
    }

    void AutoChinese()
    {
        bool atStartup = startupRestore;
        startupRestore = false;
        if (!IsKorean() || BackupVersion(TwDir) != GameVersion()) { RefreshStatus(); return; }
        if (CopyPairs(GetPairs(TwDir, "zh_TW", Final, "zh_TW", true), "切換成中文"))
        {
            status.Text = "已自動切換成中文";
            Balloon(atStartup ? "✓ 已切換回中文語音" : "✓ 遊戲已關閉，已切換至中文語音");
        }
        else Balloon("部分檔案切換回中文失敗，請打開工具按「中文」");
        RefreshStatus();
    }

    void AutoKorean()
    {
        if (IsKorean()) { RefreshStatus(); return; }
        if (BackupVersion(KrDir) != GameVersion())
        {
            Balloon(BackupVersion(KrDir) == null ? "請先打開工具建立備份" : "遊戲已改版，請打開工具更新備份");
            RefreshStatus();
            return;
        }
        if (CopyPairs(GetPairs(KrDir, "ko_KR", Final, "zh_TW", true), "切換成韓文"))
        {
            status.Text = "已自動切換成韓文";
            Balloon("✓ 已切換至韓文語音");
        }
        else Balloon("部分檔案切換失敗，請打開工具按「韓文」");
        RefreshStatus();
    }

    // ---------- 背景執行 ----------
    void SetStartup()
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (startupOn) k.SetValue("LOL語音切換", "\"" + Application.ExecutablePath + "\" --tray");
                else if (k.GetValue("LOL語音切換") != null) k.DeleteValue("LOL語音切換", false);
            }
        }
        catch { }
    }

    void OpenSettings()
    {
        using (var f = new Form())
        {
            f.AutoScaleDimensions = new SizeF(96F, 96F);
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.Text = "設定";
            f.ClientSize = new Size(300, 290);
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
            f.BackColor = Color.White;
            f.Font = new Font(FontName, 10);
            f.Icon = Icon;

            MakeLabel(f, "預設語音", 20, 16, 260, 22, 10, FontStyle.Bold, Light);
            var rKr = new RadioButton { Text = "韓文", Location = new Point(24, 42), Size = new Size(100, 26), Checked = preferKr, ForeColor = Light, Cursor = Cursors.Hand };
            var rTw = new RadioButton { Text = "中文", Location = new Point(134, 42), Size = new Size(100, 26), Checked = !preferKr, ForeColor = Light, Cursor = Cursors.Hand };
            f.Controls.Add(rKr); f.Controls.Add(rTw);
            MakeLabel(f, "進大廳時自動切換成這個語音", 24, 70, 260, 20, 8.5f, FontStyle.Regular, Grey);

            var line = new Panel { Location = new Point(20, 100), Size = new Size(260, 1), BackColor = GoldDark };
            f.Controls.Add(line);
            var cStart = new CheckBox { Text = "開機時自動開啟", Location = new Point(22, 112), Size = new Size(260, 26), Checked = startupOn, ForeColor = Light, Cursor = Cursors.Hand };
            var cSound = new CheckBox { Text = "按鈕音效", Location = new Point(22, 142), Size = new Size(260, 26), Checked = ClickSound.Enabled, ForeColor = Light, Cursor = Cursors.Hand };
            f.Controls.Add(cStart); f.Controls.Add(cSound);
            MakeLabel(f, "關掉後，要手動打開工具才會自動切換", 24, 170, 260, 36, 8.5f, FontStyle.Regular, Grey);

            var ok = new FancyButton { Location = new Point(20, 212), Size = new Size(260, 38), Accent = Gold, Title = "完成", TitleFont = new Font(FontName, 10, FontStyle.Bold) };
            ok.Click += (s, e) => f.Close();
            f.Controls.Add(ok);
            var ver = MakeLabel(f, "版本 v" + Version, 20, 258, 260, 22, 8.5f, FontStyle.Regular, Grey);
            ver.TextAlign = ContentAlignment.MiddleCenter;

            rKr.CheckedChanged += (s, e) => { if (rKr.Checked) Safe(ToKorean); };
            rTw.CheckedChanged += (s, e) => { if (rTw.Checked) Safe(ToChinese); };
            cStart.CheckedChanged += (s, e) => { startupOn = cStart.Checked; SetStartup(); SaveSettings(); };
            cSound.CheckedChanged += (s, e) => { ClickSound.Enabled = cSound.Checked; ClickSound.KeepAwake(cSound.Checked); SaveSettings(); };
            f.Activated += (s, e) => ClickSound.KeepAwake(true);
            f.ShowDialog(this);
        }
    }

    public void ShowWindow()
    {
        startHidden = false;
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        Safe(RefreshStatus);
    }

    protected override void SetVisibleCore(bool value)
    {
        if (startHidden && value)
        {
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    void OnClosingToTray(object sender, FormClosingEventArgs e)
    {
        if (reallyExit || e.CloseReason == CloseReason.WindowsShutDown) return;
        e.Cancel = true;
        Hide();
    }

    // ---------- 桌面捷徑 ----------
    static void EnsureShortcut()
    {
        try
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "LOL語音切換.lnk");
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            var st = sc.GetType();
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath + ",0" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }
        catch { }
    }

    [STAThread]
    static void Main(string[] args)
    {
        bool created;
        using (var mutex = new System.Threading.Mutex(true, "LOLVoiceSwitch_SingleInstance", out created))
        {
            if (!created)
            {
                try { System.Threading.EventWaitHandle.OpenExisting("LOLVoiceSwitch_Show").Set(); } catch { }
                return;
            }
            var showEvt = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, "LOLVoiceSwitch_Show");
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool hidden = false;
            foreach (var a in args) if (a == "--tray") hidden = true;
            if (!hidden) EnsureShortcut();
            var form = new MainForm(hidden);
            var th = new System.Threading.Thread(() =>
            {
                while (true)
                {
                    showEvt.WaitOne();
                    try { form.BeginInvoke(new Action(form.ShowWindow)); } catch { }
                }
            });
            th.IsBackground = true;
            th.Start();
            Application.Run(form);
        }
    }
}

class GearButton : Control
{
    bool hover, down;
    public GearButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); Update(); ClickSound.Play(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); Update(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : MainForm.BgColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float cx = Width / 2f, cy = Height / 2f;
        float size = Math.Min(Width, Height) * (down ? 0.36f : 0.40f);
        if (hover)
            using (var bg = new SolidBrush(Color.FromArgb(228, 228, 228)))
                g.FillEllipse(bg, cx - size * 1.35f, cy - size * 1.35f, size * 2.7f, size * 2.7f);
        Color c = MainForm.Gold;
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        {
            int teeth = 8;
            for (int i = 0; i < teeth * 2; i++)
            {
                double a0 = Math.PI * 2 * i / (teeth * 2), a1 = Math.PI * 2 * (i + 1) / (teeth * 2);
                float r = (i % 2 == 0) ? size : size * 0.74f;
                path.AddLine((float)(cx + r * Math.Cos(a0)), (float)(cy + r * Math.Sin(a0)), (float)(cx + r * Math.Cos(a1)), (float)(cy + r * Math.Sin(a1)));
            }
            path.CloseFigure();
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }
        float hole = size * 0.36f;
        using (var b = new SolidBrush(hover ? Color.FromArgb(228, 228, 228) : (Parent != null ? Parent.BackColor : MainForm.BgColor)))
            g.FillEllipse(b, cx - hole, cy - hole, hole * 2, hole * 2);
    }
}
