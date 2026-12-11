using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WinLock
{
    internal static class NativeMethods
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool LockWorkStation();

        [DllImport("powrprof.dll", SetLastError = true)]
        public static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }

    internal static class AppPaths
    {
        public static string AppRoot { get; private set; }
        public static string ConfigPath { get { return Path.Combine(AppRoot, "config.json"); } }
        public static string ThemesDir { get { return Path.Combine(AppRoot, "themes"); } }
        public static string UiDir { get { return Path.Combine(AppRoot, "ui"); } }
        public static string WebView2DataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WinLock",
                    "WebView2");
            }
        }

        public static void Resolve()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            // Case 1: Installed or dist folder has ui/ and themes/ right next to WinLock.exe
            if (Directory.Exists(Path.Combine(exeDir, "ui")) && Directory.Exists(Path.Combine(exeDir, "themes")))
            {
                AppRoot = exeDir.TrimEnd('\\');
                return;
            }
            // Case 2: Running from dist/ inside repo root
            DirectoryInfo parent = Directory.GetParent(exeDir.TrimEnd('\\'));
            if (parent != null &&
                Directory.Exists(Path.Combine(parent.FullName, "ui")) &&
                Directory.Exists(Path.Combine(parent.FullName, "themes")))
            {
                AppRoot = parent.FullName;
                return;
            }
            // Case 3: .scr copied to System32/SysWOW64 — check pointer file in LocalAppData
            string ptrFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinLock",
                "install_path.txt");
            if (File.Exists(ptrFile))
            {
                string saved = File.ReadAllText(ptrFile, Encoding.UTF8).Trim();
                if (Directory.Exists(Path.Combine(saved, "ui")))
                {
                    AppRoot = saved;
                    return;
                }
            }
            AppRoot = exeDir.TrimEnd('\\');
        }
    }

    internal static class ConfigStore
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        public static Dictionary<string, object> LoadConfig()
        {
            Dictionary<string, object> defaults = new Dictionary<string, object>
            {
                { "activeTheme", "overgrown-window" },
                { "visualOnly", false },
                { "clock24h", true },
                { "showSeconds", false },
                { "showSystemStatus", true },
                { "showMedia", true },
                { "enableParticles", true },
                { "enableParallax", true },
                { "username", "" },
                { "hotkey", "Ctrl+Alt+L" },
                { "multiMonitorDim", true },
                { "language", "es" }
            };

            try
            {
                if (File.Exists(AppPaths.ConfigPath))
                {
                    string raw = File.ReadAllText(AppPaths.ConfigPath, Encoding.UTF8);
                    Dictionary<string, object> parsed = Json.Deserialize<Dictionary<string, object>>(raw);
                    if (parsed != null)
                    {
                        foreach (KeyValuePair<string, object> kv in parsed)
                        {
                            defaults[kv.Key] = kv.Value;
                        }
                    }
                }
            }
            catch { }

            return defaults;
        }

        public static void SaveConfig(Dictionary<string, object> cfg)
        {
            try
            {
                string raw = PrettyJson(Json.Serialize(cfg));
                File.WriteAllText(AppPaths.ConfigPath, raw, new UTF8Encoding(false));
            }
            catch { }
        }

        public static List<Dictionary<string, object>> LoadThemes()
        {
            List<Dictionary<string, object>> themes = new List<Dictionary<string, object>>();
            if (!Directory.Exists(AppPaths.ThemesDir)) return themes;

            string[] dirs = Directory.GetDirectories(AppPaths.ThemesDir);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);

            foreach (string dir in dirs)
            {
                string manifest = Path.Combine(dir, "theme.json");
                if (!File.Exists(manifest)) continue;
                try
                {
                    string raw = File.ReadAllText(manifest, Encoding.UTF8);
                    Dictionary<string, object> obj = Json.Deserialize<Dictionary<string, object>>(raw);
                    if (obj != null)
                    {
                        if (!obj.ContainsKey("id"))
                        {
                            obj["id"] = Path.GetFileName(dir);
                        }
                        themes.Add(obj);
                    }
                }
                catch { }
            }

            return themes;
        }

        public static Dictionary<string, object> GetSystemStatus()
        {
            PowerStatus ps = SystemInformation.PowerStatus;
            int batteryPct = -1;
            bool charging = false;
            if (ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery &&
                ps.BatteryChargeStatus != BatteryChargeStatus.Unknown &&
                ps.BatteryLifePercent >= 0f && ps.BatteryLifePercent <= 1f)
            {
                batteryPct = (int)Math.Round(ps.BatteryLifePercent * 100f);
                charging = ps.PowerLineStatus == PowerLineStatus.Online;
            }

            bool netOnline = false;
            string netName = "";
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    netOnline = true;
                    netName = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet";
                    break;
                }
            }
            catch
            {
                netOnline = NetworkInterface.GetIsNetworkAvailable();
            }

            return new Dictionary<string, object>
            {
                { "username", Environment.UserName },
                { "batteryPercent", batteryPct },
                { "batteryCharging", charging },
                { "networkOnline", netOnline },
                { "networkName", netName },
                { "mediaTitle", DetectMediaTitle() }
            };
        }

        private static string DetectMediaTitle()
        {
            try
            {
                string[] playerNames = { "Spotify", "vlc", "foobar2000", "MusicBee", "AIMP", "TIDAL" };
                foreach (string name in playerNames)
                {
                    Process[] procs = Process.GetProcessesByName(name);
                    foreach (Process p in procs)
                    {
                        try
                        {
                            string title = p.MainWindowTitle;
                            if (string.IsNullOrWhiteSpace(title)) continue;
                            if (name.Equals("Spotify", StringComparison.OrdinalIgnoreCase) &&
                                (title.Equals("Spotify", StringComparison.OrdinalIgnoreCase) ||
                                 title.Equals("Spotify Free", StringComparison.OrdinalIgnoreCase) ||
                                 title.Equals("Spotify Premium", StringComparison.OrdinalIgnoreCase)))
                            {
                                continue;
                            }
                            if (title.EndsWith(" - VLC media player", StringComparison.OrdinalIgnoreCase))
                            {
                                title = title.Substring(0, title.Length - " - VLC media player".Length);
                            }
                            return title.Trim();
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
            }
            catch { }
            return "";
        }

        public static string Serialize(object obj)
        {
            return Json.Serialize(obj);
        }

        public static Dictionary<string, object> Deserialize(string json)
        {
            return Json.Deserialize<Dictionary<string, object>>(json);
        }

        private static string PrettyJson(string compact)
        {
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;

            for (int i = 0; i < compact.Length; i++)
            {
                char c = compact[i];
                if (escaped)
                {
                    sb.Append(c);
                    escaped = false;
                    continue;
                }
                if (c == '\\' && inQuotes)
                {
                    sb.Append(c);
                    escaped = true;
                    continue;
                }
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    sb.Append(c);
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(c);
                    continue;
                }

                if (c == '{' || c == '[')
                {
                    sb.Append(c);
                    sb.Append(Environment.NewLine);
                    indent++;
                    sb.Append(new string(' ', indent * 2));
                }
                else if (c == '}' || c == ']')
                {
                    sb.Append(Environment.NewLine);
                    indent = Math.Max(0, indent - 1);
                    sb.Append(new string(' ', indent * 2));
                    sb.Append(c);
                }
                else if (c == ',')
                {
                    sb.Append(c);
                    sb.Append(Environment.NewLine);
                    sb.Append(new string(' ', indent * 2));
                }
                else if (c == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(c))
                {
                    sb.Append(c);
                }
            }
            sb.Append(Environment.NewLine);
            return sb.ToString();
        }
    }

    internal sealed class LockScreenForm : Form
    {
        private WebView2 _webView;
        private Timer _statusTimer;
        private readonly List<Form> _dimForms = new List<Form>();
        private readonly Dictionary<string, object> _config;
        private bool _closing;

        public LockScreenForm()
        {
            _config = ConfigStore.LoadConfig();

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(7, 9, 12);
            KeyPreview = true;

            _webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(7, 9, 12)
            };
            Controls.Add(_webView);

            Load += OnFormLoad;
            FormClosed += OnFormClosed;
        }

        private async void OnFormLoad(object sender, EventArgs e)
        {
            SpawnSecondaryDimForms();

            try
            {
                Directory.CreateDirectory(AppPaths.WebView2DataDir);
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, AppPaths.WebView2DataDir);
                await _webView.EnsureCoreWebView2Async(env);

                CoreWebView2 core = _webView.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;

                core.SetVirtualHostNameToFolderMapping(
                    "winlock.local",
                    AppPaths.AppRoot,
                    CoreWebView2HostResourceAccessKind.Allow);

                core.WebMessageReceived += OnWebMessageReceived;
                core.Navigate("https://winlock.local/ui/index.html");

                _statusTimer = new Timer { Interval = 3000 };
                _statusTimer.Tick += delegate { PushSystemStatus(); };
                _statusTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "No se pudo inicializar WebView2:\n" + ex.Message,
                    "WinLock",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Close();
            }
        }

        private void SpawnSecondaryDimForms()
        {
            bool dim = true;
            if (_config.ContainsKey("multiMonitorDim") && _config["multiMonitorDim"] is bool)
            {
                dim = (bool)_config["multiMonitorDim"];
            }
            if (!dim) return;

            foreach (Screen scr in Screen.AllScreens)
            {
                if (scr.Primary) continue;
                Form f = new Form
                {
                    FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual,
                    Bounds = scr.Bounds,
                    TopMost = true,
                    ShowInTaskbar = false,
                    BackColor = Color.FromArgb(7, 9, 12)
                };
                f.Click += delegate { SafeClose(); };
                f.KeyDown += delegate(object s, KeyEventArgs ke)
                {
                    if (ke.KeyCode == Keys.Escape || ke.KeyCode == Keys.Enter) SafeClose();
                };
                f.Show();
                _dimForms.Add(f);
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.TryGetWebMessageAsString();
                Dictionary<string, object> msg = ConfigStore.Deserialize(raw);
                if (msg == null || !msg.ContainsKey("type")) return;

                string type = Convert.ToString(msg["type"]);
                if (type == "ready")
                {
                    PushInitPayload();
                }
                else if (type == "dismiss")
                {
                    SafeClose();
                }
                else if (type == "saveConfig" && msg.ContainsKey("config"))
                {
                    Dictionary<string, object> incoming = msg["config"] as Dictionary<string, object>;
                    if (incoming != null)
                    {
                        Dictionary<string, object> current = ConfigStore.LoadConfig();
                        foreach (KeyValuePair<string, object> kv in incoming)
                        {
                            current[kv.Key] = kv.Value;
                        }
                        ConfigStore.SaveConfig(current);
                    }
                }
                else if (type == "openConfig")
                {
                    SafeClose();
                    OpenConfigEditor();
                }
                else if (type == "power" && msg.ContainsKey("action"))
                {
                    ExecutePowerAction(Convert.ToString(msg["action"]));
                }
            }
            catch { }
        }

        private void PushInitPayload()
        {
            if (_webView == null || _webView.CoreWebView2 == null) return;
            Dictionary<string, object> payload = new Dictionary<string, object>
            {
                { "type", "init" },
                { "config", ConfigStore.LoadConfig() },
                { "themes", ConfigStore.LoadThemes() },
                { "system", ConfigStore.GetSystemStatus() }
            };
            _webView.CoreWebView2.PostWebMessageAsJson(ConfigStore.Serialize(payload));
        }

        private void PushSystemStatus()
        {
            if (_closing || _webView == null || _webView.CoreWebView2 == null) return;
            Dictionary<string, object> payload = new Dictionary<string, object>
            {
                { "type", "systemStatus" },
                { "system", ConfigStore.GetSystemStatus() }
            };
            _webView.CoreWebView2.PostWebMessageAsJson(ConfigStore.Serialize(payload));
        }

        private void ExecutePowerAction(string action)
        {
            if (action == "lock")
            {
                SafeClose();
                NativeMethods.LockWorkStation();
            }
            else if (action == "sleep")
            {
                SafeClose();
                NativeMethods.SetSuspendState(false, true, false);
            }
            else if (action == "restart")
            {
                SafeClose();
                Process.Start(new ProcessStartInfo("shutdown", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
            }
            else if (action == "shutdown")
            {
                SafeClose();
                Process.Start(new ProcessStartInfo("shutdown", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
            }
        }

        public static void OpenConfigEditor()
        {
            try
            {
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + AppPaths.ConfigPath + "\"")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void SafeClose()
        {
            if (_closing) return;
            _closing = true;
            Close();
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            if (_statusTimer != null)
            {
                _statusTimer.Stop();
                _statusTimer.Dispose();
                _statusTimer = null;
            }
            foreach (Form f in _dimForms)
            {
                try { f.Close(); f.Dispose(); } catch { }
            }
            _dimForms.Clear();
        }
    }

    internal sealed class PreviewForm : Form
    {
        public PreviewForm(IntPtr previewParentHandle)
        {
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(12, 16, 22);
            NativeMethods.SetParent(Handle, previewParentHandle);
            NativeMethods.SetWindowLong(Handle, -16, new IntPtr(NativeMethods.GetWindowLong(Handle, -16) | 0x40000000));

            NativeMethods.RECT rc;
            NativeMethods.GetClientRect(previewParentHandle, out rc);
            Size = new Size(rc.Right - rc.Left, rc.Bottom - rc.Top);
            Location = Point.Empty;

            Label lbl = new Label
            {
                Text = "WinLock\n" + DateTime.Now.ToString("HH:mm"),
                ForeColor = Color.FromArgb(236, 232, 222),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill
            };
            Controls.Add(lbl);
        }
    }

    internal sealed class TrayDaemonForm : Form
    {
        private const int HOTKEY_ID = 0x574C;
        private NotifyIcon _trayIcon;
        private LockScreenForm _activeOverlay;

        public TrayDaemonForm()
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            Opacity = 0;

            SetupTray();
            RegisterConfiguredHotkey();
        }

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(false);
        }

        private void SetupTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem showItem = new ToolStripMenuItem("Mostrar WinLock (Ctrl+Alt+L)");
            showItem.Click += delegate { ShowOverlay(); };
            menu.Items.Add(showItem);

            ToolStripMenuItem themesMenu = new ToolStripMenuItem("Cambiar tema");
            themesMenu.DropDownOpening += delegate
            {
                themesMenu.DropDownItems.Clear();
                Dictionary<string, object> cfg = ConfigStore.LoadConfig();
                string active = cfg.ContainsKey("activeTheme") ? Convert.ToString(cfg["activeTheme"]) : "";
                foreach (Dictionary<string, object> th in ConfigStore.LoadThemes())
                {
                    string id = Convert.ToString(th["id"]);
                    string name = th.ContainsKey("name") ? Convert.ToString(th["name"]) : id;
                    ToolStripMenuItem item = new ToolStripMenuItem(name) { Checked = (id == active) };
                    item.Click += delegate
                    {
                        Dictionary<string, object> c = ConfigStore.LoadConfig();
                        c["activeTheme"] = id;
                        ConfigStore.SaveConfig(c);
                    };
                    themesMenu.DropDownItems.Add(item);
                }
            };
            menu.Items.Add(themesMenu);

            ToolStripMenuItem visualItem = new ToolStripMenuItem("Modo solo visual");
            menu.Opening += delegate
            {
                Dictionary<string, object> c = ConfigStore.LoadConfig();
                visualItem.Checked = c.ContainsKey("visualOnly") && (c["visualOnly"] is bool) && (bool)c["visualOnly"];
            };
            visualItem.Click += delegate
            {
                Dictionary<string, object> c = ConfigStore.LoadConfig();
                bool current = c.ContainsKey("visualOnly") && (c["visualOnly"] is bool) && (bool)c["visualOnly"];
                c["visualOnly"] = !current;
                ConfigStore.SaveConfig(c);
            };
            menu.Items.Add(visualItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem cfgItem = new ToolStripMenuItem("Editar config.json");
            cfgItem.Click += delegate { LockScreenForm.OpenConfigEditor(); };
            menu.Items.Add(cfgItem);

            ToolStripMenuItem themesDirItem = new ToolStripMenuItem("Abrir carpeta de temas");
            themesDirItem.Click += delegate
            {
                try { Process.Start("explorer.exe", "\"" + AppPaths.ThemesDir + "\""); } catch { }
            };
            menu.Items.Add(themesDirItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Salir");
            exitItem.Click += delegate { Close(); };
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Shield,
                Text = "WinLock — Atajo activo",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += delegate { ShowOverlay(); };
        }

        private void RegisterConfiguredHotkey()
        {
            Dictionary<string, object> cfg = ConfigStore.LoadConfig();
            string hk = cfg.ContainsKey("hotkey") ? Convert.ToString(cfg["hotkey"]) : "Ctrl+Alt+L";
            uint mods = NativeMethods.MOD_NOREPEAT;
            uint vk = (uint)Keys.L;

            string[] parts = hk.Split('+');
            foreach (string rawPart in parts)
            {
                string part = rawPart.Trim();
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                    mods |= NativeMethods.MOD_CONTROL;
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                    mods |= NativeMethods.MOD_ALT;
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                    mods |= NativeMethods.MOD_SHIFT;
                else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase))
                    mods |= NativeMethods.MOD_WIN;
                else
                {
                    Keys parsed;
                    if (Enum.TryParse(part, true, out parsed))
                    {
                        vk = (uint)parsed;
                    }
                }
            }

            NativeMethods.RegisterHotKey(Handle, HOTKEY_ID, mods, vk);
        }

        private void ShowOverlay()
        {
            if (_activeOverlay != null && !_activeOverlay.IsDisposed)
            {
                _activeOverlay.Activate();
                return;
            }
            _activeOverlay = new LockScreenForm();
            _activeOverlay.FormClosed += delegate { _activeOverlay = null; };
            _activeOverlay.Show();
            _activeOverlay.Activate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                ShowOverlay();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID);
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            base.OnFormClosed(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            NativeMethods.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppPaths.Resolve();

            if (args.Length > 0)
            {
                string first = args[0].Trim().ToLowerInvariant();

                // Windows Screensaver config mode (/c or /c:hwnd)
                if (first.StartsWith("/c") || first == "--config")
                {
                    LockScreenForm.OpenConfigEditor();
                    return;
                }

                // Windows Screensaver preview box (/p <hwnd>)
                if (first.StartsWith("/p"))
                {
                    string handleStr = args.Length > 1 ? args[1] : (first.Length > 3 ? first.Substring(3) : "");
                    long hVal;
                    if (long.TryParse(handleStr, out hVal) && hVal != 0)
                    {
                        Application.Run(new PreviewForm(new IntPtr(hVal)));
                    }
                    return;
                }

                // Background tray & global hotkey daemon
                if (first == "--tray" || first == "/tray")
                {
                    Application.Run(new TrayDaemonForm());
                    return;
                }
            }

            // Default or /s: Launch fullscreen lock screen overlay
            Application.Run(new LockScreenForm());
        }
    }
}
