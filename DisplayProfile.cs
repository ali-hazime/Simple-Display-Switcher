using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class DisplayApi
{
    const uint QDC_ALL_PATHS = 0x00000001;
    const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
    const uint QDC_VIRTUAL_MODE_AWARE = 0x00000010;

    const uint SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x00000020;
    const uint SDC_APPLY = 0x00000080;
    const uint SDC_SAVE_TO_DATABASE = 0x00000200;
    const uint SDC_ALLOW_CHANGES = 0x00000400;
    const uint SDC_VIRTUAL_MODE_AWARE = 0x00008000;

    const int DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;
    const uint DISPLAYCONFIG_MODE_INFO_TYPE_TARGET = 2;
    const int ERROR_INSUFFICIENT_BUFFER = 122;
    const int FILE_VERSION = 1;

    [StructLayout(LayoutKind.Sequential)]
    struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        public int targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_MODE_INFO
    {
        public uint infoType;
        public uint id;
        public LUID adapterId;
        // 48-byte union payload (targetMode / sourceMode / desktopImageInfo)
        public ulong d0, d1, d2, d3, d4, d5;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public int type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string monitorDevicePath;
    }

    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(
        uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements, [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    static extern int SetDisplayConfig(
        uint numPathArrayElements, [In] DISPLAYCONFIG_PATH_INFO[] pathArray,
        uint numModeInfoArrayElements, [In] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        uint flags);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

    static long LuidKey(LUID l)
    {
        return ((long)l.HighPart << 32) | l.LowPart;
    }

    static byte[] ToBytes<T>(T value) where T : struct
    {
        int size = Marshal.SizeOf(typeof(T));
        byte[] arr = new byte[size];
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(value, ptr, false);
            Marshal.Copy(ptr, arr, 0, size);
        }
        finally { Marshal.FreeHGlobal(ptr); }
        return arr;
    }

    static T FromBytes<T>(byte[] arr) where T : struct
    {
        IntPtr ptr = Marshal.AllocHGlobal(arr.Length);
        try
        {
            Marshal.Copy(arr, 0, ptr, arr.Length);
            return (T)Marshal.PtrToStructure(ptr, typeof(T));
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    static int Query(uint flags, out DISPLAYCONFIG_PATH_INFO[] paths, out DISPLAYCONFIG_MODE_INFO[] modes)
    {
        paths = null;
        modes = null;
        int err;
        do
        {
            uint pathCount, modeCount;
            err = GetDisplayConfigBufferSizes(flags, out pathCount, out modeCount);
            if (err != 0) return err;

            paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            err = QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (err == 0)
            {
                Array.Resize(ref paths, (int)pathCount);
                Array.Resize(ref modes, (int)modeCount);
            }
        } while (err == ERROR_INSUFFICIENT_BUFFER);

        return err;
    }

    static int GetTargetName(DISPLAYCONFIG_PATH_TARGET_INFO target, out DISPLAYCONFIG_TARGET_DEVICE_NAME info)
    {
        info = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
        info.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
        info.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME));
        info.header.adapterId = target.adapterId;
        info.header.id = target.id;
        return DisplayConfigGetDeviceInfo(ref info);
    }

    public static List<string> GetActiveDisplays(out string error)
    {
        List<string> list = new List<string>();
        error = null;

        DISPLAYCONFIG_PATH_INFO[] paths;
        DISPLAYCONFIG_MODE_INFO[] modes;
        int err = Query(QDC_ONLY_ACTIVE_PATHS | QDC_VIRTUAL_MODE_AWARE, out paths, out modes);
        if (err != 0)
        {
            error = "QueryDisplayConfig failed (error " + err + ").";
            return list;
        }

        for (int i = 0; i < paths.Length; i++)
        {
            DISPLAYCONFIG_TARGET_DEVICE_NAME info;
            int nameErr = GetTargetName(paths[i].targetInfo, out info);
            string name = (nameErr == 0 && !string.IsNullOrEmpty(info.monitorFriendlyDeviceName))
                ? info.monitorFriendlyDeviceName
                : "(Unnamed display)";

            DISPLAYCONFIG_RATIONAL rr = paths[i].targetInfo.refreshRate;
            string hz = "";
            if (rr.Denominator > 0 && rr.Numerator > 0)
            {
                double val = Math.Round((double)rr.Numerator / rr.Denominator, 1);
                hz = " — " + val + " Hz";
            }

            list.Add(string.Format("[{0}] {1}{2} (target {3})", i + 1, name, hz, paths[i].targetInfo.id));
        }

        return list;
    }

    public static bool Save(string filePath, out string message)
    {
        DISPLAYCONFIG_PATH_INFO[] paths;
        DISPLAYCONFIG_MODE_INFO[] modes;
        int err = Query(QDC_ONLY_ACTIVE_PATHS | QDC_VIRTUAL_MODE_AWARE, out paths, out modes);
        if (err != 0)
        {
            message = "QueryDisplayConfig failed (error " + err + ").";
            return false;
        }

        try
        {
            using (BinaryWriter bw = new BinaryWriter(File.Open(filePath, FileMode.Create)))
            {
                bw.Write(FILE_VERSION);
                bw.Write(paths.Length);
                for (int i = 0; i < paths.Length; i++)
                {
                    DISPLAYCONFIG_TARGET_DEVICE_NAME info;
                    GetTargetName(paths[i].targetInfo, out info);
                    bw.Write(info.monitorDevicePath ?? "");
                    bw.Write(ToBytes(paths[i]));
                }
                bw.Write(modes.Length);
                for (int i = 0; i < modes.Length; i++)
                {
                    bw.Write(ToBytes(modes[i]));
                }
            }
        }
        catch (Exception ex)
        {
            message = "Failed to save file: " + ex.Message;
            return false;
        }

        message = string.Format("Saved {0} active display(s) to {1}", paths.Length, Path.GetFileName(filePath));
        return true;
    }

    public static bool Load(string filePath, out string message)
    {
        if (!File.Exists(filePath))
        {
            message = "Profile not found: " + filePath;
            return false;
        }

        DISPLAYCONFIG_PATH_INFO[] allPaths;
        DISPLAYCONFIG_MODE_INFO[] unusedModes;
        int err = Query(QDC_ALL_PATHS | QDC_VIRTUAL_MODE_AWARE, out allPaths, out unusedModes);
        if (err != 0)
        {
            message = "QueryDisplayConfig (all paths) failed (error " + err + ").";
            return false;
        }

        Dictionary<string, LUID> liveAdapters = new Dictionary<string, LUID>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, uint> liveTargets = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < allPaths.Length; i++)
        {
            if (allPaths[i].targetInfo.targetAvailable == 0) continue;
            DISPLAYCONFIG_TARGET_DEVICE_NAME info;
            if (GetTargetName(allPaths[i].targetInfo, out info) == 0 &&
                !string.IsNullOrEmpty(info.monitorDevicePath) &&
                !liveAdapters.ContainsKey(info.monitorDevicePath))
            {
                liveAdapters[info.monitorDevicePath] = allPaths[i].targetInfo.adapterId;
                liveTargets[info.monitorDevicePath] = allPaths[i].targetInfo.id;
            }
        }

        int pathSize = Marshal.SizeOf(typeof(DISPLAYCONFIG_PATH_INFO));
        int modeSize = Marshal.SizeOf(typeof(DISPLAYCONFIG_MODE_INFO));
        DISPLAYCONFIG_PATH_INFO[] paths;
        DISPLAYCONFIG_MODE_INFO[] modes;
        Dictionary<long, LUID> adapterMap = new Dictionary<long, LUID>();
        Dictionary<string, uint> targetMap = new Dictionary<string, uint>();

        try
        {
            using (BinaryReader br = new BinaryReader(File.OpenRead(filePath)))
            {
                int version = br.ReadInt32();
                if (version != FILE_VERSION)
                {
                    message = "Unsupported profile version.";
                    return false;
                }

                int pathCount = br.ReadInt32();
                paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
                for (int i = 0; i < pathCount; i++)
                {
                    string devPath = br.ReadString();
                    paths[i] = FromBytes<DISPLAYCONFIG_PATH_INFO>(br.ReadBytes(pathSize));

                    if (!liveAdapters.ContainsKey(devPath))
                    {
                        message = "A saved monitor is not currently connected: " + devPath;
                        return false;
                    }

                    LUID newAdapter = liveAdapters[devPath];
                    uint newTargetId = liveTargets[devPath];
                    adapterMap[LuidKey(paths[i].sourceInfo.adapterId)] = newAdapter;
                    adapterMap[LuidKey(paths[i].targetInfo.adapterId)] = newAdapter;
                    targetMap[LuidKey(paths[i].targetInfo.adapterId) + ":" + paths[i].targetInfo.id] = newTargetId;

                    paths[i].sourceInfo.adapterId = newAdapter;
                    paths[i].targetInfo.adapterId = newAdapter;
                    paths[i].targetInfo.id = newTargetId;
                }

                int modeCount = br.ReadInt32();
                modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
                for (int i = 0; i < modeCount; i++)
                {
                    modes[i] = FromBytes<DISPLAYCONFIG_MODE_INFO>(br.ReadBytes(modeSize));
                    long oldKey = LuidKey(modes[i].adapterId);
                    if (modes[i].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                    {
                        string tKey = oldKey + ":" + modes[i].id;
                        if (targetMap.ContainsKey(tKey)) modes[i].id = targetMap[tKey];
                    }
                    if (adapterMap.ContainsKey(oldKey)) modes[i].adapterId = adapterMap[oldKey];
                }
            }
        }
        catch (Exception ex)
        {
            message = "Failed to read profile: " + ex.Message;
            return false;
        }

        uint applyFlags =
            SDC_APPLY |
            SDC_USE_SUPPLIED_DISPLAY_CONFIG |
            SDC_ALLOW_CHANGES |
            SDC_SAVE_TO_DATABASE |
            SDC_VIRTUAL_MODE_AWARE;

        err = SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, applyFlags);
        if (err != 0)
        {
            message = "SetDisplayConfig failed (error " + err + "). 87=invalid params, 5=access denied.";
            return false;
        }

        message = "Applied " + Path.GetFileName(filePath);
        return true;
    }
}

class MainForm : Form
{
    readonly string profilesDir;
    readonly ListBox lstActive;
    readonly ListBox lstProfiles;
    readonly TextBox txtName;
    readonly CheckBox chkMinimizeToTray;
    readonly Label lblStatus;
    readonly NotifyIcon trayIcon;
    readonly ContextMenuStrip trayMenu;
    readonly Timer refreshTimer;

    public MainForm()
    {
        profilesDir = AppDomain.CurrentDomain.BaseDirectory;

        Text = "Display Profile Switcher";
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 412);
        MinimumSize = new Size(380, 380);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        Label lblActiveHeader = new Label();
        lblActiveHeader.Text = "Currently active displays:";
        lblActiveHeader.Location = new Point(14, 12);
        lblActiveHeader.Size = new Size(392, 18);
        lblActiveHeader.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        lstActive = new ListBox();
        lstActive.Location = new Point(14, 32);
        lstActive.Size = new Size(392, 72);
        lstActive.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        lstActive.SelectionMode = SelectionMode.None;
        lstActive.TabStop = false;

        Label lblProfilesHeader = new Label();
        lblProfilesHeader.Text = "Saved profiles (double-click to switch):";
        lblProfilesHeader.Location = new Point(14, 114);
        lblProfilesHeader.Size = new Size(392, 18);
        lblProfilesHeader.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        lstProfiles = new ListBox();
        lstProfiles.Location = new Point(14, 134);
        lstProfiles.Size = new Size(392, 116);
        lstProfiles.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        lstProfiles.MouseDoubleClick += delegate { ApplySelectedProfile(); };
        lstProfiles.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ApplySelectedProfile();
            }
        };
        lstProfiles.SelectedIndexChanged += delegate
        {
            if (lstProfiles.SelectedItem != null)
            {
                txtName.Text = lstProfiles.SelectedItem.ToString();
            }
        };

        Button btnApply = new Button();
        btnApply.Text = "Apply Selected";
        btnApply.Location = new Point(14, 258);
        btnApply.Size = new Size(124, 30);
        btnApply.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        btnApply.Click += delegate { ApplySelectedProfile(); };

        Button btnDelete = new Button();
        btnDelete.Text = "Delete";
        btnDelete.Location = new Point(146, 258);
        btnDelete.Size = new Size(84, 30);
        btnDelete.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        btnDelete.Click += delegate { DeleteSelectedProfile(); };

        Button btnOpenFolder = new Button();
        btnOpenFolder.Text = "Open Folder";
        btnOpenFolder.Location = new Point(238, 258);
        btnOpenFolder.Size = new Size(92, 30);
        btnOpenFolder.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        btnOpenFolder.Click += delegate
        {
            try { Process.Start("explorer.exe", profilesDir); }
            catch (Exception ex) { SetStatus("Could not open folder: " + ex.Message, true); }
        };

        Button btnRefresh = new Button();
        btnRefresh.Text = "Refresh";
        btnRefresh.Location = new Point(338, 258);
        btnRefresh.Size = new Size(68, 30);
        btnRefresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        btnRefresh.Click += delegate
        {
            RefreshActiveDisplays();
            RefreshProfiles();
            SetStatus("Refreshed.", false);
        };

        Label lblSave = new Label();
        lblSave.Text = "Save current monitor layout as:";
        lblSave.Location = new Point(14, 300);
        lblSave.Size = new Size(392, 18);
        lblSave.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

        txtName = new TextBox();
        txtName.Location = new Point(14, 320);
        txtName.Size = new Size(256, 24);
        txtName.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        txtName.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SaveCurrentProfile();
            }
        };

        Button btnSave = new Button();
        btnSave.Text = "Save Current";
        btnSave.Location = new Point(278, 318);
        btnSave.Size = new Size(128, 28);
        btnSave.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        btnSave.Click += delegate { SaveCurrentProfile(); };

        chkMinimizeToTray = new CheckBox();
        chkMinimizeToTray.Text = "Minimize to system tray";
        chkMinimizeToTray.Location = new Point(14, 354);
        chkMinimizeToTray.Size = new Size(220, 20);
        chkMinimizeToTray.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        chkMinimizeToTray.Checked = true;

        lblStatus = new Label();
        lblStatus.Text = "Ready.";
        lblStatus.Location = new Point(14, 382);
        lblStatus.Size = new Size(392, 22);
        lblStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        lblStatus.ForeColor = SystemColors.GrayText;

        Controls.AddRange(new Control[]
        {
            lblActiveHeader, lstActive,
            lblProfilesHeader, lstProfiles,
            btnApply, btnDelete, btnOpenFolder, btnRefresh,
            lblSave, txtName, btnSave,
            chkMinimizeToTray, lblStatus
        });

        // System tray icon & context menu
        trayMenu = new ContextMenuStrip();
        trayIcon = new NotifyIcon();
        trayIcon.Icon = Icon;
        trayIcon.Text = "Display Profile Switcher";
        trayIcon.ContextMenuStrip = trayMenu;
        trayIcon.Visible = true;
        trayIcon.DoubleClick += delegate { RestoreFromTray(); };

        // Delay display readout refresh slightly after applying a topology change
        refreshTimer = new Timer();
        refreshTimer.Interval = 1200;
        refreshTimer.Tick += delegate
        {
            refreshTimer.Stop();
            RefreshActiveDisplays();
        };

        Resize += delegate
        {
            if (chkMinimizeToTray.Checked && WindowState == FormWindowState.Minimized)
            {
                Hide();
            }
        };

        FormClosing += delegate
        {
            refreshTimer.Stop();
            refreshTimer.Dispose();
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayMenu.Dispose();
        };

        RefreshActiveDisplays();
        RefreshProfiles();
    }

    void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        BringToFront();
        Activate();
        RefreshActiveDisplays();
    }

    void SetStatus(string text, bool isError)
    {
        lblStatus.Text = text;
        lblStatus.ForeColor = isError ? Color.Firebrick : SystemColors.GrayText;
    }

    void RefreshActiveDisplays()
    {
        string err;
        List<string> active = DisplayApi.GetActiveDisplays(out err);
        lstActive.BeginUpdate();
        lstActive.Items.Clear();
        if (err != null)
        {
            lstActive.Items.Add(err);
        }
        else if (active.Count == 0)
        {
            lstActive.Items.Add("(No active displays reported)");
        }
        else
        {
            for (int i = 0; i < active.Count; i++)
            {
                lstActive.Items.Add(active[i]);
            }
        }
        lstActive.EndUpdate();
    }

    void RefreshProfiles()
    {
        string previous = lstProfiles.SelectedItem != null ? lstProfiles.SelectedItem.ToString() : null;

        lstProfiles.BeginUpdate();
        lstProfiles.Items.Clear();

        trayMenu.Items.Clear();

        string[] files;
        try { files = Directory.GetFiles(profilesDir, "*.cfg"); }
        catch { files = new string[0]; }
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < files.Length; i++)
        {
            string name = Path.GetFileNameWithoutExtension(files[i]);
            lstProfiles.Items.Add(name);

            string capturedName = name;
            ToolStripMenuItem item = new ToolStripMenuItem("Switch to " + capturedName);
            item.Click += delegate { ApplyProfile(capturedName); };
            trayMenu.Items.Add(item);
        }

        if (files.Length > 0)
        {
            trayMenu.Items.Add(new ToolStripSeparator());
        }

        ToolStripMenuItem showItem = new ToolStripMenuItem("Open Window");
        showItem.Click += delegate { RestoreFromTray(); };
        trayMenu.Items.Add(showItem);

        ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += delegate { Close(); };
        trayMenu.Items.Add(exitItem);

        if (previous != null && lstProfiles.Items.Contains(previous))
        {
            lstProfiles.SelectedItem = previous;
        }
        else if (lstProfiles.Items.Count > 0)
        {
            lstProfiles.SelectedIndex = 0;
        }

        lstProfiles.EndUpdate();
    }

    void ApplySelectedProfile()
    {
        if (lstProfiles.SelectedItem == null)
        {
            SetStatus("Select a profile first.", true);
            return;
        }
        ApplyProfile(lstProfiles.SelectedItem.ToString());
    }

    void ApplyProfile(string name)
    {
        string path = Path.Combine(profilesDir, name + ".cfg");
        string msg;
        bool ok = DisplayApi.Load(path, out msg);
        SetStatus(msg, !ok);

        if (ok)
        {
            refreshTimer.Stop();
            refreshTimer.Start();
        }
        else if (!Visible)
        {
            MessageBox.Show(msg, "Display Profile Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void SaveCurrentProfile()
    {
        string name = txtName.Text.Trim();
        if (name.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
        {
            name = name.Substring(0, name.Length - 4).Trim();
        }

        if (string.IsNullOrEmpty(name))
        {
            SetStatus("Enter a profile name first.", true);
            return;
        }

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            SetStatus("Profile name contains invalid filename characters.", true);
            return;
        }

        string path = Path.Combine(profilesDir, name + ".cfg");
        if (File.Exists(path))
        {
            DialogResult confirm = MessageBox.Show(
                "Overwrite existing profile '" + name + "'?",
                "Confirm Overwrite",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
        }

        string msg;
        bool ok = DisplayApi.Save(path, out msg);
        SetStatus(msg, !ok);
        if (ok)
        {
            RefreshProfiles();
            lstProfiles.SelectedItem = name;
        }
    }

    void DeleteSelectedProfile()
    {
        if (lstProfiles.SelectedItem == null)
        {
            SetStatus("Select a profile to delete.", true);
            return;
        }

        string name = lstProfiles.SelectedItem.ToString();
        DialogResult confirm = MessageBox.Show(
            "Delete profile '" + name + "'?",
            "Confirm Delete",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        try
        {
            File.Delete(Path.Combine(profilesDir, name + ".cfg"));
            RefreshProfiles();
            SetStatus("Deleted " + name + ".cfg", false);
        }
        catch (Exception ex)
        {
            SetStatus("Failed to delete: " + ex.Message, true);
        }
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // Silent CLI mode so desktop shortcuts or scripts still work without a console window
        if (args.Length >= 2)
        {
            string cmd = args[0].ToLowerInvariant();
            string msg;
            if (cmd == "load")
            {
                if (DisplayApi.Load(args[1], out msg)) return 0;
                MessageBox.Show(msg, "Display Profile Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            if (cmd == "save")
            {
                if (DisplayApi.Save(args[1], out msg)) return 0;
                MessageBox.Show(msg, "Display Profile Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
        return 0;
    }
}