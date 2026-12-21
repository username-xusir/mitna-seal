// MITNA 盖章机 (MITNA Seal Machine) — WinForms, .NET Framework 4.x, C# 5
// 拖入源代码文件/文件夹 → 自动注入许可头 + 金丝雀令牌 → 输出 zip（或原地改写）
// 纯本地运行，不联网、不调用任何 AI。
// 配色取自 MITNA logo：主色 #00E2FF，描边/深底 #002F36。
// 字体：Lexend Zetta（内嵌，英文/数字），系统语言非拉丁文字自动回退到系统字体。
// 界面语言：按系统 UI 语言自动切换（zh / en / fr / ru / es / ar，其余回退英文）。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MitnaSealGui
{
    // ───────────────────────────── 多语言 ─────────────────────────────

    public static class Loc
    {
        // 顺序：zh, en, fr, ru, es, ar
        static readonly string[] Langs = { "zh", "en", "fr", "ru", "es", "ar" };
        public static string Lang = "en";

        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            { "win", new[]{ "MITNA 盖章机 1.0", "MITNA Seal Machine 1.0", "MITNA Scelleur 1.0", "MITNA Штамп 1.0", "MITNA Selladora 1.0", "MITNA ماكينة الختم 1.0" } },
            { "app", new[]{ "盖章机", "Seal Machine", "Scelleur", "Штамп", "Selladora", "ماكينة الختم" } },
            { "sub1", new[]{ "把源代码文件或文件夹拖进来，松手即自动盖章", "Drop source files or folders — release to seal automatically", "Glissez vos fichiers ou dossiers — relâchez pour sceller", "Залейте файлы или папки с кодом — отпустите, чтобы поставить штамп", "Arrastra archivos o carpetas de código fuente: suelta para sellar", "اسحب ملفات أو مجلدات الشيفرة هنا وأفلتها للختم تلقائيًا" } },
            { "sub2", new[]{ "纯本地运行 · 不联网 · 不调用 AI", "Runs locally · No network · No AI", "100 % local · Sans réseau · Sans IA", "Только локально · Без сети · Без ИИ", "100 % local · Sin red · Sin IA", "يعمل محليًا · بلا إنترنت · بدون ذكاء اصطناعي" } },
            { "drop_main", new[]{ "拖到这里", "Drop here", "Déposez ici", "Перетащите сюда", "Suelta aquí", "أفلت هنا" } },
            { "drop_sub", new[]{ "支持文件夹、多个文件；松开鼠标立即盖章", "Folders or multiple files; release the mouse to seal", "Dossiers ou plusieurs fichiers ; relâchez pour sceller", "Папки или несколько файлов; отпустите мышь — штамп готов", "Carpetas o varios archivos; suelta el ratón para sellar", "مجلدات أو عدة ملفات؛ أفلت الفأرة للختم فورًا" } },
            { "drop_click", new[]{ "或点击此处选择文件夹", "or click here to choose a folder", "ou cliquez ici pour choisir un dossier", "или нажмите здесь, чтобы выбрать папку", "o haz clic aquí para elegir una carpeta", "أو انقر هنا لاختيار مجلد" } },
            { "holder", new[]{ "版权署名", "Copyright", "Auteur", "Автор", "Titular", "صاحب الحقوق" } },
            { "holder_hint", new[]{ "（写进版权行的名字，网名也行）", "(name in the copyright line; a nickname is fine)", "(nom ou pseudo dans la ligne copyright)", "(имя в строке копирайта; можно ник)", "(nombre o seudónimo en la línea copyright)", "(الاسم في سطر حقوق النشر؛ يمكن اسم مستعار)" } },
            { "site", new[]{ "网站地址", "Site URL", "Site web", "Адрес сайта", "Sitio web", "عنوان الموقع" } },
            { "site_ph", new[]{ "（可选，例如 https://example.com）", "(optional, e.g. https://example.com)", "(facultatif, ex. https://example.com)", "(необязательно, напр. https://example.com)", "(opcional, p. ej. https://example.com)", "(اختياري، مثل https://example.com)" } },
            { "chk_inplace", new[]{ "直接改写原文件（不勾选 = 输出 zip，原件不动）", "Modify original files (unchecked = output zip, originals untouched)", "Modifier les originaux (décoché = zip, originaux intacts)", "Изменять исходные файлы (снято = создать zip, оригиналы не тронуты)", "Modificar los originales (sin marcar = generar zip, originales intactos)", "تعديل الملفات الأصلية (بدون تحديد = إخراج zip دون المساس بالأصل)" } },
            { "chk_signals", new[]{ "同时生成 mitna-signals 信号文件与 MITNA-PROVENANCE.json", "Also write mitna-signals files and MITNA-PROVENANCE.json", "Générer aussi mitna-signals et MITNA-PROVENANCE.json", "Также создать mitna-signals и MITNA-PROVENANCE.json", "Generar también mitna-signals y MITNA-PROVENANCE.json", "إنشاء ملفات mitna-signals وMITNA-PROVENANCE.json أيضًا" } },
            { "btn_files", new[]{ "选择文件…", "Choose files…", "Choisir des fichiers…", "Выбрать файлы…", "Elegir archivos…", "اختيار ملفات…" } },
            { "btn_folder", new[]{ "选择文件夹…", "Choose folder…", "Choisir un dossier…", "Выбрать папку…", "Elegir carpeta…", "اختيار مجلد…" } },
            { "btn_open", new[]{ "打开输出位置", "Open output location", "Ouvrir l'emplacement", "Открыть результат", "Abrir ubicación de salida", "فتح موقع الإخراج" } },
            { "log", new[]{ "日志", "Log", "Journal", "Журнал", "Registro", "السجل" } },
            { "filter", new[]{ "代码文件|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|所有文件|*.*", "Code files|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|All files|*.*", "Fichiers de code|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|Tous les fichiers|*.*", "Файлы кода|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|Все файлы|*.*", "Archivos de código|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|Todos los archivos|*.*", "ملفات الشيفرة|*.py;*.js;*.ts;*.tsx;*.jsx;*.java;*.cs;*.c;*.cpp;*.h;*.hpp;*.go;*.rs;*.html;*.css;*.md;*.bat;*.ps1;*.sh;*.vb;*.kt;*.swift;*.lua;*.sql;*.xml|كل الملفات|*.*" } },
            { "dlg_files", new[]{ "选择要盖章的源代码文件（可多选）", "Choose source files to seal (multi-select)", "Choisir les fichiers source à sceller (sélection multiple)", "Выберите файлы исходного кода (можно несколько)", "Elige archivos de código fuente (selección múltiple)", "اختر ملفات الشيفرة المراد ختمها (اختيار متعدد)" } },
            { "dlg_folder", new[]{ "选择要盖章的项目文件夹", "Choose the project folder to seal", "Choisir le dossier du projet à sceller", "Выберите папку проекта", "Elige la carpeta del proyecto", "اختر مجلد المشروع" } },
            { "canary", new[]{ "主金丝雀: ", "Master canary: ", "Canari principal : ", "Главный маркер: ", "Canario principal: ", "العلامة الرئيسية: " } },
            { "scanned", new[]{ "已扫描 {0} 个文件：盖章 {1}，已盖过 {2}，其余原样保留", "Scanned {0} files: sealed {1}, already sealed {2}, rest untouched", "{0} fichiers analysés : scellés {1}, déjà scellés {2}, reste intact", "Просканировано {0} файлов: проштамповано {1}, уже было {2}, остальные без изменений", "{0} archivos analizados: sellados {1}, ya sellados {2}, resto intacto", "تم فحص {0} ملفًا: خُتم {1}، مختوم مسبقًا {2}، والباقي كما هو" } },
            { "scanned2", new[]{ "已扫描 {0} 个文件：盖章 {1}，已盖过 {2}", "Scanned {0} files: sealed {1}, already sealed {2}", "{0} fichiers analysés : scellés {1}, déjà scellés {2}", "Просканировано {0} файлов: проштамповано {1}, уже было {2}", "{0} archivos analizados: sellados {1}, ya sellados {2}", "تم فحص {0} ملفًا: خُتم {1}، مختوم مسبقًا {2}" } },
            { "signals_zip", new[]{ "已附带 mitna-signals/ 信号文件与 MITNA-PROVENANCE.json 溯源清单", "Bundled mitna-signals/ files and MITNA-PROVENANCE.json", "Fichiers mitna-signals/ et MITNA-PROVENANCE.json inclus", "Добавлены файлы mitna-signals/ и MITNA-PROVENANCE.json", "Incluidos mitna-signals/ y MITNA-PROVENANCE.json", "أُرفقت ملفات mitna-signals/ وMITNA-PROVENANCE.json" } },
            { "signals_inplace", new[]{ "mitna-signals/ 与 MITNA-PROVENANCE.json 已写入: {0}", "mitna-signals/ and MITNA-PROVENANCE.json written to: {0}", "mitna-signals/ et MITNA-PROVENANCE.json écrits dans : {0}", "mitna-signals/ и MITNA-PROVENANCE.json записаны в: {0}", "mitna-signals/ y MITNA-PROVENANCE.json escritos en: {0}", "كُتبت mitna-signals/ وMITNA-PROVENANCE.json في: {0}" } },
            { "skip_read", new[]{ "跳过（读不了）: {0} — {1}", "Skipped (unreadable): {0} — {1}", "Ignoré (illisible) : {0} — {1}", "Пропущен (не читается): {0} — {1}", "Omitido (ilegible): {0} — {1}", "تم التخطي (غير قابل للقراءة): {0} — {1}" } },
            { "write_fail", new[]{ "写入失败: {0} — {1}", "Write failed: {0} — {1}", "Échec d'écriture : {0} — {1}", "Ошибка записи: {0} — {1}", "Error de escritura: {0} — {1}", "فشل الكتابة: {0} — {1}" } },
            { "start", new[]{ "开始处理 {0} 项…", "Processing {0} item(s)…", "Traitement de {0} élément(s)…", "Обработка {0} элем.…", "Procesando {0} elemento(s)…", "بدء معالجة {0} عنصرًا…" } },
            { "busy", new[]{ "正在处理中，请稍候…", "Busy — please wait…", "Traitement en cours…", "Идёт обработка, подождите…", "Procesando, espera…", "جارٍ العمل، يرجى الانتظار…" } },
            { "done_zip", new[]{ "完成 ✔ 输出: {0}", "Done ✔ Output: {0}", "Terminé ✔ Sortie : {0}", "Готово ✔ Результат: {0}", "Hecho ✔ Salida: {0}", "تم ✔ الناتج: {0}" } },
            { "done_inplace", new[]{ "完成 ✔ 已原地盖章: {0}", "Done ✔ Sealed in place: {0}", "Terminé ✔ Scellé sur place : {0}", "Готово ✔ Проштамповано на месте: {0}", "Hecho ✔ Sellado en el lugar: {0}", "تم ✔ خُتم في المكان: {0}" } },
            { "err", new[]{ "出错: {0}", "Error: {0}", "Erreur : {0}", "Ошибка: {0}", "Error: {0}", "خطأ: {0}" } },
            { "open_fail", new[]{ "打不开: {0}", "Cannot open: {0}", "Impossible d'ouvrir : {0}", "Не удалось открыть: {0}", "No se puede abrir: {0}", "تعذّر الفتح: {0}" } },
        };

        public static string S(string key)
        {
            string[] v;
            if (!T.TryGetValue(key, out v)) return key;
            int i = Array.IndexOf(Langs, Lang);
            if (i < 0) i = 1;
            return v[i];
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, S(key), args);
        }

        public static void Detect()
        {
            string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            Lang = Array.IndexOf(Langs, two) >= 0 ? two : "en";
        }

        public static void Force(string v)
        {
            v = (v ?? "").ToLowerInvariant();
            if (Array.IndexOf(Langs, v) >= 0) Lang = v;
        }

        // 阿拉伯语仍按 LTR 排版：整窗镜像会把 logo 和 “MITNA” 品牌字翻反；文字本身由系统 bidi 正确成型
        public static bool Rtl { get { return false; } }

        // 非拉丁文字的系统回退字体
        public static string UiFamily
        {
            get
            {
                if (Lang == "zh") return "Microsoft YaHei UI";
                if (Lang == "ar") return "Segoe UI";
                return "Segoe UI";
            }
        }
    }

    // ───────────────────────────── 字体 ─────────────────────────────

    public static class Fonts
    {
        public static FontFamily Lexend = null;
        static readonly List<IntPtr> Bufs = new List<IntPtr>();

        public static void Init()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("LexendZetta.ttf"))
                {
                    if (s == null) return;
                    byte[] data = new byte[s.Length];
                    int off = 0;
                    while (off < data.Length) { int n = s.Read(data, off, data.Length - off); if (n <= 0) break; off += n; }
                    IntPtr p = Marshal.AllocHGlobal(data.Length);
                    Marshal.Copy(data, 0, p, data.Length);
                    Bufs.Add(p);
                    PrivateFontCollection pfc = new PrivateFontCollection();
                    pfc.AddMemoryFont(p, data.Length);
                    if (pfc.Families.Length > 0) Lexend = pfc.Families[0];
                }
            }
            catch { Lexend = null; }
        }

        public static bool IsLatin(string s)
        {
            foreach (char c in s)
            {
                if (c <= 0x024F) continue;
                if (c >= 0x2010 && c <= 0x2027) continue;
                return false;
            }
            return true;
        }

        public static Font Ui(string text, float size, FontStyle style)
        {
            if (Lexend != null && IsLatin(text))
            {
                try { return new Font(Lexend, size, style); }
                catch
                {
                    try { return new Font(Lexend, size); } catch { }
                }
            }
            return new Font(Loc.UiFamily, size, style);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Loc.Detect();
            if (args != null)
            {
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "--lang") Loc.Force(args[i + 1]);
            }
            Fonts.Init();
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
                    lines.Add("LANG=" + Loc.Lang);
                    lines.Add("LEXEND=" + (Fonts.Lexend != null ? Fonts.Lexend.Name : "none"));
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

        public static FontFamily InstalledFamily(string name)
        {
            InstalledFontCollection ifc = new InstalledFontCollection();
            foreach (FontFamily ff in ifc.Families)
                if (string.Equals(ff.Name, name, StringComparison.OrdinalIgnoreCase)) return ff;
            return SystemFonts.MessageBoxFont.FontFamily;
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
            _log(Loc.S("canary") + canary);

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
                    catch (Exception ex) { _log(Loc.F("skip_read", it[1], ex.Message)); continue; }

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

            _log(Loc.F("scanned", total, stamped, already));
            if (signals) _log(Loc.S("signals_zip"));
            return zipPath;
        }

        public string RunInPlace(string[] paths, string holder, string siteUrl, bool signals)
        {
            string canary = "MITNA-CANARY-" + Guid.NewGuid().ToString();
            string year = DateTime.Now.Year.ToString();
            string site = (siteUrl ?? "").Trim().TrimEnd('/');
            string policyUrl = site.Length > 0 ? site + "/LICENSE" : "";
            _log(Loc.S("canary") + canary);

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
                        else already += HasMark(f) ? 1 : 0;
                    }
                }
                else if (File.Exists(full))
                {
                    if (signalsTarget == null) signalsTarget = Path.GetDirectoryName(full);
                    total++;
                    if (StampOneInPlace(full, Path.GetFileName(full), canary, holder, year, fileRecs)) stamped++;
                    else already += HasMark(full) ? 1 : 0;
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

            _log(Loc.F("scanned2", total, stamped, already));
            if (signals) _log(Loc.F("signals_inplace", signalsTarget));
            return signalsTarget ?? paths[0];
        }

        // ── 单文件处理 ──

        bool StampOneInPlace(string file, string tagSource, string canary, string holder, string year, List<string> recs)
        {
            byte[] data;
            try { data = File.ReadAllBytes(file); } catch (Exception ex) { _log(Loc.F("skip_read", file, ex.Message)); return false; }
            byte[] outData; string token, before, after; bool wasAlready;
            bool changed = TryStamp(data, Path.GetFileName(file), tagSource, canary, holder, year,
                                    out outData, out token, out before, out after, out wasAlready);
            if (!changed) return false;
            try { File.WriteAllBytes(file, outData); }
            catch (Exception ex) { _log(Loc.F("write_fail", file, ex.Message)); return false; }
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
            sb.Append("  \"tool\": \"MITNA Seal Machine 1.1\",\n");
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
        CheckBox chkInPlace, chkSignals;
        Button btnFiles, btnFolder, btnOpen;
        Font fBrand, fApp, fSub, fHolder, fHint, fCheck, fBtn, fBig, fDropSub, fDropClick, fLog, fLabel, fBox;

        string lastOutput = null;
        bool busy = false;
        bool hot = false;
        bool sitePlaceholder = true;

        // 极度简约黑白配色（无 logo、无彩色、无描边）
        static readonly Color Bg = Color.FromArgb(255, 255, 255);
        static readonly Color PanelBg = Color.FromArgb(244, 244, 244);
        static readonly Color PanelHot = Color.FromArgb(230, 230, 230);
        static readonly Color Accent = Color.Black;
        static readonly Color OnAccent = Color.White;
        static readonly Color TextCol = Color.FromArgb(17, 17, 17);
        static readonly Color Muted = Color.FromArgb(120, 120, 120);
        static readonly Color InputBg = Color.White;
        static readonly Color BtnBg = Color.FromArgb(238, 238, 238);
        static readonly Color BtnHover = Color.FromArgb(224, 224, 224);
        static readonly Color BtnDown = Color.FromArgb(210, 210, 210);
        static readonly Color LogBg = Color.FromArgb(246, 246, 246);
        static readonly Color LogText = Color.FromArgb(64, 64, 64);

        public MainForm()
        {
            string appName = Loc.S("app");
            string sub1 = Loc.S("sub1");
            string sub2 = Loc.S("sub2");
            string sHolder = Loc.S("holder");
            string sHolderHint = Loc.S("holder_hint");
            string sSite = Loc.S("site");
            string sSitePh = Loc.S("site_ph");
            string sChkInPlace = Loc.S("chk_inplace");
            string sChkSignals = Loc.S("chk_signals");
            string sBtnFiles = Loc.S("btn_files");
            string sBtnFolder = Loc.S("btn_folder");
            string sBtnOpen = Loc.S("btn_open");
            string sLog = Loc.S("log");

            Text = Loc.S("win");
            ClientSize = new Size(620, 664);
            BackColor = Bg;
            ForeColor = TextCol;
            Font = new Font(Loc.UiFamily, 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            if (Loc.Rtl) { RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; }
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            fBrand = Fonts.Ui("MITNA", 23f, FontStyle.Bold);
            fApp = Fonts.Ui(appName, 12.5f, FontStyle.Bold);
            fSub = new Font(Loc.UiFamily, 9f);
            fLabel = new Font(Loc.UiFamily, 9.5f);
            fHolder = new Font(Loc.UiFamily, 9.5f);
            fHint = new Font(Loc.UiFamily, 8.5f);
            fCheck = new Font(Loc.UiFamily, 9.5f);
            fBtn = new Font(Loc.UiFamily, 9.5f, FontStyle.Bold);
            // 文本框用系统已安装字体对象（不用名字查找，避免原生 EDIT 控件拿到内嵌的 Lexend Zetta 导致字太宽被截断）
            fBox = new Font(Program.InstalledFamily(Loc.UiFamily), 9.5f);
            fLog = new Font(Program.InstalledFamily(Loc.UiFamily), 9f);
            fBig = Fonts.Ui(Loc.S("drop_main"), 20f, FontStyle.Bold);
            fDropSub = Fonts.Ui(Loc.S("drop_sub"), 10f, FontStyle.Regular);
            fDropClick = Fonts.Ui(Loc.S("drop_click"), 9f, FontStyle.Regular);

            Label lblBrand = new Label();
            lblBrand.Text = "MITNA";
            lblBrand.Font = fBrand;
            lblBrand.ForeColor = TextCol;
            lblBrand.AutoSize = true;
            lblBrand.Location = new Point(28, 14);
            Controls.Add(lblBrand);

            Label lblApp = new Label();
            lblApp.Text = appName;
            lblApp.Font = fApp;
            lblApp.ForeColor = TextCol;
            lblApp.AutoSize = true;
            lblApp.Location = new Point(30, 52);
            Controls.Add(lblApp);

            Label lblSub1 = new Label();
            lblSub1.Text = sub1;
            lblSub1.Font = fSub;
            lblSub1.ForeColor = Muted;
            lblSub1.AutoSize = true;
            lblSub1.Location = new Point(30, 79);
            Controls.Add(lblSub1);

            Label lblSub2 = new Label();
            lblSub2.Text = sub2;
            lblSub2.Font = fSub;
            lblSub2.ForeColor = Muted;
            lblSub2.AutoSize = true;
            lblSub2.Location = new Point(30, 97);
            Controls.Add(lblSub2);

            dropPanel = new Panel();
            dropPanel.Location = new Point(28, 128);
            dropPanel.Size = new Size(564, 192);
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

            Label lblHolder = new Label();
            lblHolder.Text = sHolder;
            lblHolder.Font = fLabel;
            lblHolder.ForeColor = TextCol;
            lblHolder.AutoSize = true;
            lblHolder.Location = new Point(30, 338);
            Controls.Add(lblHolder);

            txtHolder = MakeTextBox(126, 334, 206);
            txtHolder.Text = "username-xusir";
            Controls.Add(txtHolder);

            Label lh = new Label();
            lh.Text = sHolderHint;
            lh.Font = fHint;
            lh.ForeColor = Muted;
            lh.AutoSize = true;
            lh.Location = new Point(336, 339);
            Controls.Add(lh);

            Label lblSite = new Label();
            lblSite.Text = sSite;
            lblSite.Font = fLabel;
            lblSite.ForeColor = TextCol;
            lblSite.AutoSize = true;
            lblSite.Location = new Point(30, 376);
            Controls.Add(lblSite);

            txtSite = MakeTextBox(126, 372, 416);
            txtSite.Text = sSitePh;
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
                    txtSite.Text = sSitePh;
                    txtSite.ForeColor = Muted;
                }
            };
            Controls.Add(txtSite);

            chkInPlace = MakeCheck(sChkInPlace, 30, 408);
            Controls.Add(chkInPlace);
            chkSignals = MakeCheck(sChkSignals, 30, 436);
            chkSignals.Checked = true;
            Controls.Add(chkSignals);

            btnFiles = MakeButton(sBtnFiles, 28, 472, 142, 38, false);
            btnFiles.Click += delegate { if (!busy) PickFiles(); };
            Controls.Add(btnFiles);

            btnFolder = MakeButton(sBtnFolder, 178, 472, 152, 38, false);
            btnFolder.Click += delegate { if (!busy) PickFolder(); };
            Controls.Add(btnFolder);

            btnOpen = MakeButton(sBtnOpen, 406, 472, 186, 38, true);
            btnOpen.Click += delegate { OpenOutput(); };
            Controls.Add(btnOpen);
            RefreshOpenBtn();

            Label lblLog = new Label();
            lblLog.Text = sLog;
            lblLog.Font = fHint;
            lblLog.ForeColor = Muted;
            lblLog.AutoSize = true;
            lblLog.Location = new Point(30, 524);
            Controls.Add(lblLog);

            txtLog = new TextBox();
            txtLog.Location = new Point(30, 546);
            txtLog.Size = new Size(562, 96);
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.BackColor = LogBg;
            txtLog.ForeColor = LogText;
            txtLog.Font = fLog;
            Controls.Add(txtLog);
        }

        void RefreshOpenBtn()
        {
            bool on = !string.IsNullOrEmpty(lastOutput) && !busy;
            btnOpen.Enabled = on;
            btnOpen.BackColor = on ? Color.Black : Color.FromArgb(232, 232, 232);
            btnOpen.ForeColor = on ? Color.White : Color.FromArgb(160, 160, 160);
        }

        TextBox MakeTextBox(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.Location = new Point(x, y);
            t.Size = new Size(w, 26);
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = InputBg;
            t.ForeColor = TextCol;
            t.Font = fBox;
            return t;
        }

        CheckBox MakeCheck(string text, int x, int y)
        {
            CheckBox c = new MonoCheck();
            c.Text = text;
            c.Location = new Point(x, y);
            c.AutoSize = false;
            c.Size = new Size(562, 24);
            c.ForeColor = TextCol;
            c.BackColor = Bg;
            c.FlatStyle = FlatStyle.Flat;
            c.FlatAppearance.BorderSize = 0;
            c.FlatAppearance.CheckedBackColor = Bg;
            c.FlatAppearance.MouseOverBackColor = Bg;
            c.FlatAppearance.MouseDownBackColor = Bg;
            c.Font = fCheck;
            c.Cursor = Cursors.Hand;
            return c;
        }

        // 纯黑白自绘复选框：黑底白勾 / 空心方框，不跟随系统主题色
        class MonoCheck : CheckBox
        {
            protected override void OnPaint(PaintEventArgs pe)
            {
                Graphics g = pe.Graphics;
                g.Clear(Bg);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle box = new Rectangle(1, (Height - 15) / 2, 15, 15);
                using (GraphicsPath gp = RoundRect(box, 4))
                {
                    if (Checked)
                    {
                        using (SolidBrush b = new SolidBrush(Color.Black)) g.FillPath(b, gp);
                        using (Pen p = new Pen(Color.White, 1.9f))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                            g.DrawLines(p, new PointF[] {
                                new PointF(box.X + 3.4f, box.Y + 7.6f),
                                new PointF(box.X + 6.6f, box.Y + 10.8f),
                                new PointF(box.X + 11.6f, box.Y + 4.6f) });
                        }
                    }
                    else
                    {
                        using (Pen p = new Pen(Color.FromArgb(165, 165, 165), 1.3f)) g.DrawPath(p, gp);
                    }
                }
                Rectangle tr = new Rectangle(24, 0, Width - 24, Height);
                TextRenderer.DrawText(g, Text, Font, tr, Enabled ? TextCol : Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }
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
            b.ForeColor = primary ? OnAccent : TextCol;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(45, 45, 45) : BtnHover;
            b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(70, 70, 70) : BtnDown;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            // 药丸形状：圆角半径 = 高度的一半，无描边
            using (GraphicsPath gp = RoundRect(new Rectangle(0, 0, w, h), h / 2))
                b.Region = new Region(gp);
            return b;
        }

        // ── 拖放区域绘制 ──

        void DropPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Bg);

            // 浅灰圆角面板，无描边
            Rectangle pr = new Rectangle(0, 0, dropPanel.Width - 1, dropPanel.Height - 1);
            using (GraphicsPath panelPath = RoundRect(pr, 18))
            using (SolidBrush fill = new SolidBrush(hot ? PanelHot : PanelBg))
                g.FillPath(fill, panelPath);

            TextFormatFlags baseFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            if (Loc.Rtl) baseFlags |= TextFormatFlags.RightToLeft;
            int w = dropPanel.Width;
            Rectangle r1 = new Rectangle(0, 36, w, 42);
            Rectangle r2 = new Rectangle(0, 92, w, 26);
            Rectangle r3 = new Rectangle(0, 128, w, 26);
            TextRenderer.DrawText(g, Loc.S("drop_main"), fBig, r1, TextCol, baseFlags);
            TextRenderer.DrawText(g, Loc.S("drop_sub"), fDropSub, r2, Muted, baseFlags);
            TextRenderer.DrawText(g, Loc.S("drop_click"), fDropClick, r3, TextCol, baseFlags);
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
            if (busy) { AppendLog(Loc.S("busy")); return; }
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0) StartWork(files);
        }

        // ── 选择器 ──

        void PickFiles()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = Loc.S("dlg_files");
                d.Multiselect = true;
                d.Filter = Loc.S("filter");
                if (d.ShowDialog(this) == DialogResult.OK) StartWork(d.FileNames);
            }
        }

        void PickFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = Loc.S("dlg_folder");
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
            catch (Exception ex) { AppendLog(Loc.F("open_fail", ex.Message)); }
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
            AppendLog(Loc.F("start", paths.Length));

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
                        AppendLog(inPlace ? Loc.F("done_inplace", outPath) : Loc.F("done_zip", outPath));
                        busy = false;
                        SetBusyUi(false);
                        RefreshOpenBtn();
                    });
                }
                catch (Exception ex)
                {
                    Post(delegate
                    {
                        AppendLog(Loc.F("err", ex.Message));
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
            RefreshOpenBtn();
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