using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

internal static class MangaMeeyaLauncher
{
    private static string Root { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar); } }
    private static string AppDir { get { return Path.Combine(Root, "app"); } }
    private static string AppExe { get { return Path.Combine(AppDir, "MangaMeeya7.exe"); } }
    private static string CacheDir { get { return Path.Combine(Root, "compat-cache"); } }
    private static string MagickExe { get { return Path.Combine(Root, "runtime", "imagemagick", "magick.exe"); } }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, uint bufferLength);
    [DllImport("shlwapi.dll", CharSet=CharSet.Unicode)]
    private static extern int StrCmpLogicalW(string a, string b);

    private static readonly HashSet<string> ArchiveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { ".zip", ".cbz", ".rar", ".cbr", ".7z", ".cb7", ".tar", ".cbt" };
    private static readonly HashSet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".avif", ".bmp", ".dds", ".dib", ".dng", ".exr", ".gif", ".heic", ".heif", ".ico", ".j2c", ".j2k",
        ".jfif", ".jp2", ".jpe", ".jpeg", ".jpg", ".jxl", ".miff", ".mng", ".pcx", ".png", ".psb", ".psd",
        ".qoi", ".svg", ".svgz", ".tga", ".tif", ".tiff", ".webp", ".wmf"
    };

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            RequireFile(AppExe, "MangaMeeya executable");
            var mapped = new List<string>();
            foreach (string arg in args) mapped.Add(PrepareInput(Path.GetFullPath(arg)));
            var psi = new ProcessStartInfo { FileName = AppExe, WorkingDirectory = AppDir, UseShellExecute = false, Arguments = JoinArguments(mapped) };
            Process process = Process.Start(psi);
            if (args.Length == 1) StartBoundGifFileNavigation(process, Path.GetFullPath(args[0]));
            TranslateHardCodedWindowTitles(process, false);
            return 0;
        }
        catch (Exception ex)
        {
            Directory.CreateDirectory(Path.Combine(Root, "compat"));
            File.AppendAllText(Path.Combine(Root, "compat", "launcher-errors.log"), DateTime.Now.ToString("o") + " " + ex + Environment.NewLine, Encoding.UTF8);
            return 1;
        }
    }

    private static void RequireFile(string path, string label)
    {
        if (!File.Exists(path)) throw new FileNotFoundException(label + " was not found", path);
    }

    private static string PrepareInput(string path)
    {
        if (Directory.Exists(path)) return ToLegacyCompatiblePath(path);
        if (!File.Exists(path)) throw new FileNotFoundException("Input path was not found", path);
        string extension = Path.GetExtension(path);
        if (extension.Equals(".gif", StringComparison.OrdinalIgnoreCase) || ArchiveExtensions.Contains(extension))
            return ToLegacyCompatiblePath(path);
        if (extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return NormalizeDocument(path);
        if (ImageExtensions.Contains(extension)) return NormalizeImage(path);
        throw new NotSupportedException("Unsupported input type: " + extension);
    }

    private static string ToLegacyCompatiblePath(string path)
    {
        var buffer = new StringBuilder(32768);
        uint length = GetShortPathName(path, buffer, (uint)buffer.Capacity);
        return length > 0 && length < buffer.Capacity ? buffer.ToString() : path;
    }

    private static string NormalizeImage(string source)
    {
        string dir = CacheFor(source, "image");
        if (IsComplete(dir)) return dir;
        Recreate(dir);
        ConvertWithMagick(source, Path.Combine(dir, "page-%06d.png"));
        RequirePages(dir, source);
        Complete(dir, source);
        return dir;
    }

    private static string NormalizeDocument(string source)
    {
        string dir = CacheFor(source, "document");
        if (IsComplete(dir)) return dir;
        Recreate(dir);
        ConvertWithMagick(source, Path.Combine(dir, "page-%06d.png"));
        RequirePages(dir, source);
        Complete(dir, source);
        return dir;
    }

    private static int ConvertWithMagick(string source, string outputPattern, int pageBase = 0)
    {
        string outputDir = Path.GetDirectoryName(outputPattern);
        Directory.CreateDirectory(outputDir);
        string prefix = Path.GetFileName(outputPattern).Split('%')[0];
        var args = new List<string> { source, "-auto-orient", "-coalesce", "-background", "white", "-alpha", "on", "-colorspace", "sRGB", "-strip", "-resize", "20000x20000>", "-depth", "8", "-define", "png:color-type=6", outputPattern };
        Run(MagickExe, args, Root, 300000);
        int produced = Directory.GetFiles(outputDir, prefix + "*.png").Length;
        if (produced == 0) throw new InvalidDataException("Image conversion produced no pages: " + source);
        return pageBase + produced;
    }

    private static void RenumberPages(string dir)
    {
        string[] files = Directory.GetFiles(dir, "page-*.*");
        Array.Sort(files, NaturalCompare);
        var temporary = new List<string>();
        var extensions = new List<string>();
        for (int i = 0; i < files.Length; i++)
        {
            extensions.Add(Path.GetExtension(files[i]).ToLowerInvariant());
            string temp = Path.Combine(dir, "renumber-" + i.ToString("D8") + ".tmp");
            File.Move(files[i], temp);
            temporary.Add(temp);
        }
        for (int i = 0; i < temporary.Count; i++)
            File.Move(temporary[i], Path.Combine(dir, "page-" + i.ToString("D6") + extensions[i]));
    }

    private static string CacheFor(string source, string kind)
    {
        var info = new FileInfo(source);
        string signature = source + "|" + kind + "|" + info.LastWriteTimeUtc.Ticks + "|" + info.Length + "|pipeline-v7-complete-gif-stream";
        return Path.Combine(CacheDir, Hash(signature).Substring(0, 20));
    }

    private static bool IsComplete(string dir) { return File.Exists(Path.Combine(dir, ".complete")); }
    private static void Complete(string dir, string source) { File.WriteAllText(Path.Combine(dir, ".complete"), source, Encoding.UTF8); }
    private static void Recreate(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); }
    private static void RequirePages(string dir, string source) { if (Directory.GetFiles(dir, "page-*.*").Length == 0) throw new InvalidDataException("No supported pages found: " + source); }

    private static void Run(string exe, IEnumerable<string> args, string workingDirectory, int timeoutMs)
    {
        var psi = new ProcessStartInfo { FileName = exe, Arguments = JoinArguments(args), WorkingDirectory = workingDirectory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        string ghostscriptBin = Path.Combine(Root, "runtime", "ghostscript", "bin");
        if (Directory.Exists(ghostscriptBin))
        {
            string currentPath = psi.EnvironmentVariables["PATH"] ?? Environment.GetEnvironmentVariable("PATH") ?? "";
            psi.EnvironmentVariables["PATH"] = ghostscriptBin + Path.PathSeparator + currentPath;
            psi.EnvironmentVariables["MAGICK_GHOSTSCRIPT_PATH"] = ghostscriptBin;
        }
        using (Process p = Process.Start(psi))
        {
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch {} throw new TimeoutException(Path.GetFileName(exe) + " timed out"); }
            if (p.ExitCode != 0) throw new InvalidOperationException(Path.GetFileName(exe) + " failed with exit code " + p.ExitCode + Environment.NewLine + stdout + Environment.NewLine + stderr);
        }
    }

    private static int NaturalCompare(string a, string b)
    {
        return StrCmpLogicalW(a, b);
    }

    private static string Hash(string text)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    private static string JoinArguments(IEnumerable<string> values)
    {
        var output = new StringBuilder();
        foreach (string value in values)
        {
            if (output.Length > 0) output.Append(' ');
            output.Append(Quote(value));
        }
        return output.ToString();
    }

    private static string Quote(string value)
    {
        if (value.Length == 0) return "\"\"";
        var sb = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in value)
        {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') { sb.Append('\\', slashes * 2 + 1).Append('"'); slashes = 0; continue; }
            sb.Append('\\', slashes).Append(c); slashes = 0;
        }
        sb.Append('\\', slashes * 2).Append('"');
        return sb.ToString();
    }

    private static readonly Dictionary<string, string> ExactUiTranslations = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { "Options", "环境设置" }, { "Options ", "环境设置" }, { "Error", "错误" }, { "Error ", "错误" },
        { "Warning", "警告" }, { "Information", "信息" }, { "Confirm", "确认" }, { "HELP", "帮助" },
        { "File", "文件" }, { "File    ", "文件" }, { "Page", "页面" }, { "Page  ", "页面" }, { "Pages     ", "页面" },
        { "Open File     ", "打开文件" }, { "Open Folder   ", "打开文件夹" }, { "OpenURL", "打开网址" },
        { "Open List... ", "打开列表..." }, { "Add File    ", "添加文件" }, { "Add a file list   ", "添加文件列表" },
        { "Create new filelist   ", "新建文件列表" }, { "File list     ", "文件列表" }, { "Filename is Empty ", "文件名为空" },
        { "File rename error   ", "文件重命名错误" }, { "File output error ", "文件输出错误" },
        { "File Type     ", "文件类型" }, { "File type     ", "文件类型" }, { "File size     ", "文件大小" },
        { "System Folder    ", "系统文件夹" }, { "Receiving file", "正在接收文件" }, { "Images in clipboard (%d)", "剪贴板中的图片（%d）" },
        { "Filename  ", "文件名" }, { "Size of file  ", "文件大小" }, { "Size in Cache   ", "缓存大小" },
        { "Config files", "配置文件" }, { "Save error occurred         ", "保存时发生错误" },
        { "An error occurred during saving ", "保存时发生错误" }, { " An error occurred during loading   ", "加载时发生错误" },
        { "Image Files Save", "保存图片文件" }, { "JPEG File   ", "JPEG 文件" }, { "PNG File   ", "PNG 文件" },
        { "BMP File   ", "BMP 文件" }, { "GIF File   ", "GIF 文件" }, { "JPEG2000 File   ", "JPEG 2000 文件" },
        { "Open with ext. prog ", "用外部程序打开" }, { "Thumbs (ALL files)", "缩略图（所有文件）" },
        { "Export config file...   ", "导出配置文件..." }, { "Import config file... ", "导入配置文件..." },
        { "Swap Left&Right images", "交换左右图片" }, { "Go to prev. subfolder ", "转到上一个子文件夹" },
        { "Go to next subfolder  ", "转到下一个子文件夹" }, { "Go to prev. folder", "转到上一个文件夹" },
        { "Go to next folder ", "转到下一个文件夹" }, { "Foldertree sidebar", "文件夹树侧栏" },
        { "Fit window to image ", "窗口适合图片" }, { "Page Setup", "页面设置" }, { "Change Page(&P)..", "更改页面(&P)..." },
        { "Show/hide page numbers", "显示/隐藏页码" }, { "Page range", "页面范围" }, { "Cover Page", "封面" },
        { "Read config file    ", "读取配置文件" }, { "Save config file", "保存配置文件" },
        { "There are no files that match criteria", "没有符合条件的文件" }, { "No files that match the criteria  ", "没有符合条件的文件" },
        { "All file formats(*.*)", "所有文件格式 (*.*)" }, { "Error starting ext. App.", "启动外部程序失败" },
        { "Cannot read image data from file", "无法从文件读取图片数据" }, { "DELETE Folder/Archive...", "删除文件夹/压缩包..." },
        { "Read subfolders as well?      ", "是否同时读取子文件夹？" }, { "Open Mangameeya   ", "用 MangaMeeya 打开" },
        { "File conv. start", "开始转换文件" }, { "File output done \"", "文件输出完成：\"" },
        { "File output error\"", "文件输出错误：\"" }, { "File creation err\"", "创建文件失败：\"" }
    };

    private static readonly KeyValuePair<string, string>[] PrefixUiTranslations = new []
    {
        new KeyValuePair<string,string>("Error starting ext. App.", "启动外部程序失败"),
        new KeyValuePair<string,string>("Internal Server Error(", "服务器内部错误("),
        new KeyValuePair<string,string>("Time taken to process Filtering ", "滤镜处理耗时 "),
        new KeyValuePair<string,string>("Image Input : ", "输入图片："),
        new KeyValuePair<string,string>("Image output: ", "输出图片："),
        new KeyValuePair<string,string>("insufficient memory or insufficient system resources.", "内存或系统资源不足。"),
        new KeyValuePair<string,string>("jp2.dll cant find it.", "未找到 jp2.dll。"),
        new KeyValuePair<string,string>("An error occurred", "发生错误"),
        new KeyValuePair<string,string>("File output", "文件输出"),
        new KeyValuePair<string,string>("Save error", "保存错误")
    };

    private static bool ContainsGifInput(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            if (File.Exists(path) && Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase)) return true;
            if (Directory.Exists(path) && Directory.GetFiles(path, "*.gif", SearchOption.AllDirectories).Length > 0) return true;
        }
        return false;
    }

    private const int WhMouseLl = 14;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int GaRoot = 2;
    private const uint PmRemove = 0x0001;
    private static Process boundGifProcess;
    private static int boundGifProcessId;
    private static string[] boundGifFiles;
    private static string boundGifCurrentPath;
    private static int boundGifLeftSingle;
    private static int boundGifRightSingle;
    private static int boundGifLeftDouble;
    private static int boundGifRightDouble;
    private static int boundGifBusy;
    private static int boundGifPendingDirection;
    private static POINT boundGifLeftDownPoint;
    private static POINT boundGifRightDownPoint;
    private static uint boundGifLeftDownTime;
    private static uint boundGifRightDownTime;
    private static bool boundGifLeftDownInViewer;
    private static bool boundGifRightDownInViewer;
    private static IntPtr boundGifMouseHook;
    private static LowLevelMouseProc boundGifMouseProc;
    private static RECT boundGifViewerRect;
    private static bool boundGifViewerRectValid;
    private static DateTime boundGifIniWriteTimeUtc = DateTime.MinValue;
    private static readonly object BoundGifLock = new object();

    private static void StartBoundGifFileNavigation(Process process, string sourcePath)
    {
        if (!File.Exists(sourcePath) || !Path.GetExtension(sourcePath).Equals(".gif", StringComparison.OrdinalIgnoreCase)) return;
        var files = new List<string>();
        foreach (string file in Directory.GetFiles(Path.GetDirectoryName(sourcePath)))
            if (ImageExtensions.Contains(Path.GetExtension(file))) files.Add(Path.GetFullPath(file));
        files.Sort(delegate(string left, string right) { return StrCmpLogicalW(Path.GetFileName(left), Path.GetFileName(right)); });
        if (files.Count < 2) return;

        boundGifProcess = process;
        boundGifProcessId = process.Id;
        boundGifFiles = files.ToArray();
        boundGifCurrentPath = Path.GetFullPath(sourcePath);
        RefreshBoundGifMouseBindings();
        Thread thread = new Thread(delegate()
        {
            SetThreadDpiAwarenessContext((IntPtr)(-4));
            boundGifMouseProc = BoundGifMouseProc;
            boundGifMouseHook = SetWindowsHookEx(WhMouseLl, boundGifMouseProc, IntPtr.Zero, 0);
            DateTime nextRefresh = DateTime.MinValue;
            try
            {
                MSG message;
                while (!process.HasExited)
                {
                    while (PeekMessage(out message, IntPtr.Zero, 0, 0, PmRemove))
                    {
                        TranslateMessage(ref message);
                        DispatchMessage(ref message);
                    }
                    if (DateTime.UtcNow >= nextRefresh)
                    {
                        process.Refresh();
                        RefreshBoundGifMouseBindingsIfChanged();
                        SyncBoundGifCurrentPathFromTitle(process);
                        RefreshBoundGifViewerRect(process);
                        nextRefresh = DateTime.UtcNow.AddMilliseconds(750);
                    }
                    Thread.Sleep(40);
                }
            }
            finally
            {
                if (boundGifMouseHook != IntPtr.Zero) UnhookWindowsHookEx(boundGifMouseHook);
                boundGifMouseHook = IntPtr.Zero;
            }
        });
        thread.IsBackground = true;
        thread.Name = "MangaMeeya bound GIF file navigation";
        thread.Start();
    }

    private static bool HasBoundGifViewer(Process process)
    {
        return RefreshBoundGifViewerRect(process);
    }

    private static bool RefreshBoundGifViewerRect(Process process)
    {
        try
        {
            process.Refresh();
            IntPtr main = process.MainWindowHandle;
            if (main == IntPtr.Zero) return false;
            bool found = false;
            RECT latest = new RECT();
            EnumChildWindows(main, delegate(IntPtr child, IntPtr ignored)
            {
                RECT rect;
                if (String.Equals(GetClassNameText(child), "Viewer_View", StringComparison.Ordinal) && GetWindowRect(child, out rect) && rect.Right > rect.Left && rect.Bottom > rect.Top)
                {
                    latest = rect;
                    found = true;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            if (found)
            {
                boundGifViewerRect = latest;
                boundGifViewerRectValid = true;
            }
            return found;
        }
        catch { return false; }
    }

    private static void SyncBoundGifCurrentPathFromTitle(Process process)
    {
        try
        {
            process.Refresh();
            string title = GetText(process.MainWindowHandle);
            foreach (string file in boundGifFiles)
            {
                if (title.IndexOf(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lock (BoundGifLock) boundGifCurrentPath = file;
                    return;
                }
            }
        }
        catch { }
    }

    private static void RefreshBoundGifMouseBindingsIfChanged()
    {
        try
        {
            string ini = Path.Combine(AppDir, "MangaMeeya.ini");
            DateTime writeTime = File.GetLastWriteTimeUtc(ini);
            if (writeTime == boundGifIniWriteTimeUtc) return;
            RefreshBoundGifMouseBindings();
            boundGifIniWriteTimeUtc = writeTime;
        }
        catch { }
    }

    private static void RefreshBoundGifMouseBindings()
    {
        int leftSingle = 0, rightSingle = 0, leftDouble = 0, rightDouble = 0;
        bool section = false;
        try
        {
            foreach (string raw in File.ReadAllLines(Path.Combine(AppDir, "MangaMeeya.ini")))
            {
                string line = raw.Trim();
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    section = line.Equals("[MouseKeyConfig]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!section) continue;
                int value;
                if (line.StartsWith("Button_1_1=", StringComparison.OrdinalIgnoreCase) && Int32.TryParse(line.Substring(11), out value)) leftSingle = value;
                else if (line.StartsWith("Button_2_1=", StringComparison.OrdinalIgnoreCase) && Int32.TryParse(line.Substring(11), out value)) rightSingle = value;
                else if (line.StartsWith("Button_1_2=", StringComparison.OrdinalIgnoreCase) && Int32.TryParse(line.Substring(11), out value)) leftDouble = value;
                else if (line.StartsWith("Button_2_2=", StringComparison.OrdinalIgnoreCase) && Int32.TryParse(line.Substring(11), out value)) rightDouble = value;
            }
        }
        catch { }
        boundGifLeftSingle = leftSingle;
        boundGifRightSingle = rightSingle;
        boundGifLeftDouble = leftDouble;
        boundGifRightDouble = rightDouble;
    }

    private static IntPtr BoundGifMouseProc(int code, IntPtr message, IntPtr data)
    {
        try
        {
            if (code >= 0)
            {
                int mouseMessage = message.ToInt32();
                MSLLHOOKSTRUCT mouse = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(data, typeof(MSLLHOOKSTRUCT));
                if (mouseMessage == WmLButtonDown)
                {
                    boundGifLeftDownPoint = mouse.Point;
                    boundGifLeftDownTime = mouse.Time;
                    boundGifLeftDownInViewer = boundGifLeftSingle == 1 && boundGifLeftDouble == 0 && IsBoundGifViewerEvent(data);
                }
                else if (mouseMessage == WmRButtonDown)
                {
                    boundGifRightDownPoint = mouse.Point;
                    boundGifRightDownTime = mouse.Time;
                    boundGifRightDownInViewer = boundGifRightSingle == 2 && boundGifRightDouble == 0 && IsBoundGifViewerEvent(data);
                }
                else
                {
                    bool forward = mouseMessage == WmLButtonUp && boundGifLeftDownInViewer && boundGifLeftSingle == 1 && boundGifLeftDouble == 0 && IsBoundGifShortClick(boundGifLeftDownPoint, boundGifLeftDownTime, mouse);
                    bool backward = mouseMessage == WmRButtonUp && boundGifRightDownInViewer && boundGifRightSingle == 2 && boundGifRightDouble == 0 && IsBoundGifShortClick(boundGifRightDownPoint, boundGifRightDownTime, mouse);
                    if (mouseMessage == WmLButtonUp) boundGifLeftDownInViewer = false;
                    if (mouseMessage == WmRButtonUp) boundGifRightDownInViewer = false;
                    if (forward || backward) QueueBoundGifNavigation(forward ? 1 : -1);
                }
            }
        }
        catch { }
        return CallNextHookEx(boundGifMouseHook, code, message, data);
    }

    private static void QueueBoundGifNavigation(int direction)
    {
        SyncBoundGifCurrentPathFromTitle(boundGifProcess);
        if (Interlocked.CompareExchange(ref boundGifBusy, 1, 0) != 0)
        {
            Interlocked.Exchange(ref boundGifPendingDirection, direction);
            return;
        }
        string adjacent = GetBoundGifAdjacentPath(direction);
        if (String.IsNullOrEmpty(adjacent))
        {
            Interlocked.Exchange(ref boundGifBusy, 0);
            return;
        }
        ThreadPool.QueueUserWorkItem(delegate { OpenBoundGifAdjacentFile(adjacent); });
    }

    private static bool IsBoundGifShortClick(POINT downPoint, uint downTime, MSLLHOOKSTRUCT up)
    {
        long dx = (long)up.Point.X - downPoint.X;
        long dy = (long)up.Point.Y - downPoint.Y;
        return dx * dx + dy * dy <= 36 && up.Time - downTime < 300;
    }

    private static bool IsBoundGifViewerEvent(IntPtr data)
    {
        if (boundGifProcess == null || boundGifProcess.HasExited || !boundGifViewerRectValid) return false;
        MSLLHOOKSTRUCT mouse = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(data, typeof(MSLLHOOKSTRUCT));
        RECT rect = boundGifViewerRect;
        if (mouse.Point.X < rect.Left || mouse.Point.X >= rect.Right || mouse.Point.Y < rect.Top || mouse.Point.Y >= rect.Bottom) return false;
        boundGifProcess.Refresh();
        IntPtr root = boundGifProcess.MainWindowHandle;
        if (root == IntPtr.Zero) return false;
        string current;
        lock (BoundGifLock) current = boundGifCurrentPath;
        return Path.GetExtension(current).Equals(".gif", StringComparison.OrdinalIgnoreCase) &&
               GetText(root).IndexOf(Path.GetFileName(current), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string GetBoundGifAdjacentPath(int direction)
    {
        lock (BoundGifLock)
        {
            int current = Array.FindIndex(boundGifFiles, delegate(string file) { return String.Equals(file, boundGifCurrentPath, StringComparison.OrdinalIgnoreCase); });
            if (current < 0) return null;
            return boundGifFiles[(current + direction + boundGifFiles.Length) % boundGifFiles.Length];
        }
    }

    private static void OpenBoundGifAdjacentFile(string adjacent)
    {
        try
        {
            Process relay = Process.Start(new ProcessStartInfo { FileName = AppExe, WorkingDirectory = AppDir, UseShellExecute = false, Arguments = Quote(ToLegacyCompatiblePath(adjacent)) });
            if (relay != null) relay.Dispose();
            DateTime deadline = DateTime.UtcNow.AddSeconds(4);
            while (!boundGifProcess.HasExited && DateTime.UtcNow < deadline)
            {
                boundGifProcess.Refresh();
                if (GetText(boundGifProcess.MainWindowHandle).IndexOf(Path.GetFileName(adjacent), StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lock (BoundGifLock) boundGifCurrentPath = adjacent;
                    RefreshBoundGifViewerRect(boundGifProcess);
                    return;
                }
                Thread.Sleep(30);
            }
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref boundGifBusy, 0);
            int pending = Interlocked.Exchange(ref boundGifPendingDirection, 0);
            if (pending != 0) QueueBoundGifNavigation(pending);
        }
    }

    private static string GetClassNameText(IntPtr window)
    {
        StringBuilder text = new StringBuilder(128);
        GetClassName(window, text, text.Capacity);
        return text.ToString();
    }

    private static bool TranslateHardCodedWindowTitles(Process process, bool autoPlayGif)
    {
        bool gifReadFailed = false;
        DateTime blankGifFailureAfter = DateTime.UtcNow.AddMilliseconds(1800);
        while (!process.HasExited)
        {
            EnumWindows(delegate(IntPtr h, IntPtr p) {
                uint id; GetWindowThreadProcessId(h, out id);
                if (id == process.Id)
                {
                    if (IsGifReadErrorText(GetText(h))) gifReadFailed = true;
                    EnumChildWindows(h, delegate(IntPtr child, IntPtr ignored) {
                        if (IsGifReadErrorText(GetText(child))) gifReadFailed = true;
                        TranslateWindowText(child);
                        return true;
                    }, IntPtr.Zero);
                    TranslateWindowText(h);
                    RepairLegacyDialogLayout(h);
                }
                return true;
            }, IntPtr.Zero);
            process.Refresh();
            if (autoPlayGif && DateTime.UtcNow >= blankGifFailureAfter && process.MainWindowHandle != IntPtr.Zero)
            {
                string mainTitle = GetText(process.MainWindowHandle);
                if (mainTitle.IndexOf("Scale=0%", StringComparison.OrdinalIgnoreCase) >= 0) gifReadFailed = true;
            }
            if (gifReadFailed)
            {
                try { process.Kill(); } catch {}
                process.WaitForExit(3000);
                return true;
            }

            System.Threading.Thread.Sleep(150);
            process.Refresh();
        }
        return false;
    }

    private static bool IsGifReadErrorText(string text)
    {
        if (String.IsNullOrEmpty(text)) return false;
        return text.IndexOf("Cannot read image data from file", StringComparison.OrdinalIgnoreCase) >= 0 ||
               text.IndexOf("无法从文件读取图片数据", StringComparison.Ordinal) >= 0;
    }

    private static void TranslateWindowText(IntPtr h)
    {
        string current = GetText(h);
        if (String.IsNullOrEmpty(current)) return;
        string translated;
        if (ExactUiTranslations.TryGetValue(current, out translated)) { SetWindowText(h, translated); return; }
        foreach (KeyValuePair<string,string> pair in PrefixUiTranslations)
        {
            if (current.StartsWith(pair.Key, StringComparison.Ordinal))
            {
                SetWindowText(h, pair.Value + current.Substring(pair.Key.Length));
                return;
            }
        }
    }

    private static void RepairLegacyDialogLayout(IntPtr h)
    {
        string title = GetText(h).Trim();
        RECT client;
        if (!GetClientRect(h, out client)) return;
        int clientWidth = client.Right - client.Left;
        int clientHeight = client.Bottom - client.Top;
        if (title == "环境设置" || title == "Options")
        {
            // Four 88 px buttons with 7 px gaps, right-aligned inside the legacy fixed client area.
            int x = clientWidth - (88 * 4 + 7 * 3);
            int y = clientHeight - 42;
            PlaceChild(h, 1, x, y, 88, 30);
            PlaceChild(h, 2, x + 95, y, 88, 30);
            PlaceChild(h, 12321, x + 189, y, 88, 30);
            PlaceChild(h, 9, x + 284, y, 88, 30);
        }
        else if (title == "鼠标设置" || title == "Mouse Settings")
        {
            // Keep the valid actions in a fixed right column; inherited Apply/Help are not part of this dialog.
            int x = clientWidth - 89;
            PlaceChild(h, 1, x, 12, 88, 30);
            PlaceChild(h, 2, x, 48, 88, 30);
            ShowWindow(GetDlgItem(h, 12321), 0);
            ShowWindow(GetDlgItem(h, 9), 0);
        }
    }

    private static void PlaceChild(IntPtr parent, int id, int x, int y, int width, int height)
    {
        IntPtr child = GetDlgItem(parent, id);
        if (child != IntPtr.Zero) SetWindowPos(child, IntPtr.Zero, x, y, width, height, 0x0014);
    }
    private static string GetText(IntPtr h) { var s = new StringBuilder(4096); GetWindowText(h, s, s.Capacity); return s.ToString(); }

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MSLLHOOKSTRUCT { public POINT Point; public uint MouseData, Flags, Time; public IntPtr ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct MSG { public IntPtr HWnd; public uint Message; public IntPtr WParam, LParam; public uint Time; public POINT Point; }
    private delegate IntPtr LowLevelMouseProc(int code, IntPtr message, IntPtr data);
    private delegate bool EnumWindowsProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr param);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint processId);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern bool SetWindowText(IntPtr h, string text);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr parent, int id);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT rect);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int command);
    [DllImport("user32.dll", SetLastError=true)] private static extern IntPtr SetWindowsHookEx(int hookId, LowLevelMouseProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG message, IntPtr window, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG message);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref MSG message);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, int flags);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int max);

}











