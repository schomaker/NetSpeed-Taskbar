// NetSpeed – zeigt Up-/Download in Mbit/s direkt auf der Windows-11-Taskleiste.
// Kompilieren: csc /target:winexe /out:NetSpeed.exe NetSpeed.cs
using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Drawing.Text;

static class Program
{
    [STAThread]
    static void Main()
    {
        bool created;
        using (var mtx = new System.Threading.Mutex(true, "NetSpeedTaskbar_SingleInstance", out created))
        {
            if (!created) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SpeedForm());
        }
    }
}

class SpeedForm : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppName = "NetSpeedTaskbar";
    const string CfgKey = @"Software\NetSpeedTaskbar";

    readonly Timer timer = new Timer { Interval = 1000 };
    readonly NotifyIcon tray = new NotifyIcon();
    string txtUp = "↑ –", txtDown = "↓ –";
    readonly Font font = new Font("Segoe UI", 9f, FontStyle.Bold);
    Color colUp, colDown;
    long lastRx = -1, lastTx = -1;
    DateTime lastT;
    Point dragStart;
    bool dragging;

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    const uint SWP_NOMOVE = 0x2, SWP_NOSIZE = 0x1, SWP_NOACTIVATE = 0x10;

    public SpeedForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(118, 40);
        BackColor = Color.FromArgb(1, 1, 1);
        TransparencyKey = BackColor; // nur Text sichtbar, Hintergrund durchsichtig

        DoubleBuffered = true;
        ApplyTheme();
        MouseDown += OnDown; MouseMove += OnMove; MouseUp += OnUp;
        SystemEvents.UserPreferenceChanged += (s, e) => { ApplyTheme(); Invalidate(); };

        // Tray-Icon mit Menü
        var menu = new ContextMenuStrip();
        var auto = new ToolStripMenuItem("Mit Windows starten") { Checked = IsAutostart() };
        auto.Click += (s, e) => { SetAutostart(!auto.Checked); auto.Checked = IsAutostart(); };
        menu.Items.Add(auto);
        menu.Items.Add("Position zurücksetzen", null, (s, e) => PlaceDefault());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden", null, (s, e) => Close());
        tray.Icon = LoadIcon(SystemInformation.SmallIconSize);
        Icon = LoadIcon(new Size(32, 32));
        tray.Text = "NetSpeed";
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        ContextMenuStrip = menu;

        timer.Tick += (s, e) => Tick();
        RefreshHardware();
        NetworkChange.NetworkAddressChanged += (s, e) => hwDirty = true;
        timer.Start();
        SystemEvents.DisplaySettingsChanged += (s, e) => EnsureVisible();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80;        // WS_EX_TOOLWINDOW: nicht in Alt+Tab
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE: stiehlt keinen Fokus
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var saved = Registry.CurrentUser.OpenSubKey(CfgKey);
        if (saved != null && saved.GetValue("X") != null)
        {
            Location = new Point((int)saved.GetValue("X"), (int)saved.GetValue("Y"));
            EnsureVisible();
        }
        else PlaceDefault();
        Tick();
    }

    void PlaceDefault()
    {
        // Rechts unten auf der Taskleiste, links neben dem Infobereich
        var scr = Screen.PrimaryScreen;
        int tbH = scr.Bounds.Height - scr.WorkingArea.Height;
        if (tbH <= 0) tbH = 48;
        Location = new Point(scr.Bounds.Right - Width - 330, scr.Bounds.Bottom - tbH + (tbH - Height) / 2);
        SavePos();
    }

    void EnsureVisible()
    {
        if (!Screen.AllScreens.Any(s => s.Bounds.IntersectsWith(Bounds))) PlaceDefault();
    }

    void SavePos()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(CfgKey))
        {
            k.SetValue("X", Location.X, RegistryValueKind.DWord);
            k.SetValue("Y", Location.Y, RegistryValueKind.DWord);
        }
    }

    // Nur echte Netzwerkkarten zählen (WLAN, Ethernet, Mobilfunk). Virtuelle Adapter wie
    // VPN/Tailscale, VMware oder Hyper-V transportieren denselben Verkehr noch einmal
    // und würden ihn doppelt zählen.
    HashSet<string> hwIds;
    volatile bool hwDirty;
    int hwAge;

    void RefreshHardware()
    {
        try
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var q = new ManagementObjectSearcher(@"root\StandardCimv2",
                "SELECT InterfaceGuid FROM MSFT_NetAdapter WHERE HardwareInterface = TRUE"))
                foreach (ManagementObject mo in q.Get())
                    ids.Add(Convert.ToString(mo["InterfaceGuid"]));
            hwIds = ids.Count > 0 ? ids : null;
        }
        catch { hwIds = null; } // Fallback: alle Adapter außer Loopback/Tunnel
        hwDirty = false; hwAge = 0;
    }

    void Tick()
    {
        if (hwDirty || ++hwAge >= 60) RefreshHardware();
        long rx = 0, tx = 0;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            if (hwIds != null && !hwIds.Contains(ni.Id)) continue;
            try
            {
                var st = ni.GetIPStatistics();
                rx += st.BytesReceived; tx += st.BytesSent;
            }
            catch { }
        }
        var now = DateTime.UtcNow;
        if (lastRx >= 0)
        {
            double sec = (now - lastT).TotalSeconds;
            if (sec > 0)
            {
                double down = Math.Max(0, rx - lastRx) * 8 / 1e6 / sec;
                double up = Math.Max(0, tx - lastTx) * 8 / 1e6 / sec;
                txtUp = "↑ " + Fmt(up);
                txtDown = "↓ " + Fmt(down);
                Invalidate();
                tray.Text = "NetSpeed\n↑ " + Fmt(up) + "\n↓ " + Fmt(down);
            }
        }
        lastRx = rx; lastTx = tx; lastT = now;

        // Taskleiste legt sich beim Anklicken nach vorn – Fenster wieder nach oben holen
        if (!dragging) SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    void ApplyTheme()
    {
        bool light = false;
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            if (k != null) light = Convert.ToInt32(k.GetValue("SystemUsesLightTheme", 0)) == 1;
        if (light) { colUp = Color.FromArgb(190, 80, 0); colDown = Color.FromArgb(0, 90, 170); }
        else { colUp = Color.FromArgb(255, 170, 90); colDown = Color.FromArgb(110, 200, 255); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Ohne Kantenglättung, sonst entstehen Farbsäume an der Transparenzfarbe
        e.Graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        var fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using (var bu = new SolidBrush(colUp)) e.Graphics.DrawString(txtUp, font, bu, new RectangleF(0, 1, Width - 2, 19), fmt);
        using (var bd = new SolidBrush(colDown)) e.Graphics.DrawString(txtDown, font, bd, new RectangleF(0, 20, Width - 2, 19), fmt);
    }

    // Eingebettetes NetSpeed.ico in der passenden Größe laden (fällt auf Standard-Symbol zurück)
    static Icon LoadIcon(Size size)
    {
        try
        {
            using (var s = typeof(SpeedForm).Assembly.GetManifestResourceStream("NetSpeed.ico"))
                if (s != null) return new Icon(s, size);
        }
        catch { }
        return SystemIcons.Application;
    }

    static string Fmt(double mbit)
    {
        return (mbit < 10 ? mbit.ToString("0.00") : mbit < 100 ? mbit.ToString("0.0") : mbit.ToString("0")) + " Mbit/s";
    }

    // Verschieben mit linker Maustaste
    void OnDown(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { dragging = true; dragStart = e.Location; } }
    void OnMove(object s, MouseEventArgs e)
    {
        if (!dragging) return;
        Location = new Point(Location.X + e.X - dragStart.X, Location.Y + e.Y - dragStart.Y);
    }
    void OnUp(object s, MouseEventArgs e) { if (dragging) { dragging = false; SavePos(); } }

    static bool IsAutostart()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && k.GetValue(AppName) != null;
    }

    static void SetAutostart(bool on)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
        {
            if (on) k.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
            else k.DeleteValue(AppName, false);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        tray.Visible = false;
        tray.Dispose();
        base.OnFormClosing(e);
    }
}



