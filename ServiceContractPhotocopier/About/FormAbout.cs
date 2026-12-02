using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AutoCount.Authentication;
using AutoCount.Data;
using DevExpress.XtraEditors;
using Newtonsoft.Json.Linq;
using ServiceContractPhotocopier.Data;

namespace ServiceContractPhotocopier.About
{
    /// <summary>
    /// About dialog. Shows the plugin version + the ATPApi service version, and a
    /// [Check for Updates] button that reads the S3 release manifest and launches
    /// ATPApiUpdater.exe (elevated) when a newer API version is available.
    ///
    /// The auto-update targets the ATPApi SERVICE (which the updater can stop/swap/start).
    /// The plugin itself is updated separately through the AutoCount Plug-in Manager.
    /// </summary>
    [AutoCount.PlugIn.MenuItem("About / Check for Updates", MenuOrder = 9000)]
    public partial class FormAbout : XtraForm
    {
        private const string UpdateManifestUrl =
            "https://prisma-atp-updates.s3.ap-southeast-5.amazonaws.com/atp/latest.json";
        private const string DefaultUpdaterPath = @"C:\Program Files\ATPApi\ATPApiUpdater.exe";
        private const string ServiceName = "ATPApi";
        private const string InstallDir  = @"C:\Program Files\ATPApi";

        private string _apiBaseUrl = PumsConfig.DEFAULT_ATP_API_BASE_URL;

        private Label _lblPluginVersion;
        private Label _lblApiVersion;
        private Label _lblApiLocal;
        private LinkLabel _lnkApiLocal;
        private LinkLabel _lnkApiPublic;
        private Button _btnHealth;
        private Label _lblApiPublic;
        private string _apiPublicUrl = PumsConfig.DEFAULT_ATP_API_PUBLIC_URL;
        private Label _lblLatestVersion;
        private Label _lblStatus;
        private Button _btnCheck;
        private Button _btnInstall;

        private JObject _latestManifest;

        // Plug-in update (ScpPluginUpdater): the same S3 release the hourly check installs, on demand.
        private DBSetting _db;
        private Label _lblPluginLatest;
        private Label _lblPluginStatus;
        private Button _btnPluginUpdate;
        private JObject _pluginManifest;

        public FormAbout()
        {
            InitializeComponent();
            BuildUi();
            Load += async (_, __) =>
            {
                PopulateVersions();
                await CheckPluginUpdateAsync();
                await CheckForUpdateAsync();
            };
        }

        public FormAbout(DBSetting db) : this() { ApplyDb(db); }
        public FormAbout(UserSession session) : this() { ApplyDb(session != null ? session.DBSetting : null); }

        /// <summary>
        /// AutoCount opens plug-in menu forms as MDI children of its main window. Because the
        /// data forms open maximized, MDI makes every new child (including this About box) open
        /// maximized too, and merges the parent's "Window" menu into the title bar. The About box
        /// is meant to be a small floating dialog, so detach it from the MDI parent and restore
        /// the fixed-dialog chrome before it paints. Guarded so a failure can never break the menu.
        /// </summary>
        protected override void OnLoad(EventArgs e)
        {
            try
            {
                if (MdiParent != null)
                {
                    MdiParent = null;
                    TopLevel = true;
                    FormBorderStyle = FormBorderStyle.FixedDialog;
                    MaximizeBox = false;
                    MinimizeBox = false;
                    WindowState = FormWindowState.Normal;
                    ClientSize = new Size(520, 631);
                    StartPosition = FormStartPosition.CenterScreen;
                    ShowInTaskbar = false;
                    CenterToScreen();
                }
            }
            catch { /* leave as-is if the host won't allow detaching */ }
            base.OnLoad(e);
        }

        private void ApplyDb(DBSetting db)
        {
            if (db == null) return;
            _db = db;
            try
            {
                string v = PumsConfig.Get(db, PumsConfig.KEY_ATP_API_BASE_URL, PumsConfig.DEFAULT_ATP_API_BASE_URL);
                if (!string.IsNullOrWhiteSpace(v)) _apiBaseUrl = v.TrimEnd('/');
                string pub = PumsConfig.Get(db, PumsConfig.KEY_ATP_API_PUBLIC_URL, PumsConfig.DEFAULT_ATP_API_PUBLIC_URL);
                if (!string.IsNullOrWhiteSpace(pub)) _apiPublicUrl = pub.Trim().TrimEnd('/');
            }
            catch { /* fall back to default */ }
        }

        private void BuildUi()
        {
            Font = new Font("Segoe UI", 9F);

            Label lblTitle = new Label
            {
                Text = "Service Contract Photocopier",
                Font = new Font("Segoe UI Semibold", 16F),
                Location = new Point(20, 18),
                AutoSize = true
            };
            Label lblSubtitle = new Label
            {
                Text = "Service & Contract, Meter Reading and Stock Request\r\nintegration for AutoCount.",
                Location = new Point(20, 52),
                Size = new Size(420, 36),
                ForeColor = Color.DimGray
            };
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            AddSeparator(95);

            AddSection("Plug-in", 105);
            AddFieldLabel("Installed:",        128);
            AddFieldLabel("Latest available:", 151);
            _lblPluginVersion = new Label { Location = new Point(160, 128), AutoSize = true };
            _lblPluginLatest  = new Label { Location = new Point(160, 151), AutoSize = true, ForeColor = Color.DimGray, Text = "checking…" };
            Controls.Add(_lblPluginVersion);
            Controls.Add(_lblPluginLatest);

            _btnCheck = new Button { Text = "Check for Updates", Location = new Point(20, 178), Size = new Size(160, 30) };
            _btnCheck.Click += async (_, __) =>
            {
                _lblLatestVersion.Text = "checking…"; _lblLatestVersion.ForeColor = Color.DimGray;
                _lblPluginLatest.Text = "checking…"; _lblPluginLatest.ForeColor = Color.DimGray;
                RefreshApiStatus();
                await CheckPluginUpdateAsync();
                await CheckForUpdateAsync();
            };
            _btnPluginUpdate = new Button { Text = "Update Plug-in", Location = new Point(190, 178), Size = new Size(160, 30), Enabled = false };
            _btnPluginUpdate.Click += async (_, __) => await UpdatePluginAsync();
            _lblPluginStatus = new Label { Location = new Point(20, 214), Size = new Size(420, 36), ForeColor = Color.DimGray };
            Controls.Add(_btnCheck);
            Controls.Add(_btnPluginUpdate);
            Controls.Add(_lblPluginStatus);

            AddSeparator(255);
            AddSection("ATPApi service", 265);
            AddFieldLabel("Installed:",        288);
            AddFieldLabel("Latest available:", 311);
            _lblApiVersion    = new Label { Location = new Point(160, 288), AutoSize = true };
            _lblLatestVersion = new Label { Location = new Point(160, 311), AutoSize = true, ForeColor = Color.DimGray, Text = "checking…" };
            Controls.Add(_lblApiVersion);
            Controls.Add(_lblLatestVersion);

            // Health: the address each check calls, then what it answered.
            AddFieldLabel("This PC:",  336);
            AddFieldLabel("Internet:", 378);
            _lnkApiLocal  = NewUrlLink(336);
            _lnkApiPublic = NewUrlLink(378);
            _lblApiLocal  = new Label { Location = new Point(160, 354), Size = new Size(345, 18), AutoEllipsis = true, ForeColor = Color.DimGray, Text = "checking…" };
            _lblApiPublic = new Label { Location = new Point(160, 396), Size = new Size(345, 18), AutoEllipsis = true, ForeColor = Color.DimGray, Text = "checking…" };
            Controls.Add(_lblApiLocal);
            Controls.Add(_lblApiPublic);

            _btnHealth = new Button { Text = "Check Health", Location = new Point(20, 424), Size = new Size(160, 30) };
            _btnHealth.Click += (_, __) => RefreshApiStatus();
            _btnInstall = new Button { Text = "Install API Update", Location = new Point(190, 424), Size = new Size(160, 30), Enabled = false };
            _btnInstall.Click += (_, __) => LaunchUpdater();
            _lblStatus = new Label { Location = new Point(20, 460), Size = new Size(420, 36), ForeColor = Color.DimGray };
            Controls.Add(_btnHealth);
            Controls.Add(_btnInstall);
            Controls.Add(_lblStatus);

            AddSeparator(504);
            Label lblCompany = new Label
            {
                Text = "Prisma Technology Solution Sdn Bhd",
                Font = new Font("Segoe UI Semibold", 9.5F),
                Location = new Point(20, 516),
                AutoSize = true
            };
            Label lblContact = new Label
            {
                Text = "For support, contact your Prisma Technology representative.",
                Location = new Point(20, 538),
                Size = new Size(420, 36),
                ForeColor = Color.DimGray
            };
            Controls.Add(lblCompany);
            Controls.Add(lblContact);

            Button btnClose = new Button { Text = "Close", DialogResult = DialogResult.OK, Location = new Point(410, 591), Size = new Size(80, 28) };
            btnClose.Click += (_, __) => Close();
            Controls.Add(btnClose);
            AcceptButton = btnClose;
            CancelButton = btnClose;
        }

        private void AddSeparator(int y)
        {
            Controls.Add(new Panel { Location = new Point(20, y), Size = new Size(420, 1), BackColor = Color.LightGray });
        }

        private void AddSection(string text, int y)
        {
            Controls.Add(new Label { Text = text, Location = new Point(20, y), AutoSize = true, Font = new Font("Segoe UI Semibold", 9.5F) });
        }

        private void AddFieldLabel(string text, int y)
        {
            Controls.Add(new Label { Text = text, Location = new Point(20, y), Size = new Size(140, 18), ForeColor = Color.Gray });
        }

        // ---- version discovery -------------------------------------------------

        /// <summary>Two lights for the ATPApi service: is it running on this PC (the API base URL,
        /// normally http://localhost:5007), and does it answer from the internet (the public URL PUMS
        /// posts its webhooks to). Each says the book it is logged in to.</summary>
        private void RefreshApiStatus()
        {
            string local = _apiBaseUrl;
            string pub = _apiPublicUrl;
            _lnkApiLocal.Text = string.IsNullOrEmpty(local) ? "(not set)" : local;
            _lnkApiPublic.Text = string.IsNullOrEmpty(pub) ? "(not set)" : pub;
            _btnHealth.Enabled = false;
            SetLight(_lblApiLocal, Color.DimGray, "checking…");
            SetLight(_lblApiPublic, Color.DimGray, "checking…");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Color c1; string t1; Color c2; string t2;
                PingApi(local, out c1, out t1);
                PingApi(pub, out c2, out t2);
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        SetLight(_lblApiLocal, c1, t1);
                        SetLight(_lblApiPublic, c2, t2);
                        _btnHealth.Enabled = true;
                    }));
                }
                catch { /* form closed */ }
            });
        }

        private static void PingApi(string baseUrl, out Color color, out string text)
        {
            if (string.IsNullOrEmpty(baseUrl)) { color = Color.DimGray; text = "not set"; return; }
            string at = "  ·  " + DateTime.Now.ToString("HH:mm:ss");
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                using (HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) })
                {
                    HttpResponseMessage resp = http.GetAsync(baseUrl + "/api/ping").Result;
                    if (!resp.IsSuccessStatusCode)
                    { color = Color.Firebrick; text = "● Not healthy - HTTP " + (int)resp.StatusCode + at; return; }
                    JObject j = JObject.Parse(resp.Content.ReadAsStringAsync().Result);
                    bool loggedIn = j["loggedIn"] != null && (bool)j["loggedIn"];
                    string book = (string)j["database"] ?? "";
                    string ms = "  ·  " + sw.ElapsedMilliseconds + " ms" + at;
                    if (loggedIn) { color = Color.ForestGreen; text = "● Healthy  ·  " + book + ms; }
                    else { color = Color.DarkOrange; text = "● Answers, but not logged in to AutoCount" + ms; }
                }
            }
            catch (Exception ex)
            {
                Exception root = ex;
                while (root.InnerException != null) root = root.InnerException;
                color = Color.Firebrick;
                text = "● Not reachable - " + root.Message + at;
            }
        }

        private void SetLight(Label l, Color color, string text)
        {
            l.ForeColor = color;
            l.Text = text;
            _tips.SetToolTip(l, text);
        }

        private readonly ToolTip _tips = new ToolTip();

        /// <summary>The address a health check calls, shown in full; clicking it opens /api/ping in
        /// the browser, so what the light says can be seen first-hand.</summary>
        private LinkLabel NewUrlLink(int y)
        {
            LinkLabel l = new LinkLabel { Location = new Point(160, y), Size = new Size(345, 18), AutoEllipsis = true, Text = "" };
            l.LinkClicked += (_, __) =>
            {
                string u = l.Text;
                if (!u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;
                try { Process.Start(u.TrimEnd('/') + "/api/ping"); } catch { }
            };
            Controls.Add(l);
            return l;
        }

        private void PopulateVersions()
        {
            RefreshApiStatus();
            _lblPluginVersion.Text = GetPluginVersion();
            _lblApiVersion.Text = "querying…";
            _lblApiVersion.ForeColor = Color.DimGray;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string v = FetchApiVersion();
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        _lblApiVersion.Text = string.IsNullOrEmpty(v) ? "unreachable" : v;
                        _lblApiVersion.ForeColor = string.IsNullOrEmpty(v) ? Color.Firebrick : Color.Black;
                    }));
                }
                catch { /* form closed */ }
            });
        }

        private static string GetPluginVersion()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            return v != null ? v.ToString() : "unknown";
        }

        private string FetchApiVersion()
        {
            if (string.IsNullOrEmpty(_apiBaseUrl)) return null;
            try
            {
                using (HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
                {
                    HttpResponseMessage resp = http.GetAsync(_apiBaseUrl + "/api/ping").Result;
                    if (!resp.IsSuccessStatusCode) return null;
                    string body = resp.Content.ReadAsStringAsync().Result;
                    JObject j = JObject.Parse(body);
                    return (string)j["apiVersion"];
                }
            }
            catch { return null; }
        }

        // ---- plug-in update ----------------------------------------------------

        /// <summary>Reads the plug-in release on S3 and compares it with the version running here and
        /// the one installed in the book (another PC may have installed it already).</summary>
        private async Task CheckPluginUpdateAsync()
        {
            _btnPluginUpdate.Enabled = false;
            _pluginManifest = null;
            _lblPluginStatus.Text = "";
            _lblPluginStatus.ForeColor = Color.DimGray;

            JObject m = null;
            string book = "";
            string error = null;
            await Task.Run(() =>
            {
                try
                {
                    m = ServiceContractPhotocopier.Classes.ScpPluginUpdater.ReadManifest();
                    if (_db != null) book = ServiceContractPhotocopier.Classes.ScpPluginUpdater.BookVersion(_db);
                }
                catch (Exception ex) { error = ex.Message; }
            });
            if (IsDisposed) return;
            if (error != null)
            {
                _lblPluginLatest.Text = "unreachable";
                _lblPluginLatest.ForeColor = Color.Firebrick;
                _lblPluginStatus.Text = "Unable to reach the update server: " + error;
                _lblPluginStatus.ForeColor = Color.Firebrick;
                return;
            }
            if (m == null)
            {
                _lblPluginLatest.Text = "none published yet";
                _lblPluginLatest.ForeColor = Color.DimGray;
                _lblPluginStatus.Text = "No plug-in update has been released yet. You're on the latest version.";
                _lblPluginStatus.ForeColor = Color.ForestGreen;
                return;
            }

            string latest = (string)m["version"] ?? "";
            string releaseDate = (string)m["releaseDate"] ?? "";
            long sizeBytes = (long?)m["sizeBytes"] ?? 0;
            _lblPluginLatest.Text = string.Format("v{0}  ·  {1}  ·  {2:F1} MB", latest, releaseDate, sizeBytes / 1024.0 / 1024.0);

            Version vLatest = ServiceContractPhotocopier.Classes.ScpPluginUpdater.ParseVersion(latest);
            Version vRunning = ServiceContractPhotocopier.Classes.ScpPluginUpdater.ParseVersion(GetPluginVersion());
            Version vBook = ServiceContractPhotocopier.Classes.ScpPluginUpdater.ParseVersion(book);
            if (vLatest == null || vRunning == null || vLatest <= vRunning)
            {
                _lblPluginLatest.ForeColor = Color.ForestGreen;
                _lblPluginStatus.Text = "You're running the latest version.";
                _lblPluginStatus.ForeColor = Color.ForestGreen;
                return;
            }
            _lblPluginLatest.ForeColor = Color.DarkOrange;
            if (vBook != null && vBook >= vLatest)
            {
                _lblPluginStatus.Text = "v" + book + " is already installed in this account book. Log out and log in again to use it.";
                _lblPluginStatus.ForeColor = Color.DarkOrange;
                return;
            }
            if (_db == null)
            {
                _lblPluginStatus.Text = "Update available: v" + latest + ".";
                _lblPluginStatus.ForeColor = Color.DarkOrange;
                return;
            }
            _pluginManifest = m;
            _lblPluginStatus.Text = string.Format("Update available: v{0} → v{1}", GetPluginVersion(), latest);
            _lblPluginStatus.ForeColor = Color.DarkOrange;
            _btnPluginUpdate.Text = "Update to v" + latest;
            _btnPluginUpdate.Enabled = true;
        }

        /// <summary>Downloads the release, checks its SHA256 and installs it into the book -- what the
        /// hourly check does, now. Then the same "log out and log in again" message.</summary>
        private async Task UpdatePluginAsync()
        {
            if (_pluginManifest == null || _db == null) return;
            string latest = (string)_pluginManifest["version"] ?? "";
            if (XtraMessageBox.Show(this,
                    "Install plug-in v" + latest + " into this account book now?\r\n\r\n" +
                    "Everyone using this account book gets it at their next log-in.",
                    "Update Plug-in", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            _btnPluginUpdate.Enabled = false;
            _btnCheck.Enabled = false;
            _lblPluginStatus.Text = "Downloading v" + latest + "…";
            _lblPluginStatus.ForeColor = Color.DarkBlue;

            JObject m = _pluginManifest;
            string file = null;
            string error = null;
            await Task.Run(() =>
            {
                try { file = ServiceContractPhotocopier.Classes.ScpPluginUpdater.Download(m, latest); }
                catch (Exception ex) { error = ex.Message; }
            });
            if (IsDisposed) return;
            if (error == null)
            {
                _lblPluginStatus.Text = "Installing v" + latest + "…";
                Refresh();
                try
                {
                    ServiceContractPhotocopier.Classes.ScpPluginUpdater.Install(_db, file);
                    ServiceContractPhotocopier.Classes.ScpPluginUpdater.Log("installed " + latest + " from About");
                }
                catch (Exception ex) { error = ex.Message; }
            }
            _btnCheck.Enabled = true;
            if (error != null)
            {
                _lblPluginStatus.Text = "The update failed: " + error;
                _lblPluginStatus.ForeColor = Color.Firebrick;
                _btnPluginUpdate.Enabled = true;
                return;
            }
            _lblPluginStatus.Text = "v" + latest + " installed. Log out and log in again to use it.";
            _lblPluginStatus.ForeColor = Color.ForestGreen;
            ServiceContractPhotocopier.Classes.ScpPluginUpdater.ShowLogInAgain(this, latest, GetPluginVersion());
        }

        // ---- API update check --------------------------------------------------

        private async Task CheckForUpdateAsync()
        {
            _btnCheck.Enabled = false;
            _btnInstall.Enabled = false;
            _lblStatus.Text = "";
            _lblStatus.ForeColor = Color.DimGray;

            try
            {
                using (HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    string body = await http.GetStringAsync(UpdateManifestUrl);
                    _latestManifest = JObject.Parse(body);
                }
            }
            catch (Exception ex)
            {
                _lblLatestVersion.Text = "unreachable";
                _lblLatestVersion.ForeColor = Color.Firebrick;
                _lblStatus.Text = "Unable to reach update server: " + ex.Message;
                _lblStatus.ForeColor = Color.Firebrick;
                _btnCheck.Enabled = true;
                return;
            }

            string latest = (string)_latestManifest["version"];
            string releaseDate = (string)_latestManifest["releaseDate"];
            long sizeBytes = (long?)_latestManifest["sizeBytes"] ?? 0;

            _lblLatestVersion.Text = string.Format("v{0}  ·  {1}  ·  {2:F1} MB", latest, releaseDate, sizeBytes / 1024.0 / 1024.0);

            string current = _lblApiVersion.Text;
            if (current == "querying…" || current == "unreachable" || string.IsNullOrEmpty(current))
            {
                _lblStatus.Text = "API not reachable — can't compare versions. Start the ATPApi service and try again.";
                _lblStatus.ForeColor = Color.DarkOrange;
                _lblLatestVersion.ForeColor = Color.DimGray;
                _btnCheck.Enabled = true;
                return;
            }

            if (CompareVersions(latest, current) > 0)
            {
                _lblLatestVersion.ForeColor = Color.DarkOrange;
                _lblStatus.Text = string.Format("Update available: v{0} → v{1}", current, latest);
                _lblStatus.ForeColor = Color.DarkOrange;
                _btnInstall.Enabled = true;
                _btnInstall.Text = "Install v" + latest;
            }
            else
            {
                _lblLatestVersion.ForeColor = Color.ForestGreen;
                _lblStatus.Text = "You're running the latest version.";
                _lblStatus.ForeColor = Color.ForestGreen;
            }
            _btnCheck.Enabled = true;
        }

        /// <summary>Strip -suffix, then compare. Returns &gt;0 if a &gt; b.</summary>
        private static int CompareVersions(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(StripSuffix(a), out va)) return 0;
            if (!Version.TryParse(StripSuffix(b), out vb)) return 0;
            return va.CompareTo(vb);
        }

        private static string StripSuffix(string v)
        {
            if (string.IsNullOrEmpty(v)) return "0.0.0";
            int dash = v.IndexOf('-');
            return dash >= 0 ? v.Substring(0, dash) : v;
        }

        // ---- launch updater ----------------------------------------------------

        private void LaunchUpdater()
        {
            if (_latestManifest == null) return;

            if (!File.Exists(DefaultUpdaterPath))
            {
                XtraMessageBox.Show(this,
                    "Updater not found at:\r\n" + DefaultUpdaterPath + "\r\n\r\n" +
                    "This feature requires the ATPApi service to be installed (with ATPApiUpdater.exe " +
                    "in its folder). It's not available in development mode.",
                    "Update unavailable", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string url = (string)_latestManifest["downloadUrl"];
            string sha = (string)_latestManifest["sha256"];
            string ver = (string)_latestManifest["version"];
            string health = _apiBaseUrl + "/api/ping";

            DialogResult confirm = XtraMessageBox.Show(this,
                "Install ATPApi v" + ver + "?\r\n\r\n" +
                "• The ATPApi service will stop during the update (usually < 30 seconds).\r\n" +
                "• Windows will ask for administrator permission (UAC prompt).\r\n" +
                "• On failure the previous version is automatically restored.\r\n\r\n" +
                "Continue?",
                "Confirm update", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (confirm != DialogResult.OK) return;

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = DefaultUpdaterPath,
                    Arguments = string.Format(
                        "--url \"{0}\" --sha256 \"{1}\" --version \"{2}\" --service \"{3}\" --health \"{4}\" --install-dir \"{5}\"",
                        url, sha, ver, ServiceName, health, InstallDir),
                    UseShellExecute = true,   // required for UAC manifest elevation
                    WorkingDirectory = Path.GetDirectoryName(DefaultUpdaterPath) ?? ""
                };
                Process.Start(psi);

                _lblStatus.Text = "Updater launched — watch the UAC prompt. This dialog will close.";
                _lblStatus.ForeColor = Color.DarkBlue;
                _btnInstall.Enabled = false;

                System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 2500 };
                timer.Tick += (_, __) => { timer.Stop(); Close(); };
                timer.Start();
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show(this, "Failed to launch updater: " + ex.Message,
                    "Update error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
