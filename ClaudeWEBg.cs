using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

[assembly: AssemblyTitle("Claude WE background")]
[assembly: AssemblyProduct("Claude WE background")]
[assembly: AssemblyDescription("Plays a Wallpaper Engine wallpaper behind the Claude desktop window. Unofficial.")]
[assembly: AssemblyCopyright("Copyright (c) 2026 NQK923 and ClaudeWEBg contributors, MIT License")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]

// Plays a Wallpaper Engine wallpaper behind the Claude desktop window and makes that window semi-transparent.
// Wallpaper Engine renders the wallpaper itself, in a window it opens on request (its -playInWindow command);
// this program takes that window in as a child of its own background window, which it keeps just under
// Claude's. Based on NQK923/claude-desktop-background (MIT), which does the same with a still image.
public static class ClaudeWEBg
{
    const string AppName = "Claude WE 背景";

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct ANIMATIONINFO { public int Size, MinAnimate; }

    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
    delegate IntPtr LowLevelMouseProc(int code, IntPtr msg, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    struct MSLLHOOKSTRUCT { public int X, Y; public uint MouseData, Flags, Time; public IntPtr Extra; }
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX
    {
        public int Size;
        public RECT Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE dd, uint flags);
    const uint MONITOR_DEFAULTTONEAREST = 2, EDD_GET_DEVICE_INTERFACE_NAME = 1;

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder name, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr dest, IntPtr a, IntPtr b, int mode);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, LowLevelMouseProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr msg, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int idx, int v);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint winIni);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool SystemParametersInfoAnimation(uint action, uint param, ref ANIMATIONINFO value, uint winIni);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr p, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint flags, StringBuilder name, ref int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetWindowAttributeInt(IntPtr h, int attr, out int value, int size);

    const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    const int WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
    const int WS_POPUP = unchecked((int)0x80000000), WS_DISABLED = 0x08000000, WS_CLIPSIBLINGS = 0x04000000;
    const int WS_CAPTION_THICKFRAME = 0x00C40000; // Claude's main windows have both; its popups have neither
    const uint LWA_ALPHA = 0x2;
    const uint GW_HWNDNEXT = 2, GW_HWNDPREV = 3, GW_OWNER = 4, GA_ROOT = 2, GA_ROOTOWNER = 3;
    const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
    const uint SWP_SHOWWINDOW = 0x40, SWP_NOOWNERZORDER = 0x200;
    const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
    const int DWM_CLOAKED_SHELL = 0x2; // on another virtual desktop
    const int RGN_AND = 1;
    const uint SPI_GETANIMATION = 0x48, SPI_GETCLIENTAREAANIMATION = 0x1042;
    const int AnimationHoldMs = 300; // how long Windows' open, restore, maximize and snap animations run
    const int WH_MOUSE_LL = 14, WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204, WM_MBUTTONDOWN = 0x207;
    const int WM_CLOSE = 0x0010, WM_HOTKEY = 0x0312;
    const uint SMTO_ABORTIFHUNG = 0x2;
    const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;
    const uint EVENT_SYSTEM_FOREGROUND = 0x3, EVENT_SYSTEM_MINIMIZESTART = 0x16, EVENT_SYSTEM_MINIMIZEEND = 0x17;
    const uint EVENT_SYSTEM_MOVESIZESTART = 0xA, EVENT_SYSTEM_MOVESIZEEND = 0xB;
    const uint EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_REORDER = 0x8004, EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    const uint EVENT_OBJECT_CLOAKED = 0x8017, EVENT_OBJECT_UNCLOAKED = 0x8018;
    const uint WINEVENT_SKIPOWNPROCESS = 0x2;
    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    // A second ClaudeWEBg.exe started with --toggle, --next or --restore posts this to the running one;
    // started with no command, it posts CmdAlready so the running one says where it is.
    const string HostTitle = "ClaudeWEBg host";
    const int WM_APP_COMMAND = 0x8000 + 1;
    const int CmdToggle = 1, CmdNext = 2, CmdExit = 3, CmdAlready = 4, CmdPeek = 5, CmdSwitch = 6, CmdRead = 7;
    const int HotkeyToggle = 1, HotkeyPeek = 2, HotkeySwitch = 3, HotkeyRead = 4;

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValue = "ClaudeWEBg";

    // Wallpaper Engine's window for a wallpaper played in a window, and the name this program gives it.
    const string PopoutClass = "WPEOverlappedWallpaper";
    const string PopoutTitle = "ClaudeWEBg";
    const string WorkshopApp = "431960";
    const int ReopenAfterMs = 30000;   // a wallpaper that closed on its own is asked for again after this
    const int OpenTimeoutMs = 20000;   // how long Wallpaper Engine gets to open a wallpaper's window

    class Settings
    {
        public string File;
        public string Wallpaper = "";          // the file Wallpaper Engine plays: scene.pkg, a video or index.html
        public double Focused = 0.88, Unfocused = 0.75;
        // How opaque Claude stays while peeking. Above 0 the words stay readable, best with a black Claude theme,
        // where a lower opacity only dims the wallpaper and the white words keep their lift over it. 0 hides Claude whole.
        public double Peek = 0.3;
        // How opaque Claude turns while reading (Ctrl+Alt+J): the words come up solid, the wallpaper only dims behind them.
        public double Read = 0.85;
        public int RotateMinutes;             // 0 = keep the chosen wallpaper
        public bool FollowDesktop;             // play whatever Wallpaper Engine shows on the main screen, switching with it
        public string Custom = "";             // the person's own pick, kept while following the desktop so Ctrl+Alt+W can go back to it
        public bool Sound;                     // off: the wallpaper behind Claude plays silent, its sound stays with the desktop
        public int MaxWindows;                 // how many Claude windows get a wallpaper, the most recently used first; 0 = all

        public static Settings Load(string dir)
        {
            var s = new Settings { File = Path.Combine(dir, "settings.ini") };
            if (!System.IO.File.Exists(s.File)) return s;
            foreach (var line in System.IO.File.ReadAllLines(s.File))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                double d;
                bool num = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
                switch (k)
                {
                    case "wallpaper": s.Wallpaper = v; break;
                    case "focused": if (num) s.Focused = Math.Max(0.3, Math.Min(1, d)); break;
                    case "unfocused": if (num) s.Unfocused = Math.Max(0.3, Math.Min(1, d)); break;
                    case "peek": if (num) s.Peek = Math.Max(0, Math.Min(0.9, d)); break;
                    case "read": if (num) s.Read = Math.Max(0.5, Math.Min(1, d)); break;
                    case "rotateMinutes": if (num) s.RotateMinutes = Math.Max(0, (int)d); break;
                    case "followDesktop": s.FollowDesktop = num && d != 0; break;
                    case "custom": s.Custom = v; break;
                    case "sound": s.Sound = num && d != 0; break;
                    case "maxWindows": if (num) s.MaxWindows = Math.Max(0, (int)d); break;
                }
            }
            if (!s.FollowDesktop && s.Custom == "") s.Custom = s.Wallpaper; // from before the switch: what plays is the own pick
            return s;
        }

        public void Save()
        {
            Func<double, string> f = x => x.ToString(CultureInfo.InvariantCulture);
            // Written beside it first and then swapped in, so a crash or full disk never leaves half a file.
            string tmp = File + ".tmp";
            try
            {
                System.IO.File.WriteAllLines(tmp, new[] {
                    "wallpaper=" + Wallpaper,
                    "focused=" + f(Focused), "unfocused=" + f(Unfocused), "peek=" + f(Peek), "read=" + f(Read),
                    "rotateMinutes=" + RotateMinutes, "followDesktop=" + (FollowDesktop ? 1 : 0), "custom=" + Custom,
                    "sound=" + (Sound ? 1 : 0), "maxWindows=" + MaxWindows }, new UTF8Encoding(false));
                if (System.IO.File.Exists(File)) System.IO.File.Replace(tmp, File, null);
                else System.IO.File.Move(tmp, File);
            }
            catch (Exception ex) { Log("Could not save " + File + ": " + ex.Message); }
        }
    }

    // One wallpaper Wallpaper Engine can play, read from its project.json.
    class Wallpaper
    {
        public string Title, Type, File, Preview, Folder;
        public bool Builtin;
    }

    // Receives Ctrl+Alt+B and the commands of a second ClaudeWEBg.exe; found by its title.
    class HostWindow : NativeWindow
    {
        public HostWindow() { CreateHandle(new CreateParams { Caption = HostTitle }); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                if ((int)m.WParam == HotkeyPeek) Peek();
                else if ((int)m.WParam == HotkeyRead) Read();
                else if ((int)m.WParam == HotkeySwitch) SwitchSource();
                else Toggle();
            }
            else if (m.Msg == WM_APP_COMMAND)
            {
                int c = (int)m.WParam;
                if (c == CmdToggle) Toggle();
                else if (c == CmdNext) { RescanWallpapers(); NextWallpaper(Current()); }
                else if (c == CmdPeek) Peek();
                else if (c == CmdRead) Read();
                else if (c == CmdSwitch) SwitchSource();
                else if (c == CmdExit) Quit();
                else if (c == CmdAlready) tray.ShowBalloonTip(5000, AppName + "已经在运行", "右键托盘图标打开设置。", ToolTipIcon.Info);
            }
            base.WndProc(ref m);
        }
    }

    // The Claude window, and where Wallpaper Engine's window is kept just under it.
    class Attachment
    {
        public IntPtr Target;
        public uint Pid;
        public int OriginalExStyle;
        public int Alpha = 255;        // what the Claude window has now
        public int Goal = 255;         // what it is fading to
        public int FadeFrom = 255;     // where the running fade started
        public int FadeStart;          // tick count it started at
        public bool Shown;             // false while hidden or minimized, so its next appearance animates
        public bool WasMinimized;      // how it went away, which decides how it comes back
        public bool Landing;           // appearing: opaque, wallpaper out of sight, until Windows' animation ends
        public bool Moving;            // inside a drag or resize
        public int HoldUntil;          // tick count: when Windows' animation ends
        public Rectangle HoldRect;     // where the wallpaper may be while a size change animates
        public Rectangle Last = Rectangle.Empty;   // where the Claude window was at the last sync
        public Rectangle Placed = Rectangle.Empty; // where the wallpaper shows
        public Rectangle Canvas = Rectangle.Empty; // where Wallpaper Engine's window is (its region shows Placed)
        public string Region;          // what its region was made for, so it is only remade when that changes
        public bool Rounded;           // Claude's window has rounded corners (Windows 11, not maximized or snapped)

        // What this window plays and how it shows. Each Claude window has its own; a new one starts from the
        // settings changed last (cfg), and a change made to one is kept there for the next.
        public string Wallpaper = "";  // the file it plays: scene.pkg, a video, index.html or a preset's project.json
        public string Custom = "";     // its own pick, kept while it follows the desktop so Ctrl+Alt+W can go back to it
        public bool FollowDesktop;     // plays what Wallpaper Engine shows on the screen it is on
        public double Focused, Unfocused, Peek, Read;
        public int RotateMinutes;      // 0 = keeps its wallpaper
        public int RotateDue;          // tick count: when rotation picks the next one
        public bool Peeking;           // see-through, to look at the wallpaper
        public bool Reading;           // at the reading level, to read it more easily
        public long LastActive;        // when it was last the Claude window in front, to tell the current one
        public bool Active;            // has a wallpaper (the most recently used ones, up to the window limit)

        // Its own Wallpaper Engine window. Each has a name of its own, which is also where its volume is sent.
        public string Popout;
        public IntPtr We;              // set once the window is taken in
        public string WeFile;          // what that window plays
        public IntPtr WeStale;         // one of its windows asked to close: never taken in again
        public int WeAskedAt = Environment.TickCount - ReopenAfterMs;
        public bool WeOpening;
        public string VolumeArgs;      // what is being sent, worked out once per wallpaper and setting
        public int VolumeSends;
    }

    static Settings cfg;
    static string appDir;
    static HostWindow host;
    static NotifyIcon tray;
    static ToolStripMenuItem enabledItem, peekItem, readItem, followItem, mineItem;
    static bool switchKey;   // Ctrl+Alt+W was free to register
    static Timer rotateTimer;
    static Timer fadeTimer;  // runs only while a window is fading
    static Timer holdTimer;  // runs only while an animation is being waited out
    static Timer openTimer;  // runs only while Wallpaper Engine is opening a wallpaper's window
    static Timer volumeTimer; // runs only while the volume is being sent again to a wallpaper that just opened
    static SynchronizationContext ui;
    static readonly Random rng = new Random();
    // Windows 11 rounds window corners; Environment.OSVersion stops at Windows 8 without a manifest.
    static readonly bool roundedCorners = WindowsBuild() >= 22000;

    // While peeking: clicks on the (invisible) Claude window only bring it back.
    static readonly LowLevelMouseProc mouseProc = OnMouse; // held in a field so the GC never frees it
    static IntPtr mouseHook;
    static int swallowUp;      // the button-up that belongs to a click already used to end a peek

    // Every Claude main window, each with a Wallpaper Engine window of its own (up to the window limit).
    static readonly Dictionary<IntPtr, Attachment> attached = new Dictionary<IntPtr, Attachment>();
    static readonly Dictionary<uint, IntPtr[]> pidHooks = new Dictionary<uint, IntPtr[]>();
    // pid -> whether it is claude.exe, with the process's start time: Windows reuses pids, so an entry
    // counts only for the process that had the pid when it was made.
    struct PidInfo { public long Created; public bool IsClaude; }
    static readonly Dictionary<uint, PidInfo> claudePids = new Dictionary<uint, PidInfo>();
    static readonly StringBuilder nameBuf = new StringBuilder(1024);
    static bool enabled = true;
    static string logPath;
    static long activeCount;   // counts the times a Claude window came to the front, for LastActive
    static Attachment soundWindow; // the one window whose wallpaper may sound (the current one, when sound is on)
    static readonly List<IntPtr> leftovers = new List<IntPtr>(); // windows of ours from before (this program was killed), asked to close
    // Names whose wallpaper was still opening when its Claude window went (or lost its wallpaper to the window limit):
    // that window is closed when it comes, and the name is not given out again until then. Name -> tick count.
    static readonly Dictionary<string, int> abandoned = new Dictionary<string, int>();
    static bool quitting;
    static bool weWarned;      // the "can't find Wallpaper Engine" note is shown once

    static List<Wallpaper> wallpapers = new List<Wallpaper>();

    static readonly WinEventProc winEventProc = OnWinEvent; // held in a field so the GC never frees it
    static readonly List<IntPtr> globalHooks = new List<IntPtr>();

    // ---------------- Wallpaper Engine: where it is and what it has ----------------

    static string SteamPath()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
        {
            var v = key == null ? null : key.GetValue("SteamPath") as string;
            return string.IsNullOrEmpty(v) ? null : Path.GetFullPath(v.Replace('/', '\\'));
        }
    }

    // The library folders listed in Steam's libraryfolders.vdf ("path" "D:\\SteamLibrary"), Steam's own first.
    static List<string> ParseLibraryFolders(string vdf)
    {
        var found = new List<string>();
        foreach (Match m in Regex.Matches(vdf, "\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\""))
            found.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
        return found;
    }

    static List<string> SteamLibraries()
    {
        var libs = new List<string>();
        var steam = SteamPath();
        if (steam == null) return libs;
        libs.Add(steam);
        try
        {
            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf)) libs.AddRange(ParseLibraryFolders(File.ReadAllText(vdf)));
        }
        catch (Exception ex) { Log("Could not read Steam's library list: " + ex.Message); }
        return libs.Where(Directory.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    static string WeInstallDir()
    {
        return SteamLibraries().Select(l => Path.Combine(l, "steamapps", "common", "wallpaper_engine"))
            .FirstOrDefault(d => File.Exists(Path.Combine(d, "wallpaper64.exe")) || File.Exists(Path.Combine(d, "wallpaper32.exe")));
    }

    static string WeExe()
    {
        var dir = WeInstallDir();
        if (dir == null) return null;
        var x64 = Path.Combine(dir, "wallpaper64.exe");
        return Environment.Is64BitOperatingSystem && File.Exists(x64) ? x64 : Path.Combine(dir, "wallpaper32.exe");
    }

    // The file Wallpaper Engine plays for a project: a scene ships packed as scene.pkg even though its
    // project.json names scene.json; videos and web wallpapers name their file directly.
    static string PlayFile(string folder, string type, string file)
    {
        if (type == "scene")
        {
            var pkg = Path.Combine(folder, "scene.pkg");
            if (File.Exists(pkg)) return pkg;
        }
        if (string.IsNullOrEmpty(file)) return null;
        var path = Path.Combine(folder, file.Replace('/', '\\'));
        return File.Exists(path) ? path : null;
    }

    // The type of the wallpaper a preset builds on: a workshop item next to the preset's own folder. Empty when it is not there.
    static string PresetBaseType(string presetFolder, string dependency)
    {
        try
        {
            var parent = Path.GetDirectoryName(presetFolder);
            var pj = parent == null ? null : Path.Combine(parent, dependency, "project.json");
            if (pj == null || !File.Exists(pj)) return "";
            var json = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(pj, Encoding.UTF8)) as Dictionary<string, object>;
            object t;
            return json != null && json.TryGetValue("type", out t) && t != null ? t.ToString().ToLowerInvariant() : "";
        }
        catch (Exception) { return ""; }
    }

    static Wallpaper ReadProject(string folder, bool builtin)
    {
        var pj = Path.Combine(folder, "project.json");
        if (!File.Exists(pj)) return null;
        try
        {
            var json = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(pj, Encoding.UTF8)) as Dictionary<string, object>;
            if (json == null) return null;
            Func<string, string> s = k => { object v; return json.TryGetValue(k, out v) && v != null ? v.ToString() : ""; };
            var type = s("type").ToLowerInvariant();
            string file;
            if (json.ContainsKey("preset") && s("dependency").Length > 0)
            {
                // A preset is another wallpaper with saved settings: it names the wallpaper it builds on and usually has
                // no type of its own. Wallpaper Engine plays it from the preset's own project.json, which is also what
                // it writes to its config when a preset is on the desktop.
                if (type.Length == 0) type = PresetBaseType(folder, s("dependency"));
                file = pj;
            }
            else file = PlayFile(folder, type, s("file"));
            // Application wallpapers are programs of their own; only what Wallpaper Engine renders itself is played.
            if (type != "scene" && type != "video" && type != "web") return null;
            if (file == null) return null;
            var preview = s("preview");
            return new Wallpaper
            {
                Title = s("title").Trim().Length > 0 ? s("title").Trim() : Path.GetFileName(folder),
                Type = type,
                File = file,
                Preview = preview.Length > 0 ? Path.Combine(folder, preview) : null,
                Folder = folder,
                Builtin = builtin,
            };
        }
        catch (Exception ex) { Log("Could not read " + pj + ": " + ex.Message); return null; }
    }

    // Workshop subscriptions in every Steam library, then Wallpaper Engine's own and the user's projects.
    static List<Wallpaper> ListWallpapers(IEnumerable<string> libraries, string weDir)
    {
        var list = new List<Wallpaper>();
        foreach (var lib in libraries)
        {
            var ws = Path.Combine(lib, "steamapps", "workshop", "content", WorkshopApp);
            if (!Directory.Exists(ws)) continue;
            foreach (var d in Directory.GetDirectories(ws)) { var w = ReadProject(d, false); if (w != null) list.Add(w); }
        }
        if (weDir != null)
            foreach (var sub in new[] { "myprojects", "defaultprojects" })
            {
                var root = Path.Combine(weDir, "projects", sub);
                if (!Directory.Exists(root)) continue;
                foreach (var d in Directory.GetDirectories(root)) { var w = ReadProject(d, sub == "defaultprojects"); if (w != null) list.Add(w); }
            }
        return list.GroupBy(w => w.File, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .OrderBy(w => w.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static void RescanWallpapers()
    {
        try { wallpapers = ListWallpapers(SteamLibraries(), WeInstallDir()); }
        catch (Exception ex) { Log("Could not list wallpapers: " + ex.Message); }
    }

    static Dictionary<string, object> Child(Dictionary<string, object> d, string key)
    {
        object v;
        return d != null && d.TryGetValue(key, out v) ? v as Dictionary<string, object> : null;
    }

    // What Wallpaper Engine shows on a screen, from its config.json. The screen is the device path Windows gives it
    // (\\?\DISPLAY#...); Wallpaper Engine's monitormap keys it with forward slashes and gives its slot ("location"),
    // and selectedwallpapers holds each slot's wallpaper as MonitorN. Without a screen, or one Wallpaper Engine does
    // not know, the main screen's (Monitor0, else the first). Null when there is none.
    static string DesktopWallpaper(string configJson, string screen)
    {
        var root = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(configJson) as Dictionary<string, object>;
        if (root == null) return null;
        foreach (var user in root.Values.OfType<Dictionary<string, object>>())
        {
            var general = Child(user, "general");
            var monitors = Child(Child(general, "wallpaperconfig"), "selectedwallpapers");
            if (monitors == null) continue;
            object mon = null;
            var map = Child(Child(general, "user"), "monitormap");
            if (screen != null && map != null)
            {
                var key = screen.Replace('\\', '/');
                var entry = map.FirstOrDefault(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)).Value as Dictionary<string, object>;
                object location;
                if (entry != null && entry.TryGetValue("location", out location) && location != null)
                    monitors.TryGetValue("Monitor" + Convert.ToString(location, CultureInfo.InvariantCulture), out mon);
            }
            if (mon == null) mon = monitors.ContainsKey("Monitor0") ? monitors["Monitor0"] : monitors.Values.FirstOrDefault();
            object file;
            if (mon is Dictionary<string, object> && ((Dictionary<string, object>)mon).TryGetValue("file", out file) && file is string)
                return Path.GetFullPath(((string)file).Replace('/', '\\'));
        }
        return null;
    }

    // The device path of the screen a window is mostly on, as Wallpaper Engine keys its monitormap; null when unknown.
    static string ScreenDevice(IntPtr h)
    {
        var mon = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFOEX { Size = Marshal.SizeOf(typeof(MONITORINFOEX)) };
        if (mon == IntPtr.Zero || !GetMonitorInfo(mon, ref info)) return null;
        var dd = new DISPLAY_DEVICE { Size = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
        return EnumDisplayDevices(info.Device, 0, ref dd, EDD_GET_DEVICE_INTERFACE_NAME) && !string.IsNullOrEmpty(dd.DeviceID) ? dd.DeviceID : null;
    }

    static Wallpaper Find(string file)
    {
        return string.IsNullOrEmpty(file) ? null
            : wallpapers.FirstOrDefault(w => string.Equals(w.File, file, StringComparison.OrdinalIgnoreCase));
    }

    static string TitleOf(string file)
    {
        var w = Find(file);
        return w != null ? w.Title : string.IsNullOrEmpty(file) ? "（未选择）" : Path.GetFileName(Path.GetDirectoryName(file));
    }

    // ---------------- Wallpaper Engine's window ----------------

    static bool Ready(Attachment a)
    {
        return a != null && a.We != IntPtr.Zero && IsWindow(a.We);
    }

    // The current Claude window: the one in front, else the one used last. Peek, reading, Ctrl+Alt+W, the opacities
    // and the wallpaper picked in the tray menu all act on it.
    static Attachment Current()
    {
        return FocusedWindow() ?? attached.Values.OrderByDescending(a => a.LastActive).FirstOrDefault();
    }

    // The name a window's wallpaper plays under: the first keeps the plain name, the next ones are numbered.
    static string PopoutName(int n) { return n <= 1 ? PopoutTitle : PopoutTitle + " " + n; }

    static bool IsPopoutName(string title) { return Regex.IsMatch(title, "^" + Regex.Escape(PopoutTitle) + "( [0-9]+)?$"); }

    static string FreePopoutName()
    {
        for (int n = 1; ; n++)
        {
            var name = PopoutName(n);
            if (!attached.Values.Any(a => a.Popout == name) && !abandoned.ContainsKey(name)) return name;
        }
    }

    // A window Wallpaper Engine opened under one of our names (one name, or any of ours when name is null), other
    // than those in use and those already asked to close.
    static List<IntPtr> FindPopouts(string name)
    {
        var found = new List<IntPtr>();
        var cls = new StringBuilder(64);
        var title = new StringBuilder(64);
        EnumWindows((h, l) =>
        {
            if (leftovers.Contains(h) || attached.Values.Any(a => h == a.We || h == a.WeStale)) return true;
            cls.Length = 0; GetClassName(h, cls, cls.Capacity);
            if (cls.ToString() != PopoutClass) return true;
            title.Length = 0; GetWindowText(h, title, title.Capacity);
            if (name != null ? title.ToString() != name : !IsPopoutName(title.ToString())) return true;
            found.Add(h);
            return true;
        }, IntPtr.Zero);
        return found;
    }

    // Asks Wallpaper Engine to play the window's wallpaper in a window of its own; openTimer then takes that window
    // in when it appears. Nothing happens while the background is off or the window is past the window limit.
    static void OpenWallpaper(Attachment a)
    {
        if (a == null || !enabled || !a.Active || string.IsNullOrEmpty(a.Wallpaper)) return;
        if (Ready(a) && string.Equals(a.WeFile, a.Wallpaper, StringComparison.OrdinalIgnoreCase)) return;
        CloseWallpaper(a);
        if (!File.Exists(a.Wallpaper)) { Log("Wallpaper file is gone: " + a.Wallpaper); return; }
        var exe = WeExe();
        if (exe == null)
        {
            Log("Wallpaper Engine not found");
            if (!weWarned) tray.ShowBalloonTip(8000, AppName, "没有找到 Wallpaper Engine（Steam 里的 wallpaper_engine）。", ToolTipIcon.Warning);
            weWarned = true;
            return;
        }
        // A window under this name left from before (this program was killed): close it, and never take it in.
        foreach (var stale in FindPopouts(a.Popout)) { leftovers.Add(stale); PostMessage(stale, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }

        var size = a.Last.IsEmpty ? Screen.PrimaryScreen.WorkingArea.Size : a.Last.Size;
        string args = "-control openWallpaper -file \"" + a.Wallpaper + "\" -playInWindow \"" + a.Popout
            + "\" -width " + size.Width + " -height " + size.Height;
        try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }).Dispose(); }
        catch (Exception ex) { Log("Could not start Wallpaper Engine: " + ex.Message); return; }
        Log("Asked Wallpaper Engine to play " + a.Wallpaper + " as " + a.Popout);
        a.WeFile = a.Wallpaper;
        a.WeAskedAt = Environment.TickCount;
        a.WeOpening = true;
        openTimer.Start();
        UpdateTrayText();
    }

    static void OpenTick()
    {
        bool waiting = false;
        foreach (var kv in abandoned.ToList())
        {
            foreach (var h in FindPopouts(kv.Key)) { leftovers.Add(h); PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }
            if (unchecked(Environment.TickCount - kv.Value) > OpenTimeoutMs) abandoned.Remove(kv.Key);
            else waiting = true;
        }
        foreach (var a in attached.Values.ToList())
        {
            if (!a.WeOpening) continue;
            if (!enabled || !a.Active) { a.WeOpening = false; continue; }
            var h = FindPopouts(a.Popout).FirstOrDefault();
            if (h != IntPtr.Zero) { a.WeOpening = false; Adopt(a, h); continue; }
            if (unchecked(Environment.TickCount - a.WeAskedAt) > OpenTimeoutMs)
            {
                a.WeOpening = false;
                Log("Wallpaper Engine did not open a window for " + a.WeFile);
                tray.ShowBalloonTip(6000, AppName, "Wallpaper Engine 没有打开这张壁纸。确认 Wallpaper Engine 在运行，或换一张试试。", ToolTipIcon.Warning);
                UpdateTrayText();
                continue;
            }
            waiting = true;
        }
        if (!waiting) openTimer.Stop();
    }

    // Turns Wallpaper Engine's window into a plain backdrop: no frame, no taskbar or Alt+Tab entry, never
    // activated, no clicks. It stays a top-level window of Wallpaper Engine's, which Sync keeps just under
    // Claude: made the child of a window of ours instead, it keeps running but shows only black.
    static void Adopt(Attachment a, IntPtr h)
    {
        ShowWindow(h, 0); // out of sight while it changes; Sync shows it in place
        SetWindowLong(h, GWL_STYLE, WS_POPUP | WS_CLIPSIBLINGS | WS_DISABLED);
        SetWindowLong(h, GWL_EXSTYLE, (GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~WS_EX_APPWINDOW);
        SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        a.We = h;
        a.Placed = a.Canvas = Rectangle.Empty;
        a.Region = null;
        Log("Playing " + a.WeFile + " behind Claude window 0x" + a.Target.ToInt64().ToString("X"));
        UpdateTrayText();
        Sync(a); // ready now: the wallpaper comes in and Claude fades to its opacity
        SendVolume(a);
    }

    // Wallpaper Engine plays a wallpaper's sound in its window too, on top of the desktop's own copy. The window
    // is set apart by its name (-location takes the -playInWindow name), so muting it leaves the desktop's sound
    // as it is; -control mute would silence every wallpaper. 50 is Wallpaper Engine's own default volume.
    const int WeDefaultVolume = 50;

    // Wallpaper Engine's own volume, plus the wallpaper's own volume sliders (see OwnVolumes) from the project in folder,
    // for the window playing under the name location.
    static string VolumeArgs(string location, bool on, string folder)
    {
        var json = new StringBuilder("{\"volume\":" + (on ? WeDefaultVolume : 0));
        foreach (var kv in OwnVolumes(folder, on))
            json.Append(",\"").Append(kv.Key).Append("\":").Append(kv.Value.ToString("R", CultureInfo.InvariantCulture));
        json.Append('}');
        // Wallpaper Engine reads what lies between RAW~( and )~END from its command line as it stands, quotes included.
        return "-control applyProperties -location \"" + location + "\" -properties RAW~(" + json + ")~END";
    }

    static Dictionary<string, object> ReadJson(string path)
    {
        return File.Exists(path) ? new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object> : null;
    }

    static bool Number(object o, out double v)
    {
        v = 0;
        return o != null && double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    // Some wallpapers play sound of their own that Wallpaper Engine's "volume" does not reach (a web wallpaper's music,
    // say) and give it sliders of their own: any slider whose name or label says volume. Off: each at its lowest.
    // On: what a preset set it to, or else the wallpaper's default. A preset's sliders are its base wallpaper's.
    static List<KeyValuePair<string, double>> OwnVolumes(string folder, bool on)
    {
        var found = new List<KeyValuePair<string, double>>();
        if (string.IsNullOrEmpty(folder)) return found;
        try
        {
            var json = ReadJson(Path.Combine(folder, "project.json"));
            object presetValue, dependency;
            Dictionary<string, object> preset = null;
            if (json != null && json.TryGetValue("preset", out presetValue) && presetValue is Dictionary<string, object>
                && json.TryGetValue("dependency", out dependency) && dependency != null)
            {
                preset = (Dictionary<string, object>)presetValue;
                var parent = Path.GetDirectoryName(folder);
                json = parent == null ? null : ReadJson(Path.Combine(parent, dependency.ToString(), "project.json"));
            }
            object general, props;
            if (json == null || !json.TryGetValue("general", out general) || !(general is Dictionary<string, object>)
                || !((Dictionary<string, object>)general).TryGetValue("properties", out props) || !(props is Dictionary<string, object>))
                return found;
            foreach (var kv in (Dictionary<string, object>)props)
            {
                var p = kv.Value as Dictionary<string, object>;
                object type, text, value;
                if (p == null || !Regex.IsMatch(kv.Key, "^[A-Za-z0-9_]+$") || kv.Key.Equals("volume", StringComparison.OrdinalIgnoreCase)) continue;
                if (!p.TryGetValue("type", out type) || !"slider".Equals(type as string, StringComparison.OrdinalIgnoreCase)) continue;
                var label = p.TryGetValue("text", out text) && text != null ? text.ToString() : "";
                if (kv.Key.IndexOf("volume", StringComparison.OrdinalIgnoreCase) < 0
                    && label.IndexOf("volume", StringComparison.OrdinalIgnoreCase) < 0 && label.IndexOf("音量", StringComparison.Ordinal) < 0) continue;
                double v;
                if (on)
                {
                    if (!(preset != null && preset.TryGetValue(kv.Key, out value) && Number(value, out v))
                        && !(p.TryGetValue("value", out value) && Number(value, out v))) continue;
                }
                else if (!(p.TryGetValue("min", out value) && Number(value, out v))) v = 0;
                found.Add(new KeyValuePair<string, double>(kv.Key, v));
            }
        }
        catch (Exception ex) { Log("Could not read the wallpaper's own volume settings: " + ex.Message); }
        return found;
    }

    // Sent as the window is taken in and twice more over the next seconds: a wallpaper still loading can miss it.
    // With sound on, only the current window's wallpaper sounds: several at once would play over each other.
    static void SendVolume(Attachment a)
    {
        if (a == null || !Ready(a)) return;
        var w = Find(a.WeFile);
        var folder = w != null ? w.Folder : a.WeFile == null ? null : Path.GetDirectoryName(a.WeFile);
        bool sound = cfg.Sound && a == soundWindow;
        a.VolumeArgs = VolumeArgs(a.Popout, sound, folder);
        var own = a.VolumeArgs.IndexOf(",\"", StringComparison.Ordinal);
        if (own >= 0) Log("The wallpaper's own volume settings too: " + a.VolumeArgs.Substring(own + 1).Replace("})~END", ""));
        a.VolumeSends = 3;
        VolumeTick();
        volumeTimer.Start();
    }

    // Sent as a window is taken in and twice more over the next seconds: a wallpaper still loading can miss it.
    static void VolumeTick()
    {
        bool more = false;
        var exe = WeExe();
        foreach (var a in attached.Values.ToList())
        {
            if (a.VolumeSends <= 0) continue;
            a.VolumeSends--;
            if (exe == null || !Ready(a) || a.VolumeArgs == null) { a.VolumeSends = 0; continue; }
            try { Process.Start(new ProcessStartInfo(exe, a.VolumeArgs) { UseShellExecute = false, CreateNoWindow = true }).Dispose(); }
            catch (Exception ex) { Log("Could not set the wallpaper's volume: " + ex.Message); a.VolumeSends = 0; continue; }
            if (a.VolumeSends > 0) more = true;
        }
        if (!more) volumeTimer.Stop();
    }

    // The sound goes with the current window: the one it leaves is muted, the one it comes to sounds.
    static void MoveSound()
    {
        var cur = Current();
        if (cur == soundWindow) return;
        var old = soundWindow;
        soundWindow = cur;
        if (!cfg.Sound) return;
        if (old != null && attached.ContainsKey(old.Target)) SendVolume(old);
        SendVolume(cur);
    }

    static void SetSound(bool on)
    {
        cfg.Sound = on;
        cfg.Save();
        Log(on ? "Sound on behind Claude" : "Sound off behind Claude");
        soundWindow = Current();
        foreach (var a in attached.Values.ToList()) SendVolume(a);
    }

    // A window gives up its wallpaper for good (it closed, or went past the window limit): one still opening is
    // closed when it comes.
    static void DropWallpaper(Attachment a)
    {
        if (a.WeOpening)
        {
            abandoned[a.Popout] = Environment.TickCount;
            if (openTimer != null) openTimer.Start();
        }
        CloseWallpaper(a);
    }

    // Asks Wallpaper Engine to close a window's wallpaper, waiting a moment for it to do so.
    static void CloseWallpaper(Attachment a)
    {
        a.WeOpening = false;
        if (a.We != IntPtr.Zero && IsWindow(a.We))
        {
            ShowWindow(a.We, 0);
            IntPtr result;
            SendMessageTimeout(a.We, WM_CLOSE, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 2000, out result);
            // Wallpaper Engine may take a moment to destroy it (a web wallpaper still loading takes longest), and the
            // next window has the same name: never take this one in again.
            a.WeStale = a.We;
        }
        a.We = IntPtr.Zero;
        a.WeFile = null;
        a.VolumeSends = 0;
    }

    static bool SameFile(string x, string y) { return string.Equals(x, y, StringComparison.OrdinalIgnoreCase); }

    static void SetWallpaper(Attachment a, string file)
    {
        a.Wallpaper = file;
        cfg.Wallpaper = file;
        cfg.Save();
        if (a == Current()) UpdateIcon();
        if (enabled) OpenWallpaper(a); // the old one fades out, the new one in
        UpdateTrayText();
    }

    static void NextWallpaper(Attachment a)
    {
        if (a == null) return;
        var others = wallpapers.Where(w => !SameFile(w.File, a.Wallpaper)).ToList();
        if (others.Count > 0) PickWallpaper(a, others[rng.Next(others.Count)].File);
    }

    // The person's own pick for a window (from the list, a random one, rotation): played, remembered as its own, and
    // the desktop no longer followed there.
    static void PickWallpaper(Attachment a, string file)
    {
        if (a == null) { cfg.FollowDesktop = false; cfg.Custom = cfg.Wallpaper = file; cfg.Save(); UpdateIcon(); return; }
        a.FollowDesktop = cfg.FollowDesktop = false;
        a.Custom = cfg.Custom = file;
        SetWallpaper(a, file);
    }

    static bool HasCustom(Attachment a) { return a != null && !string.IsNullOrEmpty(a.Custom) && File.Exists(a.Custom); }

    // Whether the current window follows the desktop (the setting changed last when there is no Claude window).
    static bool Following()
    {
        var c = Current();
        return c != null ? c.FollowDesktop : cfg.FollowDesktop;
    }

    // An opacity changed from the menu: kept for new windows, and the current window shows it at once.
    static void Saved(Attachment a)
    {
        cfg.Save();
        if (a != null) Sync(a);
    }

    // Ctrl+Alt+W, for the current window: between the desktop's wallpaper and its own pick.
    static void SwitchSource()
    {
        var a = Current();
        if (a == null) { tray.ShowBalloonTip(3000, AppName, "没找到 Claude 窗口。", ToolTipIcon.Info); return; }
        if (!a.FollowDesktop) { SetFollowDesktop(a, true); return; }
        if (!HasCustom(a))
        {
            tray.ShowBalloonTip(5000, AppName, "这个窗口还没有自己选过壁纸：右键托盘图标，在「选壁纸」里挑一张。", ToolTipIcon.Info);
            return;
        }
        SetFollowDesktop(a, false);
        SetWallpaper(a, a.Custom);
    }

    static void ConfigureRotation(Attachment a)
    {
        a.RotateDue = Environment.TickCount + a.RotateMinutes * 60000;
    }

    // Every 30 seconds: windows whose rotation is due move on to a random wallpaper of their own.
    static void RotateTick()
    {
        if (!enabled) return;
        int now = Environment.TickCount;
        foreach (var a in attached.Values.ToList())
            if (a.RotateMinutes > 0 && a.Active && unchecked(now - a.RotateDue) >= 0)
            {
                ConfigureRotation(a);
                RescanWallpapers();
                NextWallpaper(a);
            }
    }

    static void SetRotation(Attachment a, int minutes)
    {
        cfg.RotateMinutes = minutes;
        if (a != null)
        {
            if (minutes > 0 && a.FollowDesktop) SetFollowDesktop(a, false);
            a.RotateMinutes = minutes;
            ConfigureRotation(a);
        }
        cfg.Save();
    }

    // A choice of the person's own (a wallpaper, a random one, rotation) ends following the desktop; following ends rotation.
    static void SetFollowDesktop(Attachment a, bool on)
    {
        a.FollowDesktop = cfg.FollowDesktop = on;
        if (on) a.RotateMinutes = cfg.RotateMinutes = 0;
        if (!on && !HasCustom(a)) a.Custom = a.Wallpaper; // what plays becomes its own pick
        cfg.Custom = a.Custom;
        cfg.Save();
        if (on) { var config = ReadWeConfig(); if (config != null) Follow(a, config); }
        UpdateTrayText();
    }

    static string weConfigFile;      // Wallpaper Engine's config.json, found once
    static DateTime configStamp;     // its write time when it was last read
    static string configText;
    static readonly Dictionary<string, string> desktopByScreen = new Dictionary<string, string>(); // worked out from configText
    static string followSkipped;     // a desktop wallpaper already shown as one this can't play
    static string rescannedFor;      // a desktop wallpaper the list was already rescanned for

    // Wallpaper Engine's config.json, read again only when it changed (and a second after, so it is written whole).
    static string ReadWeConfig()
    {
        if (weConfigFile == null)
        {
            var dir = WeInstallDir();
            if (dir == null) return null;
            weConfigFile = Path.Combine(dir, "config.json");
        }
        try
        {
            var stamp = File.Exists(weConfigFile) ? File.GetLastWriteTimeUtc(weConfigFile) : DateTime.MinValue;
            if (stamp != configStamp && (DateTime.UtcNow - stamp).TotalMilliseconds >= 1000)
            {
                configText = stamp == DateTime.MinValue ? null : File.ReadAllText(weConfigFile, Encoding.UTF8);
                configStamp = stamp;
                desktopByScreen.Clear();
            }
        }
        catch (Exception ex) { Log("Could not read Wallpaper Engine's config: " + ex.Message); }
        return configText;
    }

    // What Wallpaper Engine shows on a screen (null: the main one), from the config it last wrote.
    static string DesktopFor(string config, string screen)
    {
        if (config == null) return null;
        string file;
        var key = screen ?? "";
        if (desktopByScreen.TryGetValue(key, out file)) return file;
        try { file = DesktopWallpaper(config, screen); }
        catch (Exception ex) { Log("Could not read Wallpaper Engine's config: " + ex.Message); file = null; }
        desktopByScreen[key] = file;
        return file;
    }

    // What Wallpaper Engine shows on the screen a window is on; the main screen's without a window.
    static string DesktopWallpaperOf(Attachment a)
    {
        return DesktopFor(ReadWeConfig(), a == null ? null : ScreenDevice(a.Target));
    }

    // Every 2 seconds: each window that follows the desktop plays what Wallpaper Engine shows on the screen it is on.
    // Wallpaper Engine rewrites its config.json when a screen's wallpaper changes, and a window may have moved to
    // another screen; one being dragged waits until it is let go.
    static void FollowDesktop()
    {
        var config = ReadWeConfig();
        if (config == null) return;
        foreach (var a in attached.Values.ToList())
            if (a.FollowDesktop && !a.Moving && IsWindow(a.Target) && !IsIconic(a.Target)) Follow(a, config);
    }

    static void Follow(Attachment a, string config)
    {
        var desktop = DesktopFor(config, ScreenDevice(a.Target));
        if (desktop == null || SameFile(desktop, a.Wallpaper)) return;
        if (Find(desktop) == null && !SameFile(desktop, rescannedFor)) { rescannedFor = desktop; RescanWallpapers(); } // a new subscription
        if (Find(desktop) == null || !File.Exists(desktop))
        {
            if (!SameFile(desktop, followSkipped))
            {
                followSkipped = desktop;
                Log("Can't follow the desktop to " + desktop + ": not a scene, video or web wallpaper this can play");
                if (tray != null) tray.ShowBalloonTip(8000, AppName, "桌面上这张（" + TitleOf(desktop) + "）放不到 Claude 后面：应用程序类壁纸，"
                    + "或者是找不到原壁纸的预设。Claude 后面继续放上一张。", ToolTipIcon.Info);
            }
            return;
        }
        Log("Following the desktop to " + desktop + " behind Claude window 0x" + a.Target.ToInt64().ToString("X"));
        SetWallpaper(a, desktop);
    }

    // ---------------- Claude's windows ----------------

    static bool IsClaudePid(uint pid)
    {
        IntPtr p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (p == IntPtr.Zero) return false; // already gone, or not ours to look at
        try
        {
            long created, exited, kernel, user;
            if (!GetProcessTimes(p, out created, out exited, out kernel, out user)) return false;
            PidInfo info;
            if (claudePids.TryGetValue(pid, out info) && info.Created == created) return info.IsClaude;
            nameBuf.Length = 0;
            int size = nameBuf.Capacity;
            info.Created = created;
            info.IsClaude = QueryFullProcessImageName(p, 0, nameBuf, ref size)
                && Path.GetFileName(nameBuf.ToString(0, size)).Equals("claude.exe", StringComparison.OrdinalIgnoreCase);
            claudePids[pid] = info;
            return info.IsClaude;
        }
        finally { CloseHandle(p); }
    }

    // Claude's main windows: visible, unowned Chromium windows of claude.exe with a caption and a resize frame.
    // Matching on the class and style instead of the title keeps working when the title changes.
    static readonly StringBuilder classBuf = new StringBuilder(64);

    static bool IsClaudeMain(IntPtr h)
    {
        if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero) return false;
        if ((GetWindowLong(h, GWL_STYLE) & WS_CAPTION_THICKFRAME) != WS_CAPTION_THICKFRAME) return false;
        classBuf.Length = 0;
        GetClassName(h, classBuf, classBuf.Capacity);
        if (classBuf.ToString() != "Chrome_WidgetWin_1") return false;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        return IsClaudePid(pid);
    }

    static List<IntPtr> FindClaudeWindows()
    {
        var found = new List<IntPtr>();
        EnumWindows((h, l) => { if (IsClaudeMain(h)) found.Add(h); return true; }, IntPtr.Zero);
        return found;
    }

    // Makes Claude's windows opaque again when no instance is running to do it (it was killed). Claude's
    // window is a layered window of its own already, so only the opacity goes back.
    static void RestoreClaude()
    {
        foreach (var h in FindClaudeWindows())
        {
            SetLayeredWindowAttributes(h, 0, 255, LWA_ALPHA);
            // Killed during a peek: Claude was click-through too. Its own windows never are.
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~WS_EX_TRANSPARENT);
        }
        foreach (var left in FindPopouts(null)) PostMessage(left, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }

    static void Log(string message)
    {
        if (logPath == null) return;
        try
        {
            // Kept small: past 1 MB the older half goes.
            var info = new FileInfo(logPath);
            if (info.Exists && info.Length > 1 << 20)
            {
                var lines = File.ReadAllLines(logPath);
                File.WriteAllLines(logPath, lines.Skip(lines.Length / 2));
            }
            File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine);
        }
        catch (Exception) { }
    }

    // Makes the attached Claude window opaque again with plain Win32 calls only, so it is safe from any
    // thread and while the process is going down; the background window goes with the process.
    static void RestoreTargets()
    {
        Attachment[] all;
        try { all = attached.Values.ToArray(); }
        catch (InvalidOperationException) { RestoreClaude(); return; } // changed under us on the UI thread
        foreach (var a in all)
            if (IsWindow(a.Target))
            {
                SetLayeredWindowAttributes(a.Target, 0, 255, LWA_ALPHA);
                SetWindowLong(a.Target, GWL_EXSTYLE, a.OriginalExStyle);
            }
        foreach (var a in all)
            if (a.We != IntPtr.Zero && IsWindow(a.We)) PostMessage(a.We, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }

    // A Claude window found: it gets the settings changed last, and the desktop wallpaper of its own screen when it
    // follows the desktop, so it opens with that instead of switching to it a moment later.
    static void Attach(IntPtr h)
    {
        Add(h);
        Activated(); // opens its wallpaper, or closes the one of the window used longest ago when past the limit
        SyncAll();
    }

    // Takes a Claude window in, opaque and with no wallpaper yet: Activated then decides which windows get one, so
    // several found at once (at start) don't open wallpapers only to close them again.
    static void Add(IntPtr h)
    {
        var a = new Attachment
        {
            Target = h, Popout = FreePopoutName(),
            Wallpaper = cfg.Wallpaper, Custom = cfg.Custom, FollowDesktop = cfg.FollowDesktop,
            Focused = cfg.Focused, Unfocused = cfg.Unfocused, Peek = cfg.Peek, Read = cfg.Read,
            RotateMinutes = cfg.RotateMinutes, LastActive = ++activeCount,
        };
        ConfigureRotation(a);
        if (a.FollowDesktop)
        {
            var desktop = DesktopFor(ReadWeConfig(), ScreenDevice(h));
            if (desktop != null && Find(desktop) != null && File.Exists(desktop)) a.Wallpaper = desktop;
        }
        GetWindowThreadProcessId(h, out a.Pid);
        a.OriginalExStyle = GetWindowLong(h, GWL_EXSTYLE);
        SetWindowLong(h, GWL_EXSTYLE, a.OriginalExStyle | WS_EX_LAYERED);
        WriteAlpha(a, 255); // starts opaque and fades in once the wallpaper is behind it
        attached[h] = a;
        // Move, resize, show, hide, z-order, desktop and close of Claude's windows arrive as events: no polling.
        if (!pidHooks.ContainsKey(a.Pid))
            pidHooks[a.Pid] = new[] {
                SetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_REORDER, IntPtr.Zero, winEventProc, a.Pid, 0, 0),
                SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, winEventProc, a.Pid, 0, 0),
                SetWinEventHook(EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED, IntPtr.Zero, winEventProc, a.Pid, 0, 0) };
        Log("Attached to Claude window 0x" + h.ToInt64().ToString("X") + " (" + a.Popout + ")");
    }

    static void Detach(Attachment a)
    {
        attached.Remove(a.Target);
        if (IsWindow(a.Target))
        {
            SetLayeredWindowAttributes(a.Target, 0, 255, LWA_ALPHA);
            SetWindowLong(a.Target, GWL_EXSTYLE, a.OriginalExStyle);
        }
        StopPeeking(a);
        DropWallpaper(a);
        if (soundWindow == a) soundWindow = null;
        if (!attached.Values.Any(x => x.Pid == a.Pid))
        {
            IntPtr[] hooks;
            if (pidHooks.TryGetValue(a.Pid, out hooks)) foreach (var hook in hooks) UnhookWinEvent(hook);
            pidHooks.Remove(a.Pid);
        }
        if (quitting) return;
        UpdateActive(); // a window past the limit may get a wallpaper now
        MoveSound();
        UpdateIcon();
        UpdateTrayText();
    }

    // Which windows have a wallpaper: the most recently used, up to the window limit. The others are plain Claude
    // windows, and Wallpaper Engine stops drawing for them.
    static void UpdateActive()
    {
        int limit = cfg.MaxWindows <= 0 ? int.MaxValue : cfg.MaxWindows;
        int i = 0;
        foreach (var a in attached.Values.OrderByDescending(x => x.LastActive).ToList())
        {
            bool active = i++ < limit;
            if (active == a.Active) continue; // a wallpaper that failed to open is asked again by the scan
            a.Active = active;
            if (!active) { StopPeeking(a); StopReading(a); DropWallpaper(a); Sync(a); }
            else OpenWallpaper(a);
        }
    }

    static int ShowingCount() { return attached.Values.Count(a => a.Active && Ready(a)); }

    static void UpdateTrayText()
    {
        if (tray == null) return;
        var c = Current();
        string text = !enabled ? "已关闭（Ctrl+Alt+B）"
            : c == null ? "等待 Claude 窗口"
            : c.Peeking ? "偷看中（Ctrl+Alt+K 或点一下壁纸回来）"
            : c.Reading ? "看清字中（Ctrl+Alt+J 回来）"
            : !c.Active ? "这个窗口没垫壁纸（超过窗口数上限）"
            : string.IsNullOrEmpty(c.Wallpaper) ? "还没选壁纸"
            : c.WeOpening ? "正在打开：" + TitleOf(c.Wallpaper)
            : (c.FollowDesktop ? "跟着桌面：" : "我选的：") + TitleOf(c.Wallpaper);
        if (enabled && attached.Count > 1) text = "（" + ShowingCount() + " 个窗口有壁纸）" + text;
        text = AppName + "\n" + text;
        tray.Text = text.Length > 63 ? text.Substring(0, 62) + "…" : text; // a tray tooltip holds 63 characters
    }

    static void DetachAll()
    {
        foreach (var a in attached.Values.ToList()) Detach(a);
    }

    // Every way out the program chooses itself: Claude opaque and Wallpaper Engine's window closed while the
    // background windows still stand, then the message loop ends.
    static void Quit()
    {
        quitting = true;
        DetachAll();
        Application.Exit();
    }

    // Windows calls this from inside the message loop, where an exception would end the process instead
    // of reaching Application.ThreadException: log it and carry on.
    static void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try { HandleWinEvent(ev, hwnd, idObject); }
        catch (Exception ex) { Log(ex.ToString()); }
    }

    static void HandleWinEvent(uint ev, IntPtr hwnd, int idObject)
    {
        if (ev == EVENT_SYSTEM_FOREGROUND)
        {
            // Switching away from a window ends its peek, so Claude is never left invisible behind another one.
            var front = FocusedWindow();
            foreach (var p in attached.Values.ToList()) if (p.Peeking && p != front) StopPeeking(p);
            if (front != null && front.LastActive != activeCount) { front.LastActive = ++activeCount; Activated(); }
            SyncAll();
            return;
        }
        if (idObject != 0) return;
        Attachment a;
        if (ev == EVENT_OBJECT_SHOW && !attached.ContainsKey(hwnd))
        {
            // A Claude window opening: attach now rather than at the next scan.
            if (IsClaudeMain(hwnd)) Attach(hwnd);
            return;
        }
        if (!attached.TryGetValue(hwnd, out a)) return;
        if (ev == EVENT_SYSTEM_MOVESIZESTART) a.Moving = true;
        else if (ev == EVENT_SYSTEM_MOVESIZEEND) a.Moving = false;
        Sync(a);
    }

    // Another Claude window became the current one: it may take a wallpaper from one used longer ago (past the window
    // limit), the sound goes with it, and the tray shows its wallpaper.
    static void Activated()
    {
        UpdateActive();
        MoveSound();
        UpdateIcon();
        UpdateChecks();
        UpdateTrayText();
    }

    static byte ToAlpha(double opacity) { return (byte)Math.Round(Math.Max(0.3, Math.Min(1.0, opacity)) * 255); }

    // While peeking: the peek level, never above what Claude shows otherwise; 0 hides Claude whole.
    static byte PeekAlpha(double peek, double normal)
    {
        return (byte)Math.Round(Math.Max(0, Math.Min(Math.Min(peek, normal), 1.0)) * 255);
    }

    // While reading: the reading level, never below what Claude shows otherwise.
    static byte ReadAlpha(double read, double normal)
    {
        return ToAlpha(Math.Max(read, normal));
    }

    // Honours Windows' "Animation effects" setting: windows fade in, maximize and snap with it.
    static bool Animations()
    {
        int on = 1;
        return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref on, 0) || on != 0;
    }

    // Minimizing and restoring animate under a setting of their own ("Animate windows when minimizing
    // and maximizing"), which can be off while the rest is on.
    static bool MinimizeAnimations()
    {
        var info = new ANIMATIONINFO { Size = Marshal.SizeOf(typeof(ANIMATIONINFO)), MinAnimate = 1 };
        return !SystemParametersInfoAnimation(SPI_GETANIMATION, (uint)info.Size, ref info, 0) || info.MinAnimate != 0;
    }

    static void WriteAlpha(Attachment a, int alpha)
    {
        SetLayeredWindowAttributes(a.Target, 0, (byte)alpha, LWA_ALPHA);
        a.Alpha = alpha;
    }

    const int FadeMs = 180;

    static void SetAlpha(Attachment a, int goal, bool fade)
    {
        if (a.Goal != goal)
        {
            // A new goal restarts the fade from wherever the window is now, so it never jumps.
            a.FadeFrom = a.Alpha;
            a.FadeStart = Environment.TickCount;
            a.Goal = goal;
        }
        if (a.Alpha == goal) return;
        if (!fade || !Animations()) WriteAlpha(a, goal);
        else if (!fadeTimer.Enabled) fadeTimer.Start();
    }

    // Where a fade is after elapsed ms: eased out (cubic), so it starts quickly and settles gently, and it
    // takes the same time however the timer ticks.
    static int FadeAlpha(int from, int goal, int elapsed)
    {
        if (elapsed >= FadeMs) return goal;
        double t = 1 - Math.Max(0, elapsed) / (double)FadeMs;
        return from + (int)Math.Round((goal - from) * (1 - t * t * t));
    }

    // One frame of every running fade.
    static void FadeStep()
    {
        bool running = false;
        int now = Environment.TickCount;
        foreach (var a in attached.Values.ToList())
        {
            if (a.Alpha == a.Goal) continue;
            WriteAlpha(a, FadeAlpha(a.FadeFrom, a.Goal, unchecked(now - a.FadeStart)));
            if (a.Alpha == a.Goal) Sync(a); // a fade to opaque ends by hiding the wallpaper
            else running = true;
        }
        if (!running) fadeTimer.Stop();
    }

    // Claude may rebuild its window (a DPI or monitor change, an update) and drop what was set on it.
    static void Verify(Attachment a)
    {
        int ex = GetWindowLong(a.Target, GWL_EXSTYLE);
        uint key, flags;
        byte alpha;
        bool lost = (ex & WS_EX_LAYERED) == 0;
        if (lost) SetWindowLong(a.Target, GWL_EXSTYLE, ex | WS_EX_LAYERED);
        if (lost || !GetLayeredWindowAttributes(a.Target, out key, out alpha, out flags) || alpha != a.Alpha)
            WriteAlpha(a, a.Alpha);
    }

    static bool Focused(Attachment a) { return a != null && FocusedWindow() == a; }

    // The Claude window in front: the foreground window itself, or the one it belongs to. A popup of Claude's that
    // belongs to no window counts for the one used last: all of Claude's windows are one process, so the pid alone
    // can't tell which.
    static Attachment FocusedWindow()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return null;
        Attachment a;
        if (attached.TryGetValue(fg, out a) || attached.TryGetValue(GetAncestor(fg, GA_ROOTOWNER), out a)) return a;
        uint pid;
        GetWindowThreadProcessId(fg, out pid);
        a = null;
        foreach (var x in attached.Values) if (x.Pid == pid && (a == null || x.LastActive > a.LastActive)) a = x;
        return a;
    }

    static bool WallpaperShown(Attachment a) { return a.We != IntPtr.Zero && IsWindowVisible(a.We); }

    static void HideBg(Attachment a)
    {
        if (WallpaperShown(a)) ShowWindow(a.We, 0);
    }

    // Shows the wallpaper at place, just under its Claude window. Wallpaper Engine's window covers the whole
    // canvas (a new size makes it re-create its render target, so it changes only with Claude's size, and
    // the picture never shifts or rescales while Windows animates) and its region shows just place, with
    // Claude's corners.
    static void PlaceBg(Attachment a, Rectangle place, Rectangle canvas)
    {
        ClipWallpaper(a, place, canvas);
        if (canvas != a.Canvas || !WallpaperShown(a) || GetWindow(a.Target, GW_HWNDNEXT) != a.We)
            SetWindowPos(a.We, a.Target, canvas.X, canvas.Y, canvas.Width, canvas.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOOWNERZORDER);
        a.Canvas = canvas;
        a.Placed = place;
    }

    // The region, in the window's own coordinates: place, cut to Claude's rounded corners. None when that is
    // the whole window. The window owns a region once it has it.
    static void ClipWallpaper(Attachment a, Rectangle place, Rectangle canvas)
    {
        uint dpi = GetDpiForWindow(a.Target);
        int radius = a.Rounded ? (int)Math.Round(8 * (dpi == 0 ? 96 : dpi) / 96.0) : 0; // Windows 11's corner radius
        var clip = new Rectangle(place.X - canvas.X, place.Y - canvas.Y, place.Width, place.Height);
        string key = clip + " " + canvas.Size + " " + radius;
        if (key == a.Region) return;
        IntPtr rgn = IntPtr.Zero;
        if (radius > 0 || clip != new Rectangle(Point.Empty, canvas.Size))
        {
            rgn = CreateRectRgn(clip.Left, clip.Top, clip.Right, clip.Bottom);
            if (radius > 0)
            {
                IntPtr round = CreateRoundRectRgn(0, 0, canvas.Width + 1, canvas.Height + 1, radius * 2, radius * 2);
                CombineRgn(rgn, rgn, round, RGN_AND);
                DeleteObject(round);
            }
        }
        if (SetWindowRgn(a.We, rgn, true) == 0 && rgn != IntPtr.Zero) DeleteObject(rgn);
        a.Region = key;
    }

    // Windows 11 rounds the corners of Claude's window except when it is maximized or snapped.
    static void MatchCorners(Attachment a, Rectangle rect)
    {
        var work = Screen.FromRectangle(rect).WorkingArea;
        int edges = (rect.Left == work.Left ? 1 : 0) + (rect.Right == work.Right ? 1 : 0)
                  + (rect.Top == work.Top ? 1 : 0) + (rect.Bottom == work.Bottom ? 1 : 0);
        a.Rounded = roundedCorners && !IsZoomed(a.Target) && edges < 2;
    }

    static int WindowsBuild()
    {
        try
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                int build;
                return key != null && int.TryParse(key.GetValue("CurrentBuildNumber") as string, out build) ? build : 0;
            }
        }
        catch (Exception) { return 0; }
    }

    // Cloaked: DWM keeps it out of sight, as for a window on another virtual desktop.
    static int CloakedBy(IntPtr h)
    {
        int c;
        return DwmGetWindowAttributeInt(h, DWMWA_CLOAKED, out c, sizeof(int)) == 0 ? c : 0;
    }

    static void SyncAll()
    {
        foreach (var a in attached.Values.ToList()) Sync(a);
    }

    // The rule throughout: Claude shows the desktop through itself as little as Windows allows. The wallpaper
    // comes in behind an opaque window, which then fades to its opacity, and never shows outside it.
    static void Sync(Attachment a)
    {
        SyncWindow(a);
        if (attached.ContainsKey(a.Target) && IsWindow(a.Target)) ClickThrough(a, a.Peeking);
    }

    // While Claude is invisible for a peek, clicks go through it to the wallpaper (which ends the peek)
    // instead of pressing buttons nobody can see.
    static void ClickThrough(Attachment a, bool on)
    {
        int ex = GetWindowLong(a.Target, GWL_EXSTYLE);
        int want = on || (a.OriginalExStyle & WS_EX_TRANSPARENT) != 0 ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT;
        if (want != ex) SetWindowLong(a.Target, GWL_EXSTYLE, want);
    }

    static void SyncWindow(Attachment a)
    {
        if (!IsWindow(a.Target)) { Detach(a); return; }
        if (a.We != IntPtr.Zero && !IsWindow(a.We))
        {
            // Wallpaper Engine closed its window (it quit, or reloaded): opaque until it is asked again.
            Log("Wallpaper Engine's window went away (" + a.Popout + ")");
            a.We = IntPtr.Zero;
            a.WeFile = null;
            UpdateTrayText();
        }
        bool minimized = IsIconic(a.Target);
        if (!IsWindowVisible(a.Target) || minimized || CloakedBy(a.Target) != 0)
        {
            // Hidden, minimized or on another virtual desktop: opaque now, so its restore animation runs opaque too.
            StopPeeking(a);
            a.Shown = false;
            a.WasMinimized = minimized;
            SetAlpha(a, 255, false);
            HideBg(a);
            return;
        }

        RECT r;
        if (DwmGetWindowAttribute(a.Target, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) != 0) return;
        var rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        int now = Environment.TickCount;
        bool holding = unchecked(a.HoldUntil - now) > 0;

        if (!a.Shown)
        {
            // Opening and restoring animate in DWM while the window already reports where it ends, so a
            // wallpaper there would show around it: it stays opaque without one until the animation is over.
            // Without the animation there is nothing to wait for.
            a.Shown = true;
            bool animates = a.WasMinimized ? MinimizeAnimations() : Animations();
            a.Landing = animates;
            a.HoldUntil = animates ? now + AnimationHoldMs : now;
            holding = animates;
        }
        else if (rect.Size != a.Last.Size && !a.Moving && WallpaperShown(a) && Animations())
        {
            // Maximizing, restoring down and snapping animate a picture of the window taken before, with
            // the opacity it had then, between its old and new frame: making it opaque now would not show.
            // That picture always covers what both frames share, so the wallpaper stays just there meanwhile.
            a.HoldRect = Rectangle.Intersect(holding ? a.HoldRect : a.Placed, rect);
            a.HoldUntil = now + AnimationHoldMs;
            holding = true;
        }
        // A plain move does not animate: the wallpaper simply follows below.
        if (holding && !holdTimer.Enabled) holdTimer.Start();
        if (!holding) a.Landing = false;
        a.Last = rect;

        if (!enabled || !a.Active || !Ready(a) || a.Moving) StopPeeking(a); // nothing to look at, or a drag of an invisible window
        if (!enabled || !a.Active || !Ready(a) || a.Moving || a.Landing)
        {
            // Off (or no wallpaper yet) fades out; a drag (like Windows' own acrylic) or a landing turns opaque at once.
            SetAlpha(a, 255, !a.Moving && !a.Landing);
            if (a.Alpha == 255) { HideBg(a); a.Placed = Rectangle.Empty; }
            return;
        }

        MatchCorners(a, rect);
        if (holding)
        {
            if (a.HoldRect.IsEmpty) { HideBg(a); a.Placed = Rectangle.Empty; }
            else PlaceBg(a, a.HoldRect, rect);
            return; // the opacity stays as it was, so the animation lands without a flash
        }
        PlaceBg(a, rect, rect);
        double normal = Focused(a) ? a.Focused : a.Unfocused;
        SetAlpha(a, a.Peeking ? PeekAlpha(a.Peek, normal) : a.Reading ? ReadAlpha(a.Read, normal) : ToAlpha(normal), true);
    }

    // Reading (Ctrl+Alt+J): the other way from a peek. Windows fades a window only as a whole, so the words cannot
    // turn solid alone; Claude fades up to the reading level instead, and the wallpaper dims behind it. Stays on, in
    // Claude and out of it, until pressed again or a peek starts. Acts on the current window.
    static void Read()
    {
        var a = Current();
        if (a != null && a.Reading) { StopReading(a); Sync(a); return; }
        if (!enabled || a == null || !a.Active)
        {
            tray.ShowBalloonTip(3000, AppName, a == null ? "没找到 Claude 窗口。"
                : "这个窗口没垫壁纸，Claude 本来就是不透明的。", ToolTipIcon.Info);
            return;
        }
        StopPeeking(a);
        a.Reading = true;
        UpdateChecks();
        UpdateTrayText();
        Sync(a);
    }

    static void StopReading(Attachment a)
    {
        if (!a.Reading) return;
        a.Reading = false;
        UpdateChecks();
        UpdateTrayText();
    }

    // Peek: Claude fades out completely so the whole wallpaper shows, and fades back on the next press, a
    // click on the wallpaper, or a switch to another program. Windows fades a window as a whole, so this is
    // the only way to see the wallpaper unveiled; Claude's text goes with its background. Acts on the current window.
    static void Peek()
    {
        var a = Current();
        if (a != null && a.Peeking) { StopPeeking(a); Sync(a); return; }
        if (a == null || !enabled || !a.Active || !Ready(a))
        {
            tray.ShowBalloonTip(3000, AppName, !enabled ? "壁纸关着，先按 Ctrl+Alt+B 打开。"
                : a == null ? "没找到 Claude 窗口。" : !a.Active ? "这个窗口没垫壁纸（超过窗口数上限）。"
                : "壁纸还没加载好，稍等一下。", ToolTipIcon.Info);
            return;
        }
        if (IsIconic(a.Target) || !IsWindowVisible(a.Target)) return;
        if (mouseHook == IntPtr.Zero) mouseHook = SetWindowsHookEx(WH_MOUSE_LL, mouseProc, GetModuleHandle(null), 0);
        if (mouseHook == IntPtr.Zero) Log("Could not watch the mouse; a click will not end the peek");
        StopReading(a);
        a.Peeking = true;
        UpdateChecks();
        UpdateTrayText();
        Sync(a);
    }

    static bool AnyPeeking() { return attached.Values.Any(x => x.Peeking); }

    // Only the flag and the mouse hook: the caller syncs, or is inside a sync already.
    static void StopPeeking(Attachment a)
    {
        if (!a.Peeking) return;
        a.Peeking = false;
        UpdateChecks();
        if (swallowUp == 0 && !AnyPeeking()) Unhook(); // else once that button-up has gone by
        UpdateTrayText();
    }

    // The tray menu's ticks show the current window.
    static void UpdateChecks()
    {
        var c = Current();
        if (peekItem != null) peekItem.Checked = c != null && c.Peeking;
        if (readItem != null) readItem.Checked = c != null && c.Reading;
    }

    static void Unhook()
    {
        if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
        mouseHook = IntPtr.Zero;
        swallowUp = 0;
    }

    // While peeking, a click where the invisible Claude window is only brings it back: the click (and its
    // button-up) is kept from whatever lies under it. Runs on the UI thread, inside Windows' input path, so
    // it only posts the work.
    static IntPtr OnMouse(int code, IntPtr msg, IntPtr data)
    {
        if (code >= 0)
        {
            int m = (int)msg;
            if (swallowUp != 0 && m == swallowUp)
            {
                swallowUp = 0;
                if (!AnyPeeking()) ui.Post(_ => { if (!AnyPeeking()) Unhook(); }, null);
                return (IntPtr)1;
            }
            if (m == WM_LBUTTONDOWN || m == WM_RBUTTONDOWN || m == WM_MBUTTONDOWN)
            {
                var p = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(data, typeof(MSLLHOOKSTRUCT));
                foreach (var a in attached.Values)
                {
                    if (!a.Peeking || !a.Last.Contains(p.X, p.Y) || OverClaude(a.Target, p.X, p.Y)) continue;
                    swallowUp = m + 1; // WM_xBUTTONUP
                    var clicked = a;
                    ui.Post(_ => PeekClicked(clicked), null);
                    return (IntPtr)1;
                }
            }
        }
        return CallNextHookEx(mouseHook, code, msg, data);
    }

    // Whether the click lands on a window above Claude, such as a desktop pet sitting on it or a topmost window: that window
    // keeps its click while peeking. Claude itself is click-through then, so the point otherwise finds what lies below it.
    static bool OverClaude(IntPtr claude, int x, int y)
    {
        var top = GetAncestor(WindowFromPoint(new POINT { X = x, Y = y }), GA_ROOT);
        if (top == IntPtr.Zero || top == claude) return false;
        int steps = 0;
        for (var h = GetWindow(claude, GW_HWNDPREV); h != IntPtr.Zero && steps < 4096; h = GetWindow(h, GW_HWNDPREV), steps++)
            if (h == top) return true;
        return false;
    }

    static void PeekClicked(Attachment a)
    {
        if (!a.Peeking || !attached.ContainsKey(a.Target)) return;
        StopPeeking(a);
        Sync(a);
        SetForegroundWindow(a.Target);
    }

    static void Toggle()
    {
        enabled = !enabled;
        enabledItem.Checked = enabled;
        if (enabled)
        {
            foreach (var a in attached.Values) a.Active = false; // so UpdateActive opens each one's wallpaper again
            UpdateActive();
        }
        SyncAll();               // fades Claude back to opaque when turned off
        if (!enabled) foreach (var a in attached.Values.ToList()) CloseWallpaper(a); // and Wallpaper Engine stops drawing
        SyncAll();
        UpdateTrayText();
    }

    // ---------------- tray ----------------

    static Image LoadPreview(string path, int w, int h)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            using (var src = Image.FromStream(new MemoryStream(File.ReadAllBytes(path)))) // holds no lock on the file
            {
                var bmp = new Bitmap(w, h);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    // Cover: crop the middle to the thumbnail's shape.
                    float s = Math.Max((float)w / src.Width, (float)h / src.Height);
                    float sw = w / s, sh = h / s;
                    g.DrawImage(src, new RectangleF(0, 0, w, h), new RectangleF((src.Width - sw) / 2, (src.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel);
                }
                return bmp;
            }
        }
        catch (Exception) { return null; }
    }

    // What the current window plays (the wallpaper picked last when there is no Claude window).
    static string CurrentWallpaper()
    {
        var c = Current();
        return c != null ? c.Wallpaper : cfg.Wallpaper;
    }

    // Tray icon cut from the middle of the current window's wallpaper preview; the program's own icon when there is none.
    static void UpdateIcon()
    {
        if (tray == null) return;
        var w = Find(CurrentWallpaper());
        Icon icon = null;
        using (var img = w == null ? null : LoadPreview(w.Preview, 32, 32))
            if (img != null)
            {
                IntPtr h = ((Bitmap)img).GetHicon();
                icon = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
            }
        if (icon == null) icon = (Icon)SystemIcons.Application.Clone();
        var old = tray.Icon;
        tray.Icon = icon;
        if (old != null) old.Dispose();
    }

    static bool StartsWithWindows()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            return key != null && key.GetValue(RunValue) != null;
    }

    static void SetStartsWithWindows(bool on)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) key.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"");
            else key.DeleteValue(RunValue, false);
        }
    }

    static bool RunningAsExe()
    {
        return Path.GetFileName(Application.ExecutablePath).Equals("ClaudeWEBg.exe", StringComparison.OrdinalIgnoreCase);
    }

    static string Version()
    {
        return ((AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
            typeof(ClaudeWEBg).Assembly, typeof(AssemblyInformationalVersionAttribute))).InformationalVersion;
    }

    static ToolStripMenuItem ChoiceMenu(string title, string[] labels, Func<int, bool> isChecked, Action<int> choose)
    {
        var menu = new ToolStripMenuItem(title);
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            if (labels[i] == "-") { menu.DropDownItems.Add(new ToolStripSeparator()); continue; }
            var item = new ToolStripMenuItem(labels[i]);
            item.Click += (s, e) => choose(index);
            menu.DropDownItems.Add(item);
        }
        menu.DropDownOpening += (s, e) =>
        {
            for (int i = 0; i < menu.DropDownItems.Count; i++)
            {
                var item = menu.DropDownItems[i] as ToolStripMenuItem;
                if (item != null) item.Checked = isChecked(i);
            }
        };
        return menu;
    }

    static ToolStripMenuItem LevelMenu(string title, double[] levels, Func<double> get, Action<double> set)
    {
        var labels = levels.Select(v => (int)Math.Round(v * 100) + "%").ToArray();
        return ChoiceMenu(title, labels, i => Math.Abs(get() - levels[i]) < 0.001, i => set(levels[i]));
    }

    static readonly string[] TypeOrder = { "scene", "video", "web" };
    static readonly Dictionary<string, string> TypeNames = new Dictionary<string, string> { { "scene", "场景" }, { "video", "视频" }, { "web", "网页" } };

    // The wallpaper list, rebuilt each time it opens (new subscriptions show up), with preview thumbnails.
    static void FillWallpaperMenu(ToolStripMenuItem menu)
    {
        var old = menu.DropDownItems.Cast<ToolStripItem>().ToArray();
        menu.DropDownItems.Clear();
        foreach (var item in old) DisposeItem(item);
        RescanWallpapers();
        var thumb = new Size(64, 36);
        var playing = CurrentWallpaper();

        var groups = new List<KeyValuePair<string, List<Wallpaper>>>();
        foreach (var t in TypeOrder) groups.Add(new KeyValuePair<string, List<Wallpaper>>(TypeNames[t], wallpapers.Where(w => !w.Builtin && w.Type == t).ToList()));
        groups.Add(new KeyValuePair<string, List<Wallpaper>>("Wallpaper Engine 自带", wallpapers.Where(w => w.Builtin).ToList()));
        foreach (var g in groups)
        {
            if (g.Value.Count == 0) continue;
            var sub = new ToolStripMenuItem(g.Key + "（" + g.Value.Count + "）");
            var items = g.Value;
            sub.DropDown.ImageScalingSize = thumb;
            sub.DropDownOpening += (s, e) =>
            {
                if (sub.DropDownItems.Count > 0 && !(sub.DropDownItems[0] is ToolStripMenuItem && sub.DropDownItems[0].Tag == null)) return;
                sub.DropDownItems.Clear();
                foreach (var w in items)
                {
                    var file = w.File;
                    var item = new ToolStripMenuItem(w.Title, LoadPreview(w.Preview, thumb.Width, thumb.Height)) { Tag = w, ImageScaling = ToolStripItemImageScaling.None };
                    item.Checked = SameFile(file, playing);
                    item.Click += (s2, e2) => PickWallpaper(Current(), file);
                    sub.DropDownItems.Add(item);
                }
            };
            sub.DropDownItems.Add(new ToolStripMenuItem("…")); // a placeholder so the arrow shows; filled on opening
            if (g.Value.Any(w => SameFile(w.File, playing))) sub.Checked = true;
            menu.DropDownItems.Add(sub);
        }
        if (wallpapers.Count == 0) menu.DropDownItems.Add(new ToolStripMenuItem("没找到壁纸（Wallpaper Engine 装了吗？）") { Enabled = false });
    }

    static void DisposeItem(ToolStripItem item)
    {
        var mi = item as ToolStripMenuItem;
        if (mi != null)
        {
            var children = mi.DropDownItems.Cast<ToolStripItem>().ToArray();
            mi.DropDownItems.Clear();
            foreach (var child in children) DisposeItem(child);
            if (mi.Image != null) { var img = mi.Image; mi.Image = null; img.Dispose(); }
        }
        item.Dispose();
    }

    static ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        enabledItem = new ToolStripMenuItem("启用") { Checked = true, ShortcutKeyDisplayString = "Ctrl+Alt+B" };
        enabledItem.Click += (s, e) => Toggle();
        menu.Items.Add(enabledItem);
        menu.Items.Add(new ToolStripSeparator());

        // From here down to the opacities, everything is the current window's own. With more than one Claude window
        // the menu says so: the current one is the one used last (the menu itself takes the focus from it).
        var whichItem = new ToolStripMenuItem("下面这些只改当前窗口（最后用过的那个）") { Enabled = false };
        menu.Items.Add(whichItem);
        menu.Opening += (s, e) => whichItem.Visible = attached.Count > 1;
        peekItem = new ToolStripMenuItem("偷看壁纸") { ShortcutKeyDisplayString = "Ctrl+Alt+K" };
        peekItem.Click += (s, e) => Peek();
        menu.Items.Add(peekItem);
        readItem = new ToolStripMenuItem("看清字") { ShortcutKeyDisplayString = "Ctrl+Alt+J" };
        readItem.Click += (s, e) => Read();
        menu.Items.Add(readItem);
        menu.Opening += (s, e) => UpdateChecks();
        menu.Items.Add(new ToolStripSeparator());

        // Where the wallpaper comes from: two choices, Ctrl+Alt+W switches between them.
        followItem = new ToolStripMenuItem("跟着桌面");
        followItem.Click += (s, e) => { if (!Following()) SwitchSource(); };
        menu.Items.Add(followItem);
        mineItem = new ToolStripMenuItem("我选的");
        mineItem.Click += (s, e) => { if (Following()) SwitchSource(); };
        menu.Items.Add(mineItem);
        menu.Opening += (s, e) =>
        {
            var c = Current();
            var desktop = DesktopWallpaperOf(c);
            bool follow = Following();
            var custom = c != null ? c.Custom : cfg.Custom;
            bool hasCustom = !string.IsNullOrEmpty(custom) && File.Exists(custom);
            followItem.Text = "跟着桌面：" + (desktop == null ? "读不到" : TitleOf(desktop));
            followItem.Enabled = desktop != null && c != null;
            followItem.Checked = follow;
            mineItem.Text = "我选的：" + (hasCustom ? TitleOf(custom) : "还没选（在「选壁纸」里挑一张）");
            mineItem.Enabled = hasCustom && c != null;
            mineItem.Checked = !follow;
            // The key goes to the other one: that is where it switches to.
            followItem.ShortcutKeyDisplayString = switchKey && !follow ? "Ctrl+Alt+W" : null;
            mineItem.ShortcutKeyDisplayString = switchKey && follow ? "Ctrl+Alt+W" : null;
        };

        var wallMenu = new ToolStripMenuItem("选壁纸");
        wallMenu.DropDownItems.Add(new ToolStripMenuItem("…"));
        wallMenu.DropDownOpening += (s, e) => FillWallpaperMenu(wallMenu);
        menu.Items.Add(wallMenu);
        menu.Items.Add("随机换一张", null, (s, e) => { RescanWallpapers(); NextWallpaper(Current()); });
        var rotateLabels = new[] { "关", "每 15 分钟", "每 30 分钟", "每小时" };
        var rotateMinutes = new[] { 0, 15, 30, 60 };
        menu.Items.Add(ChoiceMenu("自动轮换", rotateLabels,
            i => { var c = Current(); return (c != null ? c.RotateMinutes : cfg.RotateMinutes) == rotateMinutes[i]; },
            i => SetRotation(Current(), rotateMinutes[i])));
        menu.Items.Add("重新加载壁纸", null, (s, e) =>
        {
            var c = Current();
            if (c == null) return;
            CloseWallpaper(c);
            Sync(c);
            OpenWallpaper(c);
        });
        menu.Items.Add(new ToolStripSeparator());

        // Each opacity is set on the current window and kept as the one new windows start with.
        var opacities = new[] { 0.4, 0.5, 0.55, 0.6, 0.7, 0.75, 0.8, 0.85, 0.88, 0.9, 0.95, 1.0 };
        menu.Items.Add(LevelMenu("用 Claude 时的不透明度", opacities,
            () => { var c = Current(); return c != null ? c.Focused : cfg.Focused; },
            v => { var c = Current(); cfg.Focused = v; if (c != null) c.Focused = v; Saved(c); }));
        menu.Items.Add(LevelMenu("切到别的程序时的不透明度", opacities,
            () => { var c = Current(); return c != null ? c.Unfocused : cfg.Unfocused; },
            v => { var c = Current(); cfg.Unfocused = v; if (c != null) c.Unfocused = v; Saved(c); }));
        var peekLevels = new[] { 0.2, 0.3, 0.4, 0.0 };
        menu.Items.Add(ChoiceMenu("偷看时的不透明度", new[] { "20%", "30%（字还看得清）", "40%", "0%（全透明，字也看不见）" },
            i => { var c = Current(); return Math.Abs((c != null ? c.Peek : cfg.Peek) - peekLevels[i]) < 0.001; },
            i => { var c = Current(); cfg.Peek = peekLevels[i]; if (c != null) c.Peek = peekLevels[i]; Saved(c); }));
        var readLevels = new[] { 0.7, 0.85, 1.0 };
        menu.Items.Add(ChoiceMenu("看清字时的不透明度", new[] { "70%", "85%", "100%（完全不透明）" },
            i => { var c = Current(); return Math.Abs((c != null ? c.Read : cfg.Read) - readLevels[i]) < 0.001; },
            i => { var c = Current(); cfg.Read = readLevels[i]; if (c != null) c.Read = readLevels[i]; Saved(c); }));
        menu.Items.Add(new ToolStripSeparator());

        // Off by default: with the desktop playing the same wallpaper, its sound would come twice. With several
        // windows, only the current one's sounds.
        var soundItem = new ToolStripMenuItem("壁纸声音（当前窗口后面这张）");
        soundItem.Click += (s, e) => SetSound(!cfg.Sound);
        menu.Items.Add(soundItem);
        menu.Opening += (s, e) => soundItem.Checked = cfg.Sound;
        var limits = new[] { 1, 2, 3, 0 };
        menu.Items.Add(ChoiceMenu("最多垫几个窗口", new[] { "1 个（最后用过的那个）", "2 个", "3 个", "全部" },
            i => cfg.MaxWindows == limits[i],
            i =>
            {
                cfg.MaxWindows = limits[i];
                cfg.Save();
                Log("Window limit: " + (limits[i] == 0 ? "all" : limits[i].ToString()));
                UpdateActive();
                SyncAll();
                UpdateTrayText();
            }));
        menu.Items.Add(new ToolStripSeparator());

        var startupItem = new ToolStripMenuItem("开机自启");
        startupItem.Click += (s, e) =>
        {
            try { SetStartsWithWindows(!StartsWithWindows()); }
            catch (Exception ex) { MessageBox.Show("改不了：\n" + ex.Message, AppName); }
        };
        menu.Items.Add(startupItem);

        menu.Opening += (s, e) =>
        {
            startupItem.Enabled = RunningAsExe();
            startupItem.Checked = StartsWithWindows();
        };
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add("打开设置文件夹", null, (s, e) => Process.Start("explorer.exe", "\"" + appDir + "\""));
        menu.Items.Add("关于 " + AppName + " " + Version(), null, (s, e) => MessageBox.Show(
            AppName + " " + Version() + "\n\n在 Claude 桌面端窗口后面播放 Wallpaper Engine 壁纸。\n" +
            "非官方工具，与 Anthropic、Wallpaper Engine 无关。\n\n基于 NQK923/claude-desktop-background（MIT）。",
            "关于", MessageBoxButtons.OK, MessageBoxIcon.Information));
        menu.Items.Add("退出（恢复 Claude 窗口）", null, (s, e) => Quit());
        return menu;
    }

    // ClaudeWEBg.exe                 runs the background
    // ClaudeWEBg.exe --toggle|--peek|--read|--switch|--next  sends that to the running one (for other hotkey tools or a Stream Deck)
    // ClaudeWEBg.exe --restore        exits the running one, or makes Claude opaque if none runs (it was killed)
    [STAThread]
    public static int Main(string[] args)
    {
        string arg = args.Length > 0 ? args[0].TrimStart('-', '/').ToLowerInvariant() : "";
        if (arg == "") { Run(AppDomain.CurrentDomain.BaseDirectory); return 0; }

        int cmd = arg == "toggle" ? CmdToggle : arg == "next" ? CmdNext : arg == "peek" ? CmdPeek : arg == "read" ? CmdRead
            : arg == "switch" ? CmdSwitch : arg == "restore" || arg == "exit" ? CmdExit : 0;
        if (cmd == 0)
        {
            MessageBox.Show("用法：ClaudeWEBg.exe [--toggle | --peek | --read | --switch | --next | --restore]", AppName);
            return 2;
        }
        var running = FindWindow(null, HostTitle);
        if (running != IntPtr.Zero) PostMessage(running, WM_APP_COMMAND, (IntPtr)cmd, IntPtr.Zero);
        else if (cmd == CmdExit) RestoreClaude();
        return 0;
    }

    // Settings and log live next to the program, or in %LOCALAPPDATA%\ClaudeWEBg when that folder cannot
    // be written (Program Files, a read-only share).
    static string DataDir(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, ".claude-we-bg-write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return dir;
        }
        catch (Exception)
        {
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeWEBg");
            Directory.CreateDirectory(local);
            return local;
        }
    }

    public static void Run(string dir)
    {
        bool first;
        var mutex = new Mutex(true, "Local\\ClaudeWEBg", out first);
        if (!first)
        {
            // Already running: have that one point at its tray icon instead of doing nothing.
            var running = FindWindow(null, HostTitle);
            if (running != IntPtr.Zero) PostMessage(running, WM_APP_COMMAND, (IntPtr)CmdAlready, IntPtr.Zero);
            return;
        }

        // Per-monitor v2, so rects are physical pixels; Windows 10 before 1703 lacks it and falls back.
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
        catch (EntryPointNotFoundException) { }
        Application.EnableVisualStyles();

        appDir = DataDir(dir);
        logPath = Path.Combine(appDir, "claude-we-bg.log");
        bool firstRun = !File.Exists(Path.Combine(appDir, "settings.ini"));
        cfg = Settings.Load(appDir);
        Log("Started " + Version());

        host = new HostWindow();
        ui = new WindowsFormsSynchronizationContext();
        tray = new NotifyIcon { Text = AppName, Visible = true };
        tray.ContextMenuStrip = BuildMenu();
        tray.DoubleClick += (s, e) => Toggle();
        rotateTimer = new Timer { Interval = 30000 }; // each window keeps its own rotation; this checks which are due
        rotateTimer.Tick += (s, e) => RotateTick();
        fadeTimer = new Timer { Interval = 15 };
        fadeTimer.Tick += (s, e) => FadeStep();
        holdTimer = new Timer { Interval = 50 };
        holdTimer.Tick += (s, e) =>
        {
            SyncAll();
            int now = Environment.TickCount;
            if (!attached.Values.Any(a => unchecked(a.HoldUntil - now) > 0)) holdTimer.Stop();
        };
        openTimer = new Timer { Interval = 100 }; // Wallpaper Engine's window shows framed until it is taken in
        openTimer.Tick += (s, e) => OpenTick();
        volumeTimer = new Timer { Interval = 2500 };
        volumeTimer.Tick += (s, e) => VolumeTick();

        RescanWallpapers();
        // First run: start with what Wallpaper Engine already shows on the main screen. (A window that follows the
        // desktop starts with what its own screen shows: see Add.)
        if (string.IsNullOrEmpty(cfg.Wallpaper) || !File.Exists(cfg.Wallpaper))
        {
            var desktop = DesktopFor(ReadWeConfig(), null);
            cfg.Wallpaper = desktop != null && File.Exists(desktop) ? desktop : wallpapers.Select(w => w.File).FirstOrDefault() ?? "";
            if (firstRun && desktop != null) cfg.FollowDesktop = true;
            cfg.Save();
        }
        UpdateIcon();
        UpdateTrayText();
        rotateTimer.Start();

        bool hotkey = RegisterHotKey(host.Handle, HotkeyToggle, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.B);
        bool peekKey = RegisterHotKey(host.Handle, HotkeyPeek, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.K);
        if (!peekKey) peekItem.ShortcutKeyDisplayString = null;
        switchKey = RegisterHotKey(host.Handle, HotkeySwitch, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.W);
        bool readKey = RegisterHotKey(host.Handle, HotkeyRead, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.J);
        if (!readKey) readItem.ShortcutKeyDisplayString = null;
        var taken = new[] { hotkey ? null : "Ctrl+Alt+B", peekKey ? null : "Ctrl+Alt+K", switchKey ? null : "Ctrl+Alt+W",
            readKey ? null : "Ctrl+Alt+J" }.Where(k => k != null).ToArray();
        if (string.IsNullOrEmpty(cfg.Wallpaper))
            tray.ShowBalloonTip(8000, AppName, "没找到 Wallpaper Engine 的壁纸。装好 Wallpaper Engine 后，右键托盘图标「选壁纸」。", ToolTipIcon.Info);
        else if (firstRun)
            tray.ShowBalloonTip(8000, AppName + "已启动",
                "正在 Claude 后面播放：" + TitleOf(cfg.Wallpaper) + "。右键托盘图标换壁纸、调透明度" +
                (hotkey ? "；Ctrl+Alt+B 开关" : "") + (peekKey ? "；Ctrl+Alt+K 偷看壁纸" : "") + "。", ToolTipIcon.Info);
        else if (taken.Length > 0)
            tray.ShowBalloonTip(5000, AppName, string.Join("、", taken) + " 被别的程序占用了，用托盘菜单代替。", ToolTipIcon.Info);

        globalHooks.Add(SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, winEventProc, 0, 0, WINEVENT_SKIPOWNPROCESS));
        globalHooks.Add(SetWinEventHook(EVENT_SYSTEM_MOVESIZESTART, EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, winEventProc, 0, 0, WINEVENT_SKIPOWNPROCESS));
        globalHooks.Add(SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, winEventProc, 0, 0, WINEVENT_SKIPOWNPROCESS));
        globalHooks.Add(SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, winEventProc, 0, 0, WINEVENT_SKIPOWNPROCESS));

        // Every 2 seconds, and once right away: attach Claude windows that opened, check the attached ones
        // for anything an event missed, and ask Wallpaper Engine again for a wallpaper whose window went away.
        Action scan = () =>
        {
            // Bottom first, so the window on top counts as the one used last.
            var found = FindClaudeWindows().Where(h => !attached.ContainsKey(h)).Reverse().ToList();
            foreach (var h in found) Add(h);
            if (found.Count > 0) Activated();
            foreach (var a in attached.Values.ToList())
            {
                if (IsWindow(a.Target) && enabled) Verify(a);
                Sync(a);
            }
            foreach (var a in attached.Values.ToList())
            {
                if (!enabled || !a.Active || !IsWindow(a.Target)) continue;
                if (!a.WeOpening && !Ready(a) && unchecked(Environment.TickCount - a.WeAskedAt) > ReopenAfterMs)
                    OpenWallpaper(a);
                // The Claude window went to another virtual desktop and its wallpaper's window, which is not ours
                // to move, stayed behind: Wallpaper Engine opens a new one on the desktop in view.
                else if (Ready(a) && WallpaperShown(a) && CloakedBy(a.Target) == 0 && (CloakedBy(a.We) & DWM_CLOAKED_SHELL) != 0)
                {
                    Log("Claude window 0x" + a.Target.ToInt64().ToString("X") + " is on another virtual desktop than its wallpaper: reopening it there");
                    CloseWallpaper(a);
                    Sync(a);
                    OpenWallpaper(a);
                }
            }
            if (claudePids.Count > 64) claudePids.Clear(); // forget pids of processes long gone
        };
        var timer = new Timer { Interval = 2000 };
        timer.Tick += (s, e) => { scan(); FollowDesktop(); };

        // Restore the Claude window on every way out the process can still see.
        Application.ApplicationExit += (s, e) =>
        {
            quitting = true;
            DetachAll();
            Unhook();
            timer.Stop();
            foreach (var hook in globalHooks) UnhookWinEvent(hook);
            tray.Visible = false;
            Log("Exited");
        };
        Application.ThreadException += (s, e) => Log(e.Exception.ToString()); // keep running
        // These can run on another thread as the process ends, so they only make Claude opaque again.
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log(e.ExceptionObject.ToString()); RestoreTargets(); };
        AppDomain.CurrentDomain.ProcessExit += (s, e) => RestoreTargets();
        SystemEvents.SessionEnding += (s, e) => { RestoreTargets(); ui.Post(_ => Quit(), null); };

        // Wallpaper windows of ours left from before (this program was killed): closed, never taken in.
        foreach (var left in FindPopouts(null)) { leftovers.Add(left); PostMessage(left, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }
        scan();
        timer.Start();
        Application.Run();
        GC.KeepAlive(mutex);
    }
}
