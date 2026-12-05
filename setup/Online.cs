using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace IcueAuraBridge.Setup
{
    class Release
    {
        public Version Version;
        public string Tag, SetupUrl;
    }

    // Update check against GitHub releases and "Report a problem". Only runs on a click.
    static class Online
    {
        const string Agent = "IcueAuraBridge-Setup";

        // null = no release published yet.
        public static Release Latest()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Paths.Repo + "/releases/latest");
            req.UserAgent = Agent;
            req.Accept = "application/vnd.github+json";
            req.Timeout = 15000;
            string json;
            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    json = r.ReadToEnd();
            }
            catch (WebException e)
            {
                var hr = e.Response as HttpWebResponse;
                if (hr != null && hr.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"(?<v>[^\"]+)\"");
            var url = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"(?<u>[^\"]*-Setup\\.exe)\"");
            if (!tag.Success) return null;
            return new Release
            {
                Tag = tag.Groups["v"].Value,
                Version = Paths.Parse(tag.Groups["v"].Value),
                SetupUrl = url.Success ? url.Groups["u"].Value : null
            };
        }

        public static string Download(Release r)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            if (r.SetupUrl == null || !r.SetupUrl.StartsWith("https://github.com/" + Paths.Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L.T("upd_no_setup"));
            string dir = Path.Combine(Path.GetTempPath(), "IcueAuraBridge-update");
            Directory.CreateDirectory(dir);
            string target = Path.Combine(dir, "IcueAuraBridge-Setup-" + Paths.Format(r.Version) + ".exe");
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = Agent;
                wc.DownloadFile(r.SetupUrl, target);
            }
            Log.Write("Downloaded update " + Paths.Format(r.Version) + " to " + target);
            return target;
        }

        // Opens a new GitHub issue with system facts and the last log lines already filled in.
        public static void ReportProblem(string context)
        {
            SystemState s;
            try { s = SystemState.Read(); } catch { s = null; }
            var sb = new StringBuilder();
            sb.AppendLine("**What happened?**");
            sb.AppendLine();
            sb.AppendLine(context ?? "");
            sb.AppendLine();
            sb.AppendLine("**System**");
            sb.AppendLine("- IcueAuraBridge setup " + Paths.VersionText + ", installed: " + Paths.Format(Installer.InstalledVersion));
            sb.AppendLine("- " + Environment.OSVersion.VersionString);
            if (s != null)
            {
                sb.AppendLine("- iCUE " + (s.IcueInstalled ? s.IcueVersion : "not found") + (s.IcueRunning ? " (running)" : "") + ", ASUS plugin: " + (s.AsusPlugin ? "yes" : "no"));
                sb.AppendLine("- Mainboard: " + s.BoardMaker + " " + s.BoardName + ", Aura USB: " + (s.AuraUsb ? s.AuraPid : "not found"));
                sb.AppendLine("- GPUs: " + (s.Gpus.Count > 0 ? string.Join("; ", s.Gpus.Select(g => g.Name + " (" + g.Id + (g.Known ? ", known" : "") + ")").ToArray()) : "none"));
                sb.AppendLine("- aura.sdk.1: " + (s.ComOurs ? "IcueAuraBridge" : s.ComFree ? "free" : "other software") + ", LightingService: " + (s.LightingService ? "installed" : "no"));
            }
            sb.AppendLine();
            sb.AppendLine("<details><summary>bridge.log (last lines)</summary>");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(Log.Tail(Paths.BridgeLog, 40));
            sb.AppendLine("```");
            sb.AppendLine("</details>");
            sb.AppendLine();
            sb.AppendLine("<details><summary>setup.log (last lines)</summary>");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(Log.Tail(Paths.SetupLog, 25));
            sb.AppendLine("```");
            sb.AppendLine("</details>");
            string body = Log.Clean(sb.ToString());
            string start = "https://github.com/" + Paths.Repo + "/issues/new?title=" + Uri.EscapeDataString("Problem: ") + "&body=";
            string url = start + Uri.EscapeDataString(body);
            while (url.Length > 7500 && body.Length > 500)
            {
                body = body.Substring(0, body.Length - 400);
                url = start + Uri.EscapeDataString(body + "\n…");
            }
            Installer.OpenAsUser(url);
        }
    }
}
