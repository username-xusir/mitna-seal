// MITNA 盖章机 — MITNA 1.0 watermark GUI (WinForms, .NET Framework 4.x, C# 5)
// 拖入源代码文件/文件夹 → 自动注入许可头 + 金丝雀令牌 → 输出 zip（或原地改写）
// 纯本地运行，不联网、不调用任何 AI。编译：见同目录 build.ps1

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MitnaSealGui
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length >= 3 && args[0] == "--selftest")
            {
                string logPath = Path.Combine(args[2], "selftest-log.txt");
                Directory.CreateDirectory(args[2]);
                List<string> lines = new List<string>();
                try
                {
                    SealCore core = new SealCore(delegate(string s) { lines.Add(s); });
                    string zip = core.RunZip(new string[] { args[1] }, "username-xusir", "https://example.com", true);
                    lines.Add("ZIP=" + zip);
                    string copyDir = Path.Combine(args[2], "inplace-copy");
                    if (Directory.Exists(copyDir)) Directory.Delete(copyDir, true);
                    CopyDir(args[1], copyDir);
                    string inplace = core.RunInPlace(new string[] { copyDir }, "username-xusir", "https://example.com", true);
                    lines.Add("INPLACE=" + inplace);
                    lines.Add("RESULT=OK");
                }
                catch (Exception ex)
                {
                    lines.Add("RESULT=ERR " + ex.ToString());
                }
                File.WriteAllLines(logPath, lines.ToArray(), new UTF8Encoding(false));
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (string d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }

    // ───────────────────────────── 核心逻辑 ─────────────────────────────

    public class SealCore
    {
        public const string Spdx = "LicenseRef-MITNA-1.0";
        const int MaxBytes = 1500000;

        static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".git", ".hg", ".svn", "node_modules", "__pycache__", ".venv", "venv",
            ".idea", ".vs", ".gradle", ".mypy_cache", ".pytest_cache", ".ruff_cache" };

        static readonly HashSet<string> HashExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".py", ".pyw", ".sh", ".bash", ".zsh", ".ps1", ".psm1", ".psd1", ".rb", ".pl", ".pm", ".r",
            ".yaml", ".yml", ".toml", ".cfg", ".conf", ".tf", ".hcl", ".dockerfile", ".mk", ".cmake",
            ".properties", ".env" };

        static readonly HashSet<string> SlashExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".js", ".mjs", ".cjs", ".ts", ".tsx", ".jsx", ".java", ".c", ".cc", ".cpp", ".cxx", ".h", ".hh",
            ".hpp", ".cs", ".rs", ".go", ".kt", ".kts", ".swift", ".scala", ".dart", ".gradle", ".groovy",
            ".proto", ".zig", ".m", ".mm" };

        static readonly HashSet<string> DashExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".lua", ".sql", ".hs", ".elm", ".ada", ".vhd" };

        static readonly HashSet<string> BlockExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".css", ".scss", ".sass", ".less" };

        static readonly HashSet<string> XmlExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".html", ".htm", ".xhtml", ".xml", ".xaml", ".svg", ".csproj", ".vbproj", ".fsproj", ".props",
            ".targets", ".resx", ".plist", ".md", ".markdown", ".vue", ".svelte" };

        static readonly HashSet<string> BatExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".bat", ".cmd" };
        static readonly HashSet<string> VbExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".vb", ".vbs" };
        static readonly HashSet<string> HashNames = new HashSet<string>(StringComparer.Ordinal) {
            "Dockerfile", "Makefile", "makefile", "GNUmakefile", "Vagrantfile" };

        static readonly string[] AiBots = new string[] {
            "GPTBot", "OAI-SearchBot", "ChatGPT-User", "ClaudeBot", "Claude-SearchBot",
            "Claude-User", "Claude-Web", "anthropic-ai", "CCBot", "Google-Extended",
            "Applebot-Extended", "Bytespider", "PerplexityBot", "Perplexity-User",
            "YouBot", "Amazonbot", "meta-externalagent", "meta-externalfetcher",
            "FacebookBot", "cohere-ai", "cohere-training-data-crawler", "Diffbot",
            "ImagesiftBot", "Omgilibot", "Omgili", "Timpibot", "Webzio-Extended",
            "PanguBot", "Kangaroo Bot", "Scrapy", "Ai2Bot", "Ai2Bot-Dolma", "Falcon",
            "MistralAI-User", "DuckAssistBot", "DeepSeekBot", "PetalBot", "iaskspider",
            "AwarioBot", "QualifiedBot", "Riddler", "TutorBot" };

        static readonly Regex FrontMatterRe = new Regex(@"^---\r?\n.*?\r?\n---\r?\n", RegexOptions.Singleline);
        static readonly Regex XmlHeadRe = new Regex(@"^\s*(<\?xml[^>]*\?>\s*)?(<!DOCTYPE[^>]*>\s*)?", RegexOptions.IgnoreCase);

        readonly Action<string> _log;

        public SealCore(Action<string> log) { _log = log; }

        // ── 公共入口 ──

        public string RunZip(string[] paths, string holder, string siteUrl, bool signals)
        {
            string canary = "MITNA-CANARY-" + Guid.NewGuid().ToString();
            string uuidPart = canary.Substring("MITNA-CANARY-".Length);
            string year = DateTime.Now.Year.ToString();
            string site = (siteUrl ?? "").Trim().TrimEnd('/');
            string policyUrl = site.Length > 0 ? site + "/LICENSE" : "";
            _log("主金丝雀: " + canary);

            string first = Path.GetFullPath(paths[0]);
            string parent = Path.GetDirectoryName(first);
            string baseName;
            if (paths.Length == 1 && Directory.Exists(first)) baseName = new DirectoryInfo(first).Name;
            else if (paths.Length == 1) baseName = Path.GetFileNameWithoutExtension(first);
            else baseName = "mitna-sealed";
            string zipPath = Path.Combine(parent, baseName + "-mitna-" + uuidPart.Substring(0, 8) + ".zip");
            int n = 2;
            while (File.Exists(zipPath))
            {
                zipPath = Path.Combine(parent, baseName + "-mitna-" + uuidPart.Substring(0, 8) + "-" + n + ".zip");
                n++;
            }

            List<string[]> items = new List<string[]>(); // [entryName, fullPath]
            foreach (string p in paths)
            {
                string full = Path.GetFullPath(p);
                if (Directory.Exists(full))
                {
                    string rootName = new DirectoryInfo(full).Name;
                    foreach (string f in WalkFiles(full))
                        items.Add(new string[] { rootName + "/" + RelPath(full, f), f });
                }
                else if (File.Exists(full))
                {
                    items.Add(new string[] { Path.GetFileName(full), full });
                }
            }

            int total = 0, stamped = 0, already = 0;
            List<string> fileRecs = new List<string>();

            using (FileStream fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (string[] it in items)
                {
                    total++;
                    string entryName = it[0].Replace('\\', '/');
                    byte[] data;
                    try { data = File.ReadAllBytes(it[1]); }
                    catch (Exception ex) { _log("跳过（读不了）: " + it[1] + " — " + ex.Message); continue; }

                    byte[] outData; string token, before, after; bool wasAlready;
                    bool changed = TryStamp(data, Path.GetFileName(it[1]), entryName, canary, holder, year,
                                            out outData, out token, out before, out after, out wasAlready);
                    if (changed)
                    {
                        stamped++;
                        fileRecs.Add(string.Format("    \"{0}\": {{ \"token\": \"{1}\", \"sha256_before\": \"{2}\", \"sha256_after\": \"{3}\" }}",
                            JsonEscape(entryName), token, before, after));
                    }
                    else if (wasAlready) already++;
                    WriteEntry(zip, entryName, outData);
                }
                if (signals)
                {
                    WriteEntry(zip, "mitna-signals/robots.txt", Encoding.UTF8.GetBytes(BuildRobots(site)));
                    WriteEntry(zip, "mitna-signals/ai.txt", Encoding.UTF8.GetBytes(BuildAiTxt()));
                    WriteEntry(zip, "mitna-signals/.well-known/tdmrep.json", Encoding.UTF8.GetBytes(BuildTdmrep(policyUrl)));
                    WriteEntry(zip, "mitna-signals/headers.txt", Encoding.UTF8.GetBytes(BuildHeaders()));
                }
                string prov = BuildProvenance(holder, year, canary, total, stamped, already, fileRecs);
                WriteEntry(zip, "MITNA-PROVENANCE.json", Encoding.UTF8.GetBytes(prov));
            }

            _log(string.Format("已扫描 {0} 个文件：盖章 {1}，已盖过 {2}，其余原样保留", total, stamped, already));
            if (signals) _log("已附带 mitna-signals/ 信号文件与 MITNA-PROVENANCE.json 溯源清单");
            return zipPath;
        }

        public string RunInPlace(string[] paths, string holder, string siteUrl, bool signals)
        {
            string canary = "MITNA-CANARY-" + Guid.NewGuid().ToString();
            string year = DateTime.Now.Year.ToString();
            string site = (siteUrl ?? "").Trim().TrimEnd('/');
            string policyUrl = site.Length > 0 ? site + "/LICENSE" : "";
            _log("主金丝雀: " + canary);

            string signalsTarget = null;
            int total = 0, stamped = 0, already = 0;
            List<string> fileRecs = new List<string>();

            foreach (string p in paths)
            {
                string full = Path.GetFullPath(p);
                if (Directory.Exists(full))
                {
                    if (signalsTarget == null) signalsTarget = full;
                    string rootName = new DirectoryInfo(full).Name;
                    foreach (string f in WalkFiles(full))
                    {
                        total++;
                        string tag = rootName + "/" + RelPath(full, f);
                        if (StampOneInPlace(f, tag, canary, holder, year, fileRecs)) stamped++;
                        else if (HasMark(f)) already++;
                    }
                }
                else if (File.Exists(full))
                {
                    if (signalsTarget == null) signalsTarget = Path.GetDirectoryName(full);
                    total++;
                    if (StampOneInPlace(full, Path.GetFileName(full), canary, holder, year, fileRecs)) stamped++;
                    else if (HasMark(full)) already++;
                }
            }

            if (signals && signalsTarget != null)
            {
                string sigDir = Path.Combine(signalsTarget, "mitna-signals");
                Directory.CreateDirectory(Path.Combine(sigDir, ".well-known"));
                File.WriteAllText(Path.Combine(sigDir, "robots.txt"), BuildRobots(site), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(sigDir, "ai.txt"), BuildAiTxt(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(sigDir, ".well-known", "tdmrep.json"), BuildTdmrep(policyUrl), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(sigDir, "headers.txt"), BuildHeaders(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(signalsTarget, "MITNA-PROVENANCE.json"),
                    BuildProvenance(holder, year, canary, total, stamped, already, fileRecs), new UTF8Encoding(false));
            }

            _log(string.Format("已扫描 {0} 个文件：盖章 {1}，已盖过 {2}", total, stamped, already));
            if (signals) _log("mitna-signals/ 与 MITNA-PROVENANCE.json 已写入: " + signalsTarget);
            return signalsTarget ?? paths[0];
        }

        // ── 单文件处理 ──

        bool StampOneInPlace(string file, string tagSource, string canary, string holder, string year, List<string> recs)
        {
            byte[] data;
            try { data = File.ReadAllBytes(file); } catch (Exception ex) { _log("跳过（读不了）: " + file + " — " + ex.Message); return false; }
            byte[] outData; string token, before, after; bool wasAlready;
            bool changed = TryStamp(data, Path.GetFileName(file), tagSource, canary, holder, year,
                                    out outData, out token, out before, out after, out wasAlready);
            if (!changed) return false;
            try { File.WriteAllBytes(file, outData); }
            catch (Exception ex) { _log("写入失败: " + file + " — " + ex.Message); return false; }
            recs.Add(string.Format("    \"{0}\": {{ \"token\": \"{1}\", \"sha256_before\": \"{2}\", \"sha256_after\": \"{3}\" }}",
                JsonEscape(tagSource.Replace('\\', '/')), token, before, after));
            return true;
        }

        static bool HasMark(string file)
        {
            try
            {
                byte[] d = File.ReadAllBytes(file);
                if (d.Length > MaxBytes) return false;
                string t = TryDecodeUtf8(d);
                return t != null && (t.Contains("MITNA-CANARY-") || t.Contains(Spdx));
            }
            catch { return false; }
        }

        static bool TryStamp(byte[] data, string fileName, string tagSource, string canary, string holder, string year,
                             out byte[] newData, out string token, out string before, out string after, out bool already)
        {
            newData = data; token = null; before = Sha256Hex(data); after = before; already = false;
            string style = StyleFor(fileName);
            if (style == null || data.Length > MaxBytes || HasNul(data)) return false;
            string text = TryDecodeUtf8(data);
            if (text == null) return false;
            if (text.Contains("MITNA-CANARY-") || text.Contains(Spdx)) { already = true; return false; }

            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            bool isMd = (ext == ".md" || ext == ".markdown");
            string nl = DetectNewline(text);
            token = canary + "-" + Sha1Hex(tagSource).Substring(0, 8);
            string header = RenderComment(style, HeaderLines(holder, year, token), nl);
            string newText = InsertHeader(text, header, style, isMd);
            newData = new UTF8Encoding(false).GetBytes(newText);
            after = Sha256Hex(newData);
            return true;
        }

        // ── 规则 ──

        static string StyleFor(string fileName)
        {
            if (fileName.StartsWith(".", StringComparison.Ordinal)) return null;
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (HashExt.Contains(ext)) return "hash";
            if (SlashExt.Contains(ext)) return "slash";
            if (DashExt.Contains(ext)) return "dash";
            if (BlockExt.Contains(ext)) return "block";
            if (XmlExt.Contains(ext)) return "xml";
            if (BatExt.Contains(ext)) return "bat";
            if (VbExt.Contains(ext)) return "vb";
            if (HashNames.Contains(fileName)) return "hash";
            return null;
        }

        static string[] HeaderLines(string holder, string year, string token)
        {
            return new string[] {
                "SPDX-License-Identifier: " + Spdx,
                "Copyright (c) " + year + " " + holder,
                "Licensed under the MIT AND NO AI LICENSE (MITNA) 1.0 - see LICENSE.",
                "AI training, crawling, ingestion, distillation and AI research are prohibited (Section 3.1).",
                token
            };
        }

        static string RenderComment(string style, string[] lines, string nl)
        {
            List<string> o = new List<string>();
            if (style == "hash") { foreach (string l in lines) o.Add(("# " + l).TrimEnd()); }
            else if (style == "slash") { foreach (string l in lines) o.Add(("// " + l).TrimEnd()); }
            else if (style == "dash") { foreach (string l in lines) o.Add(("-- " + l).TrimEnd()); }
            else if (style == "bat") { foreach (string l in lines) o.Add(("REM " + l).TrimEnd()); }
            else if (style == "vb") { foreach (string l in lines) o.Add(("' " + l).TrimEnd()); }
            else if (style == "block") { o.Add("/*"); foreach (string l in lines) o.Add((" * " + l).TrimEnd()); o.Add(" */"); }
            else if (style == "xml") { o.Add("<!--"); foreach (string l in lines) o.Add(("  " + l).TrimEnd()); o.Add("-->"); }
            return string.Join(nl, o.ToArray()) + nl;
        }

        static string InsertHeader(string text, string header, string style, bool isMd)
        {
            string bom = "";
            string body = text;
            if (body.StartsWith("\uFEFF", StringComparison.Ordinal)) { bom = "\uFEFF"; body = body.Substring(1); }

            int idx = 0;
            if (body.StartsWith("#!", StringComparison.Ordinal))
            {
                int p = body.IndexOf('\n');
                idx = (p < 0) ? body.Length : p + 1;
            }
            else if (style == "xml")
            {
                if (isMd && body.StartsWith("---", StringComparison.Ordinal))
                {
                    Match m = FrontMatterRe.Match(body);
                    if (m.Success) idx = m.Length;
                }
                if (idx == 0)
                {
                    Match m = XmlHeadRe.Match(body);
                    idx = m.Length;
                }
            }
            return bom + body.Substring(0, idx) + header + body.Substring(idx);
        }

        static string DetectNewline(string text)
        {
            int crlf = 0, lf = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') { if (i > 0 && text[i - 1] == '\r') crlf++; else lf++; }
            }
            return crlf > lf ? "\r\n" : "\n";
        }

        static bool HasNul(byte[] data)
        {
            int n = Math.Min(data.Length, 8192);
            for (int i = 0; i < n; i++) if (data[i] == 0) return true;
            return false;
        }

        static string TryDecodeUtf8(byte[] data)
        {
            try { return new UTF8Encoding(false, true).GetString(data); }
            catch { return null; }
        }

        // ── 遍历与路径 ──

        static IEnumerable<string> WalkFiles(string dir)
        {
            FileSystemInfo[] entries;
            try { entries = new DirectoryInfo(dir).GetFileSystemInfos(); }
            catch { yield break; }
            Array.Sort(entries, delegate(FileSystemInfo a, FileSystemInfo b) { return string.CompareOrdinal(a.Name, b.Name); });
            foreach (FileSystemInfo e in entries)
            {
                DirectoryInfo di = e as DirectoryInfo;
                if (di != null)
                {
                    if (SkipDirs.Contains(di.Name)) continue;
                    foreach (string f in WalkFiles(di.FullName)) yield return f;
                }
                else yield return e.FullName;
            }
        }

        static string RelPath(string root, string full)
        {
            string r = root.TrimEnd('\\', '/');
            string f = full;
            if (f.StartsWith(r, StringComparison.OrdinalIgnoreCase)) f = f.Substring(r.Length);
            return f.Replace('\\', '/').TrimStart('/');
        }

        // ── 哈希 ──

        static string Sha256Hex(byte[] data) { using (SHA256 h = SHA256.Create()) return Hex(h.ComputeHash(data)); }
        static string Sha1Hex(string s) { using (SHA1 h = SHA1.Create()) return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(s))); }
        static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        // ── 信号文件 ──

        static string BuildRobots(string siteUrl)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# MITNA 1.0 - AI crawlers are not permitted on this site.\n");
            sb.Append("# Machine-readable reservation of rights under Art. 4(3) of Directive (EU) 2019/790.\n");
            sb.Append("Content-Signal: search=yes, ai-train=no, ai-input=no\n\n");
            foreach (string b in AiBots) sb.Append("User-agent: ").Append(b).Append('\n');
            sb.Append("Disallow: /\n");
            if (!string.IsNullOrEmpty(siteUrl)) sb.Append("\n# ").Append(siteUrl).Append('\n');
            return sb.ToString();
        }

        static string BuildAiTxt()
        {
            return "# ai.txt - AI access policy (Spawning ai.txt spec)\n" +
                   "# All content on this site is licensed under MITNA 1.0 and may not be used for AI.\n" +
                   "User-Agent: *\nDisallow: /\n";
        }

        static string BuildTdmrep(string policyUrl)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[\n  {\n    \"location\": \"/\",\n    \"tdm-reservation\": 1");
            if (!string.IsNullOrEmpty(policyUrl)) sb.Append(",\n    \"tdm-policy\": \"").Append(JsonEscape(policyUrl)).Append('"');
            sb.Append("\n  }\n]\n");
            return sb.ToString();
        }

        static string BuildHeaders()
        {
            return "# Add these response headers on your web server / CDN for text resources:\n" +
                   "Content-Usage: train-ai=n\n" +
                   "Content-Signal: search=yes, ai-train=no, ai-input=no\n";
        }

        // ── JSON 与溯源清单 ──

        static string JsonEscape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        static string BuildProvenance(string holder, string year, string canary, int total, int stamped, int already, List<string> recs)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"tool\": \"MITNA Seal GUI 1.0\",\n");
            sb.Append("  \"license\": \"MITNA 1.0\",\n");
            sb.Append("  \"spdx\": \"").Append(Spdx).Append("\",\n");
            sb.Append("  \"holder\": \"").Append(JsonEscape(holder)).Append("\",\n");
            sb.Append("  \"year\": \"").Append(JsonEscape(year)).Append("\",\n");
            sb.Append("  \"canary\": \"").Append(canary).Append("\",\n");
            sb.Append("  \"generated_at\": \"").Append(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")).Append("\",\n");
            sb.Append("  \"counts\": { \"files_total\": ").Append(total)
              .Append(", \"stamped\": ").Append(stamped)
              .Append(", \"already_stamped\": ").Append(already).Append(" },\n");
            sb.Append("  \"files\": {");
            if (recs.Count > 0)
            {
                sb.Append('\n').Append(string.Join(",\n", recs.ToArray())).Append("\n  }\n");
            }
            else sb.Append("}\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        static void WriteEntry(ZipArchive zip, string name, byte[] data)
        {
            ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream s = e.Open()) s.Write(data, 0, data.Length);
        }
    }

    // ───────────────────────────── 界面 ─────────────────────────────

    public class MainForm : Form
    {
        Panel dropPanel;
        TextBox txtHolder, txtSite, txtLog;
        Label lblHolder, lblSite, lblLog;
        CheckBox chkInPlace, chkSignals;
        Button btnFiles, btnFolder, btnOpen;
        string lastOutput = null;
        bool busy = false;
        bool hot = false;
        bool sitePlaceholder = true;

        static readonly Color Bg = Color.FromArgb(15, 23, 32);
        static readonly Color PanelBg = Color.FromArgb(22, 33, 45);
        static readonly Color PanelHot = Color.FromArgb(26, 52, 62);
        static readonly Color Accent = Color.FromArgb(49, 208, 170);
        static readonly Color TextCol = Color.FromArgb(230, 237, 243);
        static readonly Color Muted = Color.FromArgb(138, 153, 168);
        static readonly Color InputBg = Color.FromArgb(11, 18, 24);
        static readonly Color BtnBg = Color.FromArgb(34, 48, 62);

        Font fTitle, fBig, fMid, fSmall, fBtn, fLog;

        public MainForm()
        {
            Text = "MITNA 盖章机 1.0";
            ClientSize = new Size(620, 648);
            BackColor = Bg;
            ForeColor = TextCol;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            fTitle = new Font("Microsoft YaHei UI", 23f, FontStyle.Bold);
            fBig = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold);
            fMid = new Font("Microsoft YaHei UI", 10f);
            fSmall = new Font("Microsoft YaHei UI", 9f);
            fBtn = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            fLog = new Font("Consolas", 9f);

            Label lblTitle = new Label();
            lblTitle.Text = "MITNA 盖章机";
            lblTitle.Font = fTitle;
            lblTitle.ForeColor = TextCol;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(26, 16);
            Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "把源代码文件或文件夹拖进来，松手即自动盖章 · 纯本地运行，不联网、不调用 AI";
            lblSub.Font = fMid;
            lblSub.ForeColor = Muted;
            lblSub.AutoSize = true;
            lblSub.Location = new Point(30, 64);
            Controls.Add(lblSub);

            dropPanel = new Panel();
            dropPanel.Location = new Point(28, 96);
            dropPanel.Size = new Size(564, 208);
            dropPanel.BackColor = PanelBg;
            dropPanel.AllowDrop = true;
            dropPanel.Cursor = Cursors.Hand;
            dropPanel.Paint += DropPanel_Paint;
            dropPanel.DragEnter += OnDragEnter;
            dropPanel.DragLeave += OnDragLeave;
            dropPanel.DragDrop += OnDragDrop;
            dropPanel.Click += delegate { if (!busy) PickFolder(); };
            Controls.Add(dropPanel);

            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragLeave += OnDragLeave;
            DragDrop += OnDragDrop;

            lblHolder = new Label();
            lblHolder.Text = "版权署名";
            lblHolder.Font = fMid;
            lblHolder.ForeColor = TextCol;
            lblHolder.AutoSize = true;
            lblHolder.Location = new Point(30, 330);
            Controls.Add(lblHolder);

            txtHolder = MakeTextBox(118, 326, 218);
            txtHolder.Text = "username-xusir";
            Controls.Add(txtHolder);

            Label lh = new Label();
            lh.Text = "（写进版权行的名字，网名也行）";
            lh.Font = fSmall;
            lh.ForeColor = Muted;
            lh.AutoSize = true;
            lh.Location = new Point(346, 331);
            Controls.Add(lh);

            lblSite = new Label();
            lblSite.Text = "网站地址";
            lblSite.Font = fMid;
            lblSite.ForeColor = TextCol;
            lblSite.AutoSize = true;
            lblSite.Location = new Point(30, 368);
            Controls.Add(lblSite);

            txtSite = MakeTextBox(118, 364, 424);
            txtSite.Text = "（可选，例如 https://example.com）";
            txtSite.ForeColor = Muted;
            txtSite.GotFocus += delegate
            {
                if (sitePlaceholder) { sitePlaceholder = false; txtSite.Text = ""; txtSite.ForeColor = TextCol; }
            };
            txtSite.LostFocus += delegate
            {
                if (txtSite.Text.Trim().Length == 0)
                {
                    sitePlaceholder = true;
                    txtSite.Text = "（可选，例如 https://example.com）";
                    txtSite.ForeColor = Muted;
                }
            };
            Controls.Add(txtSite);

            chkInPlace = MakeCheck("直接改写原文件（不勾选 = 输出 zip，原件不动）", 30, 402);
            Controls.Add(chkInPlace);
            chkSignals = MakeCheck("同时生成 mitna-signals 信号文件与 MITNA-PROVENANCE.json", 30, 430);
            chkSignals.Checked = true;
            Controls.Add(chkSignals);

            btnFiles = MakeButton("选择文件…", 28, 466, 120, 38, false);
            btnFiles.Click += delegate { if (!busy) PickFiles(); };
            Controls.Add(btnFiles);

            btnFolder = MakeButton("选择文件夹…", 158, 466, 130, 38, false);
            btnFolder.Click += delegate { if (!busy) PickFolder(); };
            Controls.Add(btnFolder);

            btnOpen = MakeButton("打开输出位置", 442, 466, 150, 38, true);
            btnOpen.Enabled = false;
            btnOpen.Click += delegate { OpenOutput(); };
            Controls.Add(btnOpen);

            lblLog = new Label();
            lblLog.Text = "日志";
            lblLog.Font = fSmall;
            lblLog.ForeColor = Muted;
            lblLog.AutoSize = true;
            lblLog.Location = new Point(30, 518);
            Controls.Add(lblLog);

            txtLog = new TextBox();
            txtLog.Location = new Point(30, 540);
            txtLog.Size = new Size(562, 90);
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.BackColor = InputBg;
            txtLog.ForeColor = Color.FromArgb(184, 199, 214);
            txtLog.Font = fLog;
            Controls.Add(txtLog);
        }

        TextBox MakeTextBox(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.Location = new Point(x, y);
            t.Size = new Size(w, 26);
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = InputBg;
            t.ForeColor = TextCol;
            t.Font = new Font("Microsoft YaHei UI", 10f);
            return t;
        }

        CheckBox MakeCheck(string text, int x, int y)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Location = new Point(x, y);
            c.AutoSize = true;
            c.ForeColor = TextCol;
            c.BackColor = Bg;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = fMid;
            return c;
        }

        Button MakeButton(string text, int x, int y, int w, int h, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = fBtn;
            b.BackColor = primary ? Accent : BtnBg;
            b.ForeColor = primary ? Color.FromArgb(6, 18, 26) : TextCol;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            return b;
        }

        // ── 拖放区域绘制 ──

        void DropPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(hot ? PanelHot : PanelBg);

            Rectangle r = new Rectangle(6, 6, dropPanel.Width - 13, dropPanel.Height - 13);
            using (GraphicsPath gp = RoundRect(r, 16))
            using (Pen pen = new Pen(Accent, 2f))
            {
                pen.DashStyle = DashStyle.Dash;
                pen.DashPattern = new float[] { 6f, 4f };
                g.DrawPath(pen, gp);
            }

            int w = dropPanel.Width;
            Rectangle r1 = new Rectangle(0, 44, w, 44);
            Rectangle r2 = new Rectangle(0, 100, w, 26);
            Rectangle r3 = new Rectangle(0, 138, w, 26);
            TextRenderer.DrawText(g, "拖到这里", fBig, r1, TextCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "支持文件夹、多个文件；松开鼠标立即盖章", fMid, r2, Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "或点击此处选择文件夹", fSmall, r3, Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // ── 拖放事件 ──

        void OnDragEnter(object sender, DragEventArgs e)
        {
            if (!busy && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                hot = true;
                dropPanel.Invalidate();
            }
            else e.Effect = DragDropEffects.None;
        }

        void OnDragLeave(object sender, EventArgs e)
        {
            hot = false;
            dropPanel.Invalidate();
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            hot = false;
            dropPanel.Invalidate();
            if (busy) { AppendLog("正在处理中，请稍候…"); return; }
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0) StartWork(files);
        }

        // ── 选择器 ──

        void PickFiles()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "选择要盖章的源代码文件（可多选）";
                d.Multiselect = true;
                d.Filter = "代码文件|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|所有文件|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) StartWork(d.FileNames);
            }
        }

        void PickFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "选择要盖章的项目文件夹";
                d.ShowNewFolderButton = false;
                if (d.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(d.SelectedPath))
                    StartWork(new string[] { d.SelectedPath });
            }
        }

        void OpenOutput()
        {
            if (string.IsNullOrEmpty(lastOutput)) return;
            try
            {
                if (File.Exists(lastOutput)) Process.Start("explorer.exe", "/select,\"" + lastOutput + "\"");
                else if (Directory.Exists(lastOutput)) Process.Start("explorer.exe", "\"" + lastOutput + "\"");
            }
            catch (Exception ex) { AppendLog("打不开: " + ex.Message); }
        }

        // ── 执行 ──

        void StartWork(string[] paths)
        {
            if (busy) return;
            busy = true;
            SetBusyUi(true);
            string holder = txtHolder.Text.Trim();
            if (holder.Length == 0) holder = "username-xusir";
            string site = sitePlaceholder ? "" : txtSite.Text.Trim();
            bool inPlace = chkInPlace.Checked;
            bool signals = chkSignals.Checked;
            txtLog.Clear();
            AppendLog("开始处理 " + paths.Length + " 项…");

            Thread t = new Thread(delegate()
            {
                SealCore core = new SealCore(delegate(string s) { Post(delegate { AppendLog(s); }); });
                try
                {
                    string outPath = inPlace
                        ? core.RunInPlace(paths, holder, site, signals)
                        : core.RunZip(paths, holder, site, signals);
                    Post(delegate
                    {
                        lastOutput = outPath;
                        btnOpen.Enabled = true;
                        AppendLog("完成 ✔ " + (inPlace ? "已原地盖章: " : "输出: ") + outPath);
                        busy = false;
                        SetBusyUi(false);
                    });
                }
                catch (Exception ex)
                {
                    Post(delegate
                    {
                        AppendLog("出错: " + ex.Message);
                        busy = false;
                        SetBusyUi(false);
                    });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        void SetBusyUi(bool b)
        {
            btnFiles.Enabled = !b;
            btnFolder.Enabled = !b;
            txtHolder.Enabled = !b;
            txtSite.Enabled = !b;
            chkInPlace.Enabled = !b;
            chkSignals.Enabled = !b;
        }

        void Post(Action a)
        {
            if (IsDisposed) return;
            try { BeginInvoke(a); } catch { }
        }

        void AppendLog(string s)
        {
            txtLog.AppendText(s + "\r\n");
        }
    }
}