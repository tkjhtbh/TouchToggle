// TouchToggle: one click turns the touch screen off, the next click turns it on.
// Nothing stays running. The same EXE installs, toggles and uninstalls.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("TouchToggle")]
[assembly: AssemblyProduct("TouchToggle")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Touch
{
    [StructLayout(LayoutKind.Sequential)]
    struct DevInfo { public int Size; public Guid Class; public int DevInst; public IntPtr Reserved; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid cls, string enumerator, IntPtr parent, int flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref DevInfo info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceRegistryProperty(IntPtr set, ref DevInfo info, int prop, out int type, byte[] buffer, int size, out int needed);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("cfgmgr32.dll")]
    static extern int CM_Get_DevNode_Status(out int status, out int problem, int devInst, int flags);
    [DllImport("cfgmgr32.dll")]
    static extern int CM_Disable_DevNode(int devInst, int flags);
    [DllImport("cfgmgr32.dll")]
    static extern int CM_Enable_DevNode(int devInst, int flags);

    // All connected touch screens (identified by hardware ID, so it works in any Windows language)
    public static List<int> Find()
    {
        var found = new List<int>();
        var hid = new Guid("745a17a0-74d3-11d0-b6fe-00a0c90f57da");
        IntPtr set = SetupDiGetClassDevs(ref hid, null, IntPtr.Zero, 2 /* present only */);
        if (set == new IntPtr(-1)) throw new Win32Exception();
        try
        {
            var info = new DevInfo();
            info.Size = Marshal.SizeOf(typeof(DevInfo));
            for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                var buffer = new byte[8192];
                int type, needed;
                if (!SetupDiGetDeviceRegistryProperty(set, ref info, 1 /* hardware ID */, out type, buffer, buffer.Length, out needed)) continue;
                foreach (var id in Encoding.Unicode.GetString(buffer, 0, needed).Split('\0'))
                    if (string.Equals(id, "HID_DEVICE_UP:000D_U:0004", StringComparison.OrdinalIgnoreCase)) { found.Add(info.DevInst); break; }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return found;
    }

    static bool IsDisabled(int dev)
    {
        int status, problem;
        return CM_Get_DevNode_Status(out status, out problem, dev, 0) == 0 && problem == 22;
    }

    public static bool AnyEnabled() { return Find().Exists(d => !IsDisabled(d)); }

    public static void Set(bool on)
    {
        var devices = Find();
        if (devices.Count == 0) throw new InvalidOperationException(App.T("לא נמצא מסך מגע במחשב.", "No touch screen was found."));
        int error = 0;
        foreach (var d in devices)
        {
            if (on != IsDisabled(d)) continue;
            // 12 = no system dialog + stays disabled after restart
            int result = on ? CM_Enable_DevNode(d, 0) : CM_Disable_DevNode(d, 12);
            if (result != 0) error = result;
        }
        if (error != 0) throw new InvalidOperationException(App.T("Windows לא אפשר לשנות את מצב המגע. קוד: ", "Windows could not change the touch screen. Code: ") + error);
    }
}

static class App
{
    const string Name = "TouchToggle";
    const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;
    static readonly bool Hebrew = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "he";
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name);
    static readonly string Exe = Path.Combine(Folder, Name + ".exe");
    static readonly string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Touch.lnk");

    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(int eventId, int flags, IntPtr a, IntPtr b);

    public static string T(string he, string en) { return Hebrew ? he : en; }

    [STAThread]
    static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        try
        {
            if (mode == "/toggle") { Toggle(); return 0; }   // runs in the background as SYSTEM, no windows
            Application.EnableVisualStyles();
            if (mode == "/click") Click();
            else if (mode == "/install") Install();
            else if (mode == "/uninstall") Uninstall();
            else Menu();
            return 0;
        }
        catch (Exception e)
        {
            if (mode != "/toggle") Say(T("הפעולה נכשלה:\n", "The operation failed:\n") + e.Message, MessageBoxIcon.Error);
            return 1;
        }
    }

    // Double-click on the downloaded file
    static void Menu()
    {
        bool installed = File.Exists(Exe);
        if (!installed)
        {
            if (Ask(T("להתקין את כפתור כיבוי המגע?", "Install the touch screen on/off button?"))) Elevate("/install");
        }
        else if (Ask(T("האפליקציה כבר מותקנת. להסיר אותה?", "The app is already installed. Remove it?"))) Elevate("/uninstall");
    }

    static void Elevate(string mode)
    {
        var start = new ProcessStartInfo(Application.ExecutablePath, mode);
        start.UseShellExecute = true;
        start.Verb = "runas";
        try { Process.Start(start); }
        catch (Win32Exception e) { if (e.NativeErrorCode != 1223 /* user pressed No */) throw; }
    }

    static bool IsAdmin()
    {
        var id = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    static dynamic TaskFolder()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        return service.GetFolder("\\");
    }

    static void Install()
    {
        if (!IsAdmin()) { Elevate("/install"); return; }
        if (Touch.Find().Count == 0) throw new InvalidOperationException(T("לא נמצא מסך מגע במחשב.", "No touch screen was found."));

        Directory.CreateDirectory(Folder);   // only administrators can change files in Program Files
        if (!string.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase))
            File.Copy(Application.ExecutablePath, Exe, true);
        SaveIcon(Path.Combine(Folder, "on.ico"), Color.LimeGreen);
        SaveIcon(Path.Combine(Folder, "off.ico"), Color.Red);

        // A task without any trigger: it runs only on click, so no permission prompt each time
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        dynamic task = service.NewTask(0);
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.ExecutionTimeLimit = "PT1M";
        task.Principal.RunLevel = 1;
        dynamic action = task.Actions.Create(0);
        action.Path = Exe;
        action.Arguments = "/toggle";
        // Administrators and SYSTEM manage the task; regular users may only read and run it
        service.GetFolder("\\").RegisterTaskDefinition(Name, task, 6, "SYSTEM", null, 5, "D:(A;;FA;;;BA)(A;;FA;;;SY)(A;;GRGX;;;BU)");

        UpdateShortcut();

        using (var key = Registry.LocalMachine.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName", Name);
            key.SetValue("DisplayVersion", "1.0");
            key.SetValue("DisplayIcon", Exe);
            key.SetValue("UninstallString", "\"" + Exe + "\" /uninstall");
            key.SetValue("NoModify", 1);
            key.SetValue("NoRepair", 1);
        }
        Say(T("ההתקנה הושלמה.\nבשולחן העבודה נוצר סמל בשם Touch.\nכשהמגע כבוי אפשר להפעיל אותו בעכבר או ב-Ctrl+Alt+T.",
              "Installed.\nA Touch icon was added to the desktop.\nWhile touch is off, use the mouse or Ctrl+Alt+T to turn it on."), MessageBoxIcon.Information);
    }

    static void Uninstall()
    {
        if (!IsAdmin()) { Elevate("/uninstall"); return; }
        if (Touch.Find().Count > 0) Touch.Set(true);   // never leave touch disabled
        try { TaskFolder().DeleteTask(Name, 0); } catch (FileNotFoundException) { }
        if (File.Exists(Link)) File.Delete(Link);
        Registry.LocalMachine.DeleteSubKey(UninstallKey, false);
        Say(T("האפליקציה הוסרה והמגע פעיל.", "Removed. Touch is on."), MessageBoxIcon.Information);
        if (Directory.Exists(Folder))
        {
            // The running EXE cannot delete itself, so delete the folder a moment after exit
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Folder + "\"");
            start.WindowStyle = ProcessWindowStyle.Hidden;
            start.WorkingDirectory = Environment.SystemDirectory;
            Process.Start(start);
        }
    }

    static void Toggle()
    {
        try { Touch.Set(!Touch.AnyEnabled()); }
        finally { UpdateShortcut(); }
    }

    static void Click()
    {
        bool before = Touch.AnyEnabled();
        TaskFolder().GetTask(Name).Run(null);
        for (int i = 0; i < 80 && Touch.AnyEnabled() == before; i++) Thread.Sleep(100);
        bool now = Touch.AnyEnabled();
        if (now == before) throw new InvalidOperationException(T("מצב המגע לא השתנה.", "The touch screen state did not change."));
        Thread.Sleep(300);
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);   // refresh desktop icons
        Flash(now);
    }

    // Short message that closes by itself
    static void Flash(bool on)
    {
        using (var form = new Form())
        using (var timer = new System.Windows.Forms.Timer())
        {
            form.FormBorderStyle = FormBorderStyle.None;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.TopMost = true;
            form.ShowInTaskbar = false;
            form.Size = new Size(420, 130);
            form.BackColor = on ? Color.ForestGreen : Color.Firebrick;
            var label = new Label();
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.ForeColor = Color.White;
            label.Font = new Font("Segoe UI", 24, FontStyle.Bold);
            label.RightToLeft = Hebrew ? RightToLeft.Yes : RightToLeft.No;
            label.Text = on ? T("המגע פעיל", "Touch is ON") : T("המגע כבוי", "Touch is OFF");
            form.Controls.Add(label);
            timer.Interval = 1500;
            timer.Tick += delegate { form.Close(); };
            timer.Start();
            Application.Run(form);
        }
    }

    // Desktop icon shared by all users: green = touch on, red = touch off
    static void UpdateShortcut()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(Link);
        link.TargetPath = Exe;
        link.Arguments = "/click";
        link.IconLocation = Path.Combine(Folder, Touch.AnyEnabled() ? "on.ico" : "off.ico") + ",0";
        link.Hotkey = "CTRL+ALT+T";
        link.Save();
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    static void SaveIcon(string path, Color color)
    {
        using (var bitmap = new Bitmap(256, 256))
        using (var png = new MemoryStream())
        {
            using (var g = Graphics.FromImage(bitmap))
            using (var brush = new SolidBrush(color))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(brush, 8, 8, 240, 240);
            }
            bitmap.Save(png, ImageFormat.Png);
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)1);
                w.Write(0);                                   // 256x256
                w.Write((short)1); w.Write((short)32);
                w.Write((int)png.Length); w.Write(22);
                w.Write(png.ToArray());
            }
        }
    }

    static MessageBoxOptions Direction { get { return Hebrew ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0; } }

    static bool Ask(string text)
    {
        return MessageBox.Show(text, Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1, Direction) == DialogResult.Yes;
    }

    static void Say(string text, MessageBoxIcon icon)
    {
        MessageBox.Show(text, Name, MessageBoxButtons.OK, icon, MessageBoxDefaultButton.Button1, Direction);
    }
}
