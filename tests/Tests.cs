using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;

// Tests the parts of ClaudeWEBg.exe that need no Claude window and no Wallpaper Engine: settings, the data
// folder, fading, process checks, and finding wallpapers in a fake Steam library built in a temp folder.
// Run with tests\run-tests.ps1; exits with the failure count.
static class Tests
{
    const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
    static Type app;
    static int failures;
    static string dir;

    static void Check(string label, bool ok)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + label);
        if (!ok) failures++;
    }

    static object Call(string name, params object[] args) { return app.GetMethod(name, Any).Invoke(null, args); }

    [STAThread]
    static int Main(string[] args)
    {
        app = Assembly.LoadFrom(args[0]).GetType("ClaudeWEBg");
        dir = Path.Combine(Path.GetTempPath(), "ClaudeWEBgTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            SettingsFile();
            DataFolder();
            Fading();
            Processes();
            LibraryFolders();
            Projects();
            Listing();
            DesktopWallpaper();
        }
        catch (Exception ex) { Check("no exception: " + ex, false); }
        finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        Console.WriteLine(failures == 0 ? "All tests passed" : failures + " test(s) failed");
        return failures;
    }

    static Type SettingsType() { return app.GetNestedType("Settings", Any); }
    static object LoadSettings(string folder) { return SettingsType().GetMethod("Load").Invoke(null, new object[] { folder }); }
    static object Field(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }

    static void SettingsFile()
    {
        string folder = Path.Combine(dir, "settings");
        Directory.CreateDirectory(folder);
        string wall = @"D:\Steam Library\steamapps\workshop\content\431960\123\scene.pkg";
        File.WriteAllText(Path.Combine(folder, "settings.ini"),
            "wallpaper=" + wall + "\nfocused=0.9\nunfocused=0.1\npeek=0.2\nrotateMinutes=-5\nfollowDesktop=1\nhideInCapture=1\nunknown=1\n");
        var s = LoadSettings(folder);
        Check("wallpaper path kept as is", (string)Field(s, "Wallpaper") == wall);
        Check("opacity read", (double)Field(s, "Focused") == 0.9);
        Check("opacity clamped", (double)Field(s, "Unfocused") == 0.3);
        Check("peek level read", (double)Field(s, "Peek") == 0.2);
        Check("negative rotation clamped", (int)Field(s, "RotateMinutes") == 0);

        SettingsType().GetMethod("Save").Invoke(s, null);
        SettingsType().GetMethod("Save").Invoke(s, null); // the second save replaces the first
        var again = LoadSettings(folder);
        Check("save round-trips", (double)Field(again, "Focused") == 0.9 && (string)Field(again, "Wallpaper") == wall
            && (double)Field(again, "Peek") == 0.2 && (bool)Field(again, "FollowDesktop"));
        Check("no own pick yet while following", (string)Field(again, "Custom") == "");

        string mine = @"D:\Steam Library\steamapps\workshop\content\431960\456\scene.pkg";
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "wallpaper=" + wall + "\nfollowDesktop=1\ncustom=" + mine + "\n");
        var withMine = LoadSettings(folder);
        SettingsType().GetMethod("Save").Invoke(withMine, null);
        Check("own pick kept while following the desktop", (string)Field(LoadSettings(folder), "Custom") == mine);
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "wallpaper=" + wall + "\nfollowDesktop=0\n");
        Check("an older file's chosen wallpaper becomes the own pick", (string)Field(LoadSettings(folder), "Custom") == wall);
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "followDesktop=0\n");
        Check("following the desktop can be turned off", !(bool)Field(LoadSettings(folder), "FollowDesktop"));
        Check("no temporary file left", !File.Exists(Path.Combine(folder, "settings.ini.tmp")));

        File.WriteAllText(Path.Combine(folder, "settings.ini"), "peek=0\n");
        Check("peek 0 (hide Claude whole) is allowed", (double)Field(LoadSettings(folder), "Peek") == 0);
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "peek=-1\n");
        Check("negative peek clamped to 0", (double)Field(LoadSettings(folder), "Peek") == 0);

        File.WriteAllText(Path.Combine(folder, "settings.ini"), "read=0.7\n");
        var reader = LoadSettings(folder);
        SettingsType().GetMethod("Save").Invoke(reader, null);
        Check("reading level read and kept", (double)Field(LoadSettings(folder), "Read") == 0.7);
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "read=0.1\n");
        Check("reading level clamped to 50%", (double)Field(LoadSettings(folder), "Read") == 0.5);
        Check("reading level defaults to 85%", (double)Field(LoadSettings(Path.Combine(dir, "missing")), "Read") == 0.85);

        var fresh = LoadSettings(Path.Combine(dir, "missing"));
        Check("defaults without a file", (double)Field(fresh, "Focused") == 0.88 && (double)Field(fresh, "Unfocused") == 0.75
            && (double)Field(fresh, "Peek") == 0.3 && (string)Field(fresh, "Wallpaper") == "" && (int)Field(fresh, "RotateMinutes") == 0
            && !(bool)Field(fresh, "FollowDesktop"));
        Check("silent behind Claude by default", !(bool)Field(fresh, "Sound"));

        File.WriteAllText(Path.Combine(folder, "settings.ini"), "sound=1\n");
        var loud = LoadSettings(folder);
        SettingsType().GetMethod("Save").Invoke(loud, null);
        Check("sound turned on is kept", (bool)Field(LoadSettings(folder), "Sound"));
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "sound=0\n");
        Check("sound can be turned off", !(bool)Field(LoadSettings(folder), "Sound"));

        string muteArgs = (string)Call("VolumeArgs", "ClaudeWEBg", false, null);
        Check("mute goes to Claude's wallpaper window only",
            muteArgs == "-control applyProperties -location \"ClaudeWEBg\" -properties RAW~({\"volume\":0})~END");
        Check("sound on uses Wallpaper Engine's default volume", ((string)Call("VolumeArgs", "ClaudeWEBg", true, null)).Contains("RAW~({\"volume\":50})~END"));
        Check("each window's volume goes to its own wallpaper window",
            ((string)Call("VolumeArgs", "ClaudeWEBg 2", false, null)).StartsWith("-control applyProperties -location \"ClaudeWEBg 2\" "));

        File.WriteAllText(Path.Combine(folder, "settings.ini"), "maxWindows=2\n");
        var limited = LoadSettings(folder);
        Check("window limit read", (int)Field(limited, "MaxWindows") == 2);
        SettingsType().GetMethod("Save").Invoke(limited, null);
        Check("window limit kept", (int)Field(LoadSettings(folder), "MaxWindows") == 2);
        File.WriteAllText(Path.Combine(folder, "settings.ini"), "maxWindows=-3\n");
        Check("negative window limit means all", (int)Field(LoadSettings(folder), "MaxWindows") == 0);
        Check("every window gets a wallpaper by default", (int)Field(fresh, "MaxWindows") == 0);

        // A web wallpaper with sliders of its own for its music and video, and a preset of it that set the music to 25.
        string ws = Path.Combine(dir, "volumes");
        Project(ws, "base", "{\"type\":\"web\",\"file\":\"index.html\",\"general\":{\"properties\":{" +
            "\"MuiscVolume\":{\"type\":\"slider\",\"min\":0,\"max\":100,\"value\":50,\"text\":\"音量Volume\"}," +
            "\"VideoVolume\":{\"type\":\"slider\",\"min\":0,\"max\":100,\"value\":0,\"text\":\"音量Volume<br/>部分视频有声音\"}," +
            "\"bgmLevel\":{\"type\":\"slider\",\"min\":5,\"max\":100,\"value\":60,\"text\":\"BGM volume\"}," +
            "\"audio_amplitude\":{\"type\":\"slider\",\"min\":1,\"max\":10,\"value\":5,\"text\":\"音频振幅Audio Amplitude\"}," +
            "\"showVolume\":{\"type\":\"bool\",\"value\":true,\"text\":\"Show volume\"}}}}", "index.html");
        string presetDir = Project(ws, "preset", "{\"preset\":{\"MuiscVolume\":25},\"dependency\":\"base\"}");
        Check("mute turns the wallpaper's own volume sliders to their lowest",
            (string)Call("VolumeArgs", "ClaudeWEBg", false, Path.Combine(ws, "base")) ==
            "-control applyProperties -location \"ClaudeWEBg\" -properties RAW~({\"volume\":0,\"MuiscVolume\":0,\"VideoVolume\":0,\"bgmLevel\":5})~END");
        Check("a preset's sliders come from its base, sound on restores what the preset set",
            ((string)Call("VolumeArgs", "ClaudeWEBg", true, presetDir)).Contains("RAW~({\"volume\":50,\"MuiscVolume\":25,\"VideoVolume\":0,\"bgmLevel\":60})~END"));
        Check("a wallpaper without sliders of its own: volume only",
            ((string)Call("VolumeArgs", "ClaudeWEBg", false, Path.Combine(dir, "nowhere"))).Contains("RAW~({\"volume\":0})~END"));

        Func<double, double, byte> read = (level, normal) => (byte)Call("ReadAlpha", level, normal);
        Check("reading raises Claude to the reading level", read(0.85, 0.4) == 217);
        Check("reading never makes Claude fainter", read(0.85, 0.95) == 242);
        Check("reading at 100% is fully opaque", read(1.0, 0.4) == 255);

        Func<double, double, byte> peek = (level, normal) => (byte)Call("PeekAlpha", level, normal);
        Check("peek alpha is the peek level", peek(0.4, 0.6) == 102);
        Check("peek 0 hides Claude whole", peek(0, 0.6) == 0);
        Check("peek never shows more than the normal level", peek(0.4, 0.3) == peek(0.3, 0.6));
    }

    static void DataFolder()
    {
        Check("writable folder is used", (string)Call("DataDir", dir) == dir);
        string locked = Path.Combine(dir, "locked");
        var info = Directory.CreateDirectory(locked);
        var deny = new FileSystemAccessRule(Environment.UserName, FileSystemRights.CreateFiles, AccessControlType.Deny);
        var acl = info.GetAccessControl();
        acl.AddAccessRule(deny);
        info.SetAccessControl(acl);
        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeWEBg");
        bool existed = Directory.Exists(local);
        try { Check("read-only folder falls back to LOCALAPPDATA", (string)Call("DataDir", locked) == local); }
        finally
        {
            acl.RemoveAccessRule(deny);
            info.SetAccessControl(acl);
            if (!existed && Directory.Exists(local) && !Directory.EnumerateFileSystemEntries(local).Any()) Directory.Delete(local);
        }
    }

    static void Fading()
    {
        Func<int, int, int, int> at = (from, goal, ms) => (int)Call("FadeAlpha", from, goal, ms);
        int total = (int)app.GetField("FadeMs", Any).GetValue(null);
        Check("fade starts where it was", at(255, 191, 0) == 255);
        Check("fade ends on its goal", at(255, 191, total) == 191 && at(191, 255, total + 500) == 255);
        Check("fade eases out (more than half way at half time)", at(255, 191, total / 2) < 223);
        bool monotonic = true;
        for (int ms = 1; ms <= total; ms++)
        {
            if (at(255, 191, ms) > at(255, 191, ms - 1)) monotonic = false;
            if (at(191, 255, ms) < at(191, 255, ms - 1)) monotonic = false;
        }
        Check("fade never turns back", monotonic);
        Check("a clock that went backwards holds the start", at(255, 191, -50) == 255);
    }

    static void Processes()
    {
        Check("this process is not Claude", !(bool)Call("IsClaudePid", (uint)Process.GetCurrentProcess().Id));
        Check("a pid nobody has is not Claude", !(bool)Call("IsClaudePid", (uint)0x7FFFFFF0));
        var claude = Process.GetProcessesByName("claude").FirstOrDefault();
        if (claude != null) Check("running Claude is found", (bool)Call("IsClaudePid", (uint)claude.Id));
    }

    static void LibraryFolders()
    {
        string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t\t\"label\"\t\t\"\"\n" +
                     "\t\t\"apps\"\n\t\t{\n\t\t\t\"431960\"\t\t\"123\"\n\t\t}\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}\n";
        var libs = (List<string>)Call("ParseLibraryFolders", vdf);
        Check("library paths read and unescaped", libs.SequenceEqual(new[] { @"C:\Program Files (x86)\Steam", @"D:\SteamLibrary" }));
        Check("no libraries in an empty file", ((List<string>)Call("ParseLibraryFolders", "")).Count == 0);
    }

    // Writes a Wallpaper Engine project: project.json plus the files it names.
    static string Project(string root, string name, string json, params string[] files)
    {
        string folder = Path.Combine(root, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "project.json"), json);
        foreach (var f in files)
        {
            string path = Path.Combine(folder, f);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "");
        }
        return folder;
    }

    static object Read(string folder) { return Call("ReadProject", folder, false); }

    static void Projects()
    {
        string root = Path.Combine(dir, "projects");
        var scene = Read(Project(root, "scene", "{\"title\":\"Rain\",\"type\":\"scene\",\"file\":\"scene.json\",\"preview\":\"preview.gif\"}", "scene.pkg", "preview.gif"));
        Check("scene plays its scene.pkg", scene != null && ((string)Field(scene, "File")).EndsWith(@"scene\scene.pkg"));
        Check("scene title and type", scene != null && (string)Field(scene, "Title") == "Rain" && (string)Field(scene, "Type") == "scene");
        Check("preview path is in the folder", scene != null && (string)Field(scene, "Preview") == Path.Combine(root, "scene", "preview.gif"));

        var loose = Read(Project(root, "loose", "{\"title\":\"Loose\",\"type\":\"Scene\",\"file\":\"scene.json\"}", "scene.json"));
        Check("unpacked scene plays its scene.json", loose != null && ((string)Field(loose, "File")).EndsWith(@"loose\scene.json"));

        var video = Read(Project(root, "video", "{\"title\":\"  Sea  \",\"type\":\"video\",\"file\":\"clips/sea.mp4\"}", @"clips\sea.mp4"));
        Check("video plays its file, title trimmed", video != null && ((string)Field(video, "File")).EndsWith(@"video\clips\sea.mp4") && (string)Field(video, "Title") == "Sea");

        var web = Read(Project(root, "web", "\uFEFF{\"type\":\"web\",\"file\":\"index.html\"}", "index.html"));
        Check("web without title is named after its folder", web != null && (string)Field(web, "Title") == "web");

        Project(root, "base", "{\"title\":\"Base\",\"type\":\"web\",\"file\":\"index.html\"}", "index.html");
        var preset = Read(Project(root, "preset", "{\"title\":\"My take\",\"preset\":{\"selectvideo\":\"files/v.webm\"},\"dependency\":\"base\",\"preview\":\"preview.jpg\"}", @"files\v.webm", "preview.jpg"));
        Check("preset plays from its own project.json", preset != null && (string)Field(preset, "File") == Path.Combine(root, "preset", "project.json"));
        Check("preset takes its base wallpaper's type", preset != null && (string)Field(preset, "Type") == "web" && (string)Field(preset, "Title") == "My take");
        Check("preset without its base is skipped", Read(Project(root, "orphan", "{\"title\":\"Orphan\",\"preset\":{},\"dependency\":\"missing\"}")) == null);
        Project(root, "appbase", "{\"title\":\"App\",\"type\":\"application\",\"file\":\"a.exe\"}", "a.exe");
        Check("preset of an application is skipped", Read(Project(root, "apppreset", "{\"preset\":{},\"dependency\":\"appbase\"}")) == null);

        Check("application wallpapers are skipped", Read(Project(root, "app", "{\"title\":\"App\",\"type\":\"application\",\"file\":\"a.exe\"}", "a.exe")) == null);
        Check("missing file is skipped", Read(Project(root, "gone", "{\"title\":\"Gone\",\"type\":\"video\",\"file\":\"gone.mp4\"}")) == null);
        Check("broken json is skipped", Read(Project(root, "broken", "{not json")) == null);
        Check("folder without project.json is skipped", Read(Path.Combine(root, "nothing")) == null);
    }

    static void Listing()
    {
        string lib1 = Path.Combine(dir, "lib1"), lib2 = Path.Combine(dir, "lib2"), weDir = Path.Combine(dir, "we");
        string ws1 = Path.Combine(lib1, "steamapps", "workshop", "content", "431960");
        string ws2 = Path.Combine(lib2, "steamapps", "workshop", "content", "431960");
        Project(ws1, "1", "{\"title\":\"b scene\",\"type\":\"scene\",\"file\":\"scene.json\"}", "scene.pkg");
        Project(ws2, "2", "{\"title\":\"A video\",\"type\":\"video\",\"file\":\"v.mp4\"}", "v.mp4");
        Project(ws2, "3", "{\"title\":\"App\",\"type\":\"application\",\"file\":\"a.exe\"}", "a.exe");
        Project(Path.Combine(weDir, "projects", "defaultprojects"), "d", "{\"title\":\"c builtin\",\"type\":\"web\",\"file\":\"index.html\"}", "index.html");
        Project(Path.Combine(weDir, "projects", "myprojects"), "m", "{\"title\":\"D mine\",\"type\":\"video\",\"file\":\"m.mp4\"}", "m.mp4");

        var list = ((IList)Call("ListWallpapers", new List<string> { lib1, lib2, lib1, Path.Combine(dir, "nolib") }, weDir)).Cast<object>().ToList();
        Check("every playable wallpaper listed once", list.Count == 4);
        Check("sorted by title, ignoring case", list.Select(w => (string)Field(w, "Title")).SequenceEqual(new[] { "A video", "b scene", "c builtin", "D mine" }));
        Check("built-ins marked", list.Where(w => (bool)Field(w, "Builtin")).Select(w => (string)Field(w, "Title")).SequenceEqual(new[] { "c builtin" }));

        var none = (IList)Call("ListWallpapers", new List<string>(), null);
        Check("nothing installed: empty list", none.Count == 0);
    }

    static void DesktopWallpaper()
    {
        string config = "{\"?installdirectory\":\"x\",\"steamuser\":{\"general\":{\"wallpaperconfig\":{\"selectedwallpapers\":{" +
            "\"Monitor1\":{\"file\":\"D:/b/scene.pkg\"},\"Monitor0\":{\"file\":\"D:/Steam Library/steamapps/workshop/content/431960/9/scene.pkg\"}}}}}}";
        Check("main screen's wallpaper read", (string)Call("DesktopWallpaper", config, null) == @"D:\Steam Library\steamapps\workshop\content\431960\9\scene.pkg");
        string other = "{\"u\":{\"general\":{\"wallpaperconfig\":{\"selectedwallpapers\":{\"Monitor2\":{\"file\":\"E:/w/v.mp4\"}}}}}}";
        Check("first screen used when there is no Monitor0", (string)Call("DesktopWallpaper", other, null) == @"E:\w\v.mp4");
        Check("nothing selected: null", Call("DesktopWallpaper", "{\"u\":{\"general\":{}}}", null) == null);

        // Two screens: Wallpaper Engine maps each screen's device path (forward slashes) to its slot.
        string two = "{\"u\":{\"general\":{\"user\":{\"monitormap\":{" +
            "\"//?/DISPLAY#AAA1111#5&1&UID1#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}\":{\"location\":0}," +
            "\"//?/DISPLAY#BBB2222#5&2&UID2#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}\":{\"location\":1}}}," +
            "\"wallpaperconfig\":{\"selectedwallpapers\":{\"Monitor0\":{\"file\":\"D:/a/scene.pkg\"},\"Monitor1\":{\"file\":\"D:/b/index.html\"}}}}}}";
        Check("second screen's wallpaper found by its device path",
            (string)Call("DesktopWallpaper", two, @"\\?\DISPLAY#BBB2222#5&2&UID2#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}") == @"D:\b\index.html");
        Check("device path matched ignoring case",
            (string)Call("DesktopWallpaper", two, @"\\?\display#aaa1111#5&1&uid1#{E6F07B5F-EE97-4A90-B076-33F57BF4EAA7}") == @"D:\a\scene.pkg");
        Check("a screen Wallpaper Engine doesn't know gets the main screen's",
            (string)Call("DesktopWallpaper", two, @"\\?\DISPLAY#CCC3333#5&3&UID3#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}") == @"D:\a\scene.pkg");
        Check("a screen without a map gets the main screen's", (string)Call("DesktopWallpaper", config, @"\\?\DISPLAY#BBB2222#x") == @"D:\Steam Library\steamapps\workshop\content\431960\9\scene.pkg");

        Check("first window's wallpaper keeps the plain name", (string)Call("PopoutName", 1) == "ClaudeWEBg");
        Check("next windows' wallpapers are numbered", (string)Call("PopoutName", 3) == "ClaudeWEBg 3");
        Check("our wallpaper windows are recognized", (bool)Call("IsPopoutName", "ClaudeWEBg") && (bool)Call("IsPopoutName", "ClaudeWEBg 12"));
        Check("other windows are not ours", !(bool)Call("IsPopoutName", "ClaudeWEBg x") && !(bool)Call("IsPopoutName", "My ClaudeWEBg 2")
            && !(bool)Call("IsPopoutName", "ClaudeWEBg Host"));
    }
}
