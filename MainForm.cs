using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace CortXWinApp {
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public class BridgeHost {
        private readonly MainForm _form;
        public BridgeHost(MainForm f) { _form = f; }
        public string getDeviceCode() => CryptoVault.GetDeviceCode();
        public void copyDeviceCode() { _form.Invoke(new Action(() => Clipboard.SetText(CryptoVault.GetDeviceCode()))); }
        public string pasteClipboard() { string t = ""; _form.Invoke(new Action(() => { if (Clipboard.ContainsText()) t = Clipboard.GetText(); })); return t; }
        public void openTelegram() { _form.OpenExternal("https://t.me/CortX_Team"); }
        public void openInChrome(string url) { _form.OpenExternal(url); }
        public void openActivation() { _form.Invoke(new Action(() => _form.LoadLockScreen())); }
        public void openTrial() { _form.Invoke(new Action(() => _form.LoadTrialScreen())); }
        public long getRemainingDays() => _form.RemainingDays;
        public void notify(string title, string body) { _form.Invoke(new Action(() => MessageBox.Show(body, title, MessageBoxButtons.OK, MessageBoxIcon.Information))); }
        public string saveBase64File(string filename, string mime, string b64) {
            try {
                string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                Directory.CreateDirectory(dl);
                File.WriteAllBytes(Path.Combine(dl, filename), Convert.FromBase64String(b64));
                return "OK";
            } catch (Exception ex) { return "ERR:" + ex.Message; }
        }
        public string activate(string code) => _form.TryActivate(code);
    }

    public class MainForm : Form {
        [DllImport("user32.dll")]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        private WebView2 _web;
        private Panel _splash;
        private int _failedAttempts = 0;
        private DateTime _lockUntil = DateTime.MinValue;
        public long RemainingDays { get; private set; } = -1;
        private readonly string _licPath;

        public MainForm() {
            string appDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CortXApps");
            Directory.CreateDirectory(appDir);
            _licPath = Path.Combine(appDir, "HTML_إلى_APK_و_exe_خفيف_cx_lic.dat");

            Text = "HTML إلى APK و exe خفيف ";
            Width = 1120; Height = 740;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = ColorTranslator.FromHtml("#0b1120");
            try { using (var ms = new MemoryStream(CryptoVault.ReadEmbedded("app.ico"))) Icon = new Icon(ms); } catch {}
            _web = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(_web);

            if (true) {
                _splash = new Panel { Dock = DockStyle.Fill, BackColor = ColorTranslator.FromHtml("#0b1120") };
                var lbl = new Label {
                    Text = "HTML إلى APK و exe خفيف " + Environment.NewLine + Environment.NewLine + "@CortX_Team",
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 22, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill
                };
                _splash.Controls.Add(lbl);
                Controls.Add(_splash);
                _splash.BringToFront();
            }

            Load += async (_, __) => await InitAsync();
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            if (false) {
                try { SetWindowDisplayAffinity(this.Handle, WDA_EXCLUDEFROMCAPTURE); } catch {}
            }
        }

        private async Task InitAsync() {
            await _web.EnsureCoreWebView2Async();
            _web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            _web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _web.CoreWebView2.AddHostObjectToScript("cxHost", new BridgeHost(this));
            await _web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(
                "window.VaultBridge = window.chrome.webview.hostObjects.sync.cxHost; window.AndroidBridge = window.VaultBridge;");

            if (false) {
                if (File.Exists(_licPath)) {
                    try {
                        long rem;
                        string html = CryptoVault.VerifyAndDecryptPaid(File.ReadAllText(_licPath), out rem);
                        RemainingDays = rem;
                        _web.NavigateToString(html);
                    } catch {
                        LoadLockScreen();
                    }
                } else if (false) {
                    LoadTrialScreen();
                } else {
                    LoadLockScreen();
                }
            } else {
                _web.NavigateToString(CryptoVault.DecryptBundled("app.enc"));
            }

            if (_splash != null) {
                await Task.Delay(2000);
                Controls.Remove(_splash);
                _splash.Dispose();
                _splash = null;
            }
        }

        public void LoadLockScreen() { _web.NavigateToString(CryptoVault.DecryptBundled("lk.dat")); }
        public void LoadTrialScreen() { _web.NavigateToString(CryptoVault.DecryptBundled("tr.dat")); }
        public void OpenExternal(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch {} }

        public string TryActivate(string code) {
            if (DateTime.Now < _lockUntil) return "ERR:محاولات كثيرة خاطئة — انتظر 30 ثانية.";
            try {
                long rem;
                string html = CryptoVault.VerifyAndDecryptPaid(code, out rem);
                _failedAttempts = 0;
                RemainingDays = rem;
                File.WriteAllText(_licPath, code.Trim());
                Invoke(new Action(() => _web.NavigateToString(html)));
                return "OK";
            } catch (Exception ex) {
                _failedAttempts++;
                if (_failedAttempts >= 5) { _lockUntil = DateTime.Now.AddSeconds(30); _failedAttempts = 0; }
                return "ERR:" + ex.Message;
            }
        }
    }
}
