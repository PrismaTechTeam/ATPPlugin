using System;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using AutoCount.Data;
using DevExpress.XtraEditors;
using Newtonsoft.Json.Linq;
using ServiceContractPhotocopier.Data;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>
    /// Plugin auto-update from S3.
    ///
    /// Shortly after the account book opens, and then every hour, it reads
    /// atp/plugin/latest.json from the prisma-atp-updates bucket ({version, downloadUrl, sha256,
    /// sizeBytes}). When that version is newer than the one this PC is running AND newer than the
    /// one registered in the book (dbo.PlugIn.Version), it downloads the .app, checks its SHA256
    /// and installs it into the book with PlugInManager.InstallPackage -- the same call the
    /// Plug-in Manager's Install button makes. AutoCount loads plugins from the book at login, so
    /// the new version takes effect at the next log-in; the user is told to log out and in again.
    ///
    /// Several PCs share one book: the first PC to see the new version installs it, the others
    /// find the book already on it and only show the log-out message.
    ///
    /// Runs only inside the real Accounting.exe -- never in ATPShadowMain, whose dev build would
    /// otherwise be replaced by the S3 release -- unless ATP_PLUGIN_UPDATE_TEST=1 is set.
    /// Turned off per book with PumsConfig PLUGIN_AUTO_UPDATE = N.
    ///
    /// Test switches (environment variables, dev only):
    ///   ATP_PLUGIN_UPDATE_TEST=1        run outside Accounting.exe, first check after 5 s
    ///   ATP_PLUGIN_UPDATE_MANIFEST=url  read the manifest from here instead of S3 (http/https/file path)
    ///   ATP_PLUGIN_UPDATE_FORCE=1       install even when the version is not newer
    /// </summary>
    internal static class ScpPluginUpdater
    {
        public const string DEFAULT_MANIFEST_URL =
            "https://prisma-atp-updates.s3.ap-southeast-5.amazonaws.com/atp/plugin/latest.json";
        private const string PLUGIN_GUID = "6A996121-169E-4D35-AEED-58CFBB1386B7";
        private const int FIRST_CHECK_MS = 30000;
        private const int CHECK_EVERY_MS = 60 * 60 * 1000;

        private static System.Threading.Timer _timer;
        private static SynchronizationContext _ui;
        private static DBSetting _db;
        private static string _running = "";
        private static string _notified = "";
        private static int _busy;

        public static void Start(DBSetting db, string runningVersion)
        {
            if (db == null) return;
            bool test = Env("ATP_PLUGIN_UPDATE_TEST") == "1";
            if (!test && !IsAccountingExe()) { Log("skipped: not Accounting.exe"); return; }
            try
            {
                if (string.Equals(PumsConfig.Get(db, PumsConfig.KEY_PLUGIN_AUTO_UPDATE, "Y"), "N",
                    StringComparison.OrdinalIgnoreCase))
                { Log("skipped: PLUGIN_AUTO_UPDATE = N"); return; }
            }
            catch { }

            _db = db;
            _running = runningVersion ?? "";
            _ui = SynchronizationContext.Current;
            if (_ui == null) _ui = new WindowsFormsSynchronizationContext();
            Stop();
            _timer = new System.Threading.Timer(Tick, null, test ? 5000 : FIRST_CHECK_MS, CHECK_EVERY_MS);
            Log("started, running " + _running);
        }

        public static void Stop()
        {
            System.Threading.Timer t = _timer;
            _timer = null;
            if (t != null) { try { t.Dispose(); } catch { } }
        }

        private static void Tick(object state)
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            try { Check(); }
            catch (Exception ex) { Log("check failed: " + ex.Message); }
            finally { Interlocked.Exchange(ref _busy, 0); }
        }

        private static void Check()
        {
            bool force = Env("ATP_PLUGIN_UPDATE_FORCE") == "1";
            Version running = ParseVersion(_running);

            JObject m = ReadManifest();
            if (m == null) { Log("no release published yet"); return; }
            string latestText = (string)m["version"] ?? "";
            Version latest = ParseVersion(latestText);
            if (latest == null) { Log("manifest has no version"); return; }

            Version inBook = ParseVersion(BookVersion(_db));
            bool newer = running != null && latest > running && (inBook == null || latest > inBook);
            if (newer || (force && _notified.Length == 0))
            {
                string file = Download(m, latestText);
                // Another PC may have installed it while this one downloaded.
                Version again = ParseVersion(BookVersion(_db));
                if (force || again == null || latest > again)
                {
                    Exception err = null;
                    _ui.Send(delegate
                    {
                        try { Install(_db, file); }
                        catch (Exception ex) { err = ex; }
                    }, null);
                    if (err != null) { Log("install failed: " + err); return; }
                    Log("installed " + latestText + " from " + file);
                }
                if (force) { Notify(latestText); return; }
            }

            // Tell this PC when the book is on a newer version than the one it runs -- installed
            // just now here, or earlier from another PC.
            Version bookNow = ParseVersion(BookVersion(_db));
            if (bookNow != null && running != null && bookNow > running)
                Notify(bookNow.ToString());
        }

        private static void Notify(string newVersion)
        {
            if (_notified == newVersion) return;
            _notified = newVersion;
            string running = _running;
            _ui.Post(delegate
            {
                IWin32Window owner = null;
                try { if (Application.OpenForms.Count > 0) owner = Application.OpenForms[0]; } catch { }
                ShowLogInAgain(owner, newVersion, running);
            }, null);
        }

        // ---- used by the timer and by About > Update plug-in ----

        /// <summary>latest.json from S3 (or ATP_PLUGIN_UPDATE_MANIFEST). Null when no release has been
        /// published yet: S3 answers 403 (not 404) for a missing object in a bucket that does not
        /// allow listing.</summary>
        public static JObject ReadManifest()
        {
            string manifestUrl = Env("ATP_PLUGIN_UPDATE_MANIFEST");
            if (manifestUrl.Length == 0) manifestUrl = DEFAULT_MANIFEST_URL;
            try { return JObject.Parse(ReadText(manifestUrl)); }
            catch (WebException ex)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                if (r != null && (r.StatusCode == HttpStatusCode.Forbidden || r.StatusCode == HttpStatusCode.NotFound))
                    return null;
                throw;
            }
        }

        /// <summary>Installs the .app into the book, as the Plug-in Manager's Install button does.
        /// Call it on the UI thread.</summary>
        public static void Install(DBSetting db, string appFile)
        {
            AutoCount.PlugIn.PlugInManager.InstallPackage(db, appFile, true);
        }

        /// <summary>The "log out and log in again" message. Remembered per version, so after a manual
        /// update from About the hourly check stays quiet about the same version.</summary>
        public static void ShowLogInAgain(IWin32Window owner, string newVersion, string running)
        {
            _notified = newVersion;
            {
                XtraMessageBox.Show(owner,
                    "The Service Contract Photocopier plug-in has just been updated to version " + newVersion + ".\r\n\r\n" +
                    "Please log out and log in again (or close and reopen AutoCount) to start using the new version.\r\n\r\n" +
                    "Until then you are still working on version " + running + ".",
                    "Plug-in updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        /// <summary>The version registered in the account book -- what every PC loads at its next log-in.</summary>
        public static string BookVersion(DBSetting db)
        {
            DataTable t = db.GetDataTable(
                "SELECT TOP 1 Version FROM dbo.PlugIn WHERE Guid = '" + PLUGIN_GUID + "'", false);
            return t.Rows.Count == 0 || t.Rows[0][0] == DBNull.Value ? "" : t.Rows[0][0].ToString();
        }

        /// <summary>Downloads the manifest's .app (a good copy already there is reused) and checks
        /// its SHA256. Returns the local file.</summary>
        public static string Download(JObject m, string version)
        {
            string url = (string)m["downloadUrl"] ?? "";
            string sha = ((string)m["sha256"] ?? "").Trim().ToLowerInvariant();
            if (url.Length == 0) throw new Exception("manifest has no downloadUrl");
            if (sha.Length == 0) throw new Exception("manifest has no sha256");

            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ATP", "PluginUpdate");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "ServiceContractPhotocopier-" + version + ".app");
            string part = file + ".part";

            if (!(File.Exists(file) && Sha256(file) == sha))
            {
                if (File.Exists(part)) File.Delete(part);
                if (IsHttp(url))
                {
                    EnableTls12();
                    using (WebClient wc = new WebClient()) wc.DownloadFile(url, part);
                }
                else File.Copy(url, part, true);

                string got = Sha256(part);
                if (got != sha)
                {
                    File.Delete(part);
                    throw new Exception("downloaded file failed the SHA256 check (" + got + ")");
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(part, file);
            }
            return file;
        }

        private static string ReadText(string url)
        {
            if (!IsHttp(url)) return File.ReadAllText(url);
            EnableTls12();
            using (WebClient wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                wc.Encoding = System.Text.Encoding.UTF8;
                return wc.DownloadString(url);
            }
        }

        private static bool IsHttp(string url)
        {
            return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                   url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        }

        private static void EnableTls12()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        }

        private static string Sha256(string path)
        {
            using (SHA256 h = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        public static Version ParseVersion(string s)
        {
            Version v;
            return Version.TryParse((s ?? "").Trim(), out v) ? v : null;
        }

        private static bool IsAccountingExe()
        {
            try { return string.Equals(Process.GetCurrentProcess().ProcessName, "Accounting", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static string Env(string name)
        {
            return (Environment.GetEnvironmentVariable(name) ?? "").Trim();
        }

        internal static void Log(string msg)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ATP", "PluginUpdate");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "update.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
