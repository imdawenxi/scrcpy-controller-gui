using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScrcpyController
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        TextBox txtIp, txtPortStart, txtPortEnd, txtSerial, txtPairAddr, txtPairCode;
        Button btnDetect, btnScanOnly, btnLaunch, btnStop, btnPair, btnAudioDev;
        ComboBox cmbSize, cmbBitrate, cmbFps;
        CheckBox chkScreenOff, chkStayAwake, chkAudio, chkAlwaysOnTop, chkFullscreen;
        TextBox txtLog;
        Label lblStatus;
        ComboBox cboDevices;
        Button btnSwitch, btnSaveDev, btnDelDev;
        NotifyIcon tray;
        bool allowExit = false;
        List<Device> devices = new List<Device>();

        public class Device { public string Name = ""; public string Ip = ""; public string Serial = ""; }

        string appDir, scrcpyDir, adbPath, scrcpyPath, settingsPath, devicesPath;
        volatile bool busy = false;
        volatile bool cancelScan = false;
        string lastSerial = "";
        Process scrcpyProc = null;
        readonly object scrcpyLock = new object();

        public MainForm()
        {
            appDir = AppDomain.CurrentDomain.BaseDirectory;
            scrcpyDir = Path.Combine(appDir, "scrcpy");
            adbPath = Path.Combine(scrcpyDir, "adb.exe");
            scrcpyPath = Path.Combine(scrcpyDir, "scrcpy.exe");
            settingsPath = Path.Combine(appDir, "settings.ini");
            devicesPath = Path.Combine(appDir, "devices.txt");

            BuildUi();
            LoadSettings();
            LoadDevices();
            RefreshDeviceCombo(null);
            SetupTray();
            Log("就绪。scrcpy: " + scrcpyPath);
            if (!File.Exists(scrcpyPath)) Log("警告: 找不到 scrcpy.exe，请确认 exe 同目录下有 scrcpy 文件夹。");
            if (!File.Exists(adbPath)) Log("警告: 找不到 adb.exe。");
        }

        void BuildUi()
        {
            this.Text = "Scrcpy 控制器 · 安卓无线投屏控制";
            this.Width = 780;
            this.Height = 740;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Microsoft YaHei UI", 9f);
            this.MinimumSize = new Size(700, 520);

            int y = 12;

            var lblDev = new Label() { Text = "设备:", Left = 12, Top = y + 3, Width = 40 };
            cboDevices = new ComboBox() { Left = 56, Top = y, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
            cboDevices.SelectedIndexChanged += (s, e) => OnDeviceSelected();
            btnSwitch = new Button() { Text = "切换并投屏", Left = 284, Top = y, Width = 100, Height = 24 };
            btnSwitch.Click += (s, e) => SwitchToSelected();
            btnSaveDev = new Button() { Text = "保存当前", Left = 390, Top = y, Width = 88, Height = 24 };
            btnSaveDev.Click += (s, e) => SaveCurrentDevice();
            btnDelDev = new Button() { Text = "删除", Left = 484, Top = y, Width = 60, Height = 24 };
            btnDelDev.Click += (s, e) => DeleteSelectedDevice();
            this.Controls.AddRange(new Control[] { lblDev, cboDevices, btnSwitch, btnSaveDev, btnDelDev });
            y += 36;

            var lblIp = new Label() { Text = "手机IP:", Left = 12, Top = y + 3, Width = 56 };
            txtIp = new TextBox() { Left = 70, Top = y, Width = 140, Text = "" };
            var lblPs = new Label() { Text = "端口范围:", Left = 222, Top = y + 3, Width = 60 };
            txtPortStart = new TextBox() { Left = 284, Top = y, Width = 60, Text = "30000" };
            var lblDash = new Label() { Text = "-", Left = 348, Top = y + 3, Width = 12 };
            txtPortEnd = new TextBox() { Left = 362, Top = y, Width = 60, Text = "61000" };
            var lblHint = new Label() { Text = "(留空IP可尝试自动识别)", Left = 430, Top = y + 3, Width = 220, ForeColor = Color.Gray };
            this.Controls.AddRange(new Control[] { lblIp, txtIp, lblPs, txtPortStart, lblDash, txtPortEnd, lblHint });
            y += 34;

            btnDetect = new Button() { Text = "自动探测并投屏", Left = 12, Top = y, Width = 150, Height = 30 };
            btnScanOnly = new Button() { Text = "仅探测 IP/端口", Left = 170, Top = y, Width = 120, Height = 30 };
            btnLaunch = new Button() { Text = "连接并投屏", Left = 298, Top = y, Width = 110, Height = 30 };
            btnStop = new Button() { Text = "停止投屏", Left = 416, Top = y, Width = 90, Height = 30, Enabled = false };
            btnAudioDev = new Button() { Text = "声音设置", Left = 520, Top = y, Width = 96, Height = 30 };
            btnAudioDev.Click += (s, e) => OpenSoundSettings();
            btnDetect.Click += (s, e) => StartDetect(true, null, null);
            btnScanOnly.Click += (s, e) => StartDetect(false, null, null);
            btnLaunch.Click += (s, e) => LaunchWithSerial();
            btnStop.Click += (s, e) => OnStopClick();
            this.Controls.AddRange(new Control[] { btnDetect, btnScanOnly, btnLaunch, btnStop, btnAudioDev });
            y += 40;

            var lblSerial = new Label() { Text = "当前设备:", Left = 12, Top = y + 3, Width = 64 };
            txtSerial = new TextBox() { Left = 80, Top = y, Width = 300 };
            // 允许手动填写/修改（IP:端口 或 adb-serial）；探测成功时也会自动填入
            var btnConnectSerial = new Button() { Text = "连接当前设备", Left = 388, Top = y - 2, Width = 110, Height = 26 };
            btnConnectSerial.Click += (s, e) => ConnectCurrentDevice();
            this.Controls.AddRange(new Control[] { lblSerial, txtSerial, btnConnectSerial });
            y += 36;

            var lblPair = new Label() { Text = "配对(新设备):", Left = 12, Top = y + 3, Width = 90 };
            txtPairAddr = new TextBox() { Left = 104, Top = y, Width = 150 };
            var lblPc = new Label() { Text = "配对码:", Left = 264, Top = y + 3, Width = 48 };
            txtPairCode = new TextBox() { Left = 314, Top = y, Width = 70 };
            btnPair = new Button() { Text = "配对设备", Left = 392, Top = y, Width = 84, Height = 26 };
            btnPair.Click += (s, e) => PairDevice();
            var lblPairHint = new Label() { Text = "← 手机『无线调试→使用配对码配对设备』里的 IP:端口 + 6位码", Left = 484, Top = y + 3, Width = 290, ForeColor = Color.Gray };
            this.Controls.AddRange(new Control[] { lblPair, txtPairAddr, lblPc, txtPairCode, btnPair, lblPairHint });
            y += 40;

            var grp = new GroupBox() { Text = "投屏选项", Left = 12, Top = y, Width = 740, Height = 110 };
            var lb = new Label() { Text = "分辨率:", Left = 12, Top = 27, Width = 48 };
            cmbSize = new ComboBox() { Left = 62, Top = 24, Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSize.Items.AddRange(new object[] { "原生", "1920", "1600", "1280", "1024" });
            cmbSize.SelectedIndex = 0;
            var lb2 = new Label() { Text = "码率:", Left = 180, Top = 27, Width = 40 };
            cmbBitrate = new ComboBox() { Left = 220, Top = 24, Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbBitrate.Items.AddRange(new object[] { "8M", "6M", "4M", "2M" });
            cmbBitrate.SelectedIndex = 0;
            var lb3 = new Label() { Text = "帧率:", Left = 338, Top = 27, Width = 40 };
            cmbFps = new ComboBox() { Left = 380, Top = 24, Width = 80, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbFps.Items.AddRange(new object[] { "默认", "60", "30" });
            cmbFps.SelectedIndex = 0;
            chkScreenOff = new CheckBox() { Text = "控制时熄屏", Left = 12, Top = 60, Width = 110, Checked = true };
            chkStayAwake = new CheckBox() { Text = "保持唤醒", Left = 130, Top = 60, Width = 100, Checked = true };
            chkAudio = new CheckBox() { Text = "转发音频", Left = 240, Top = 60, Width = 90, Checked = true };
            chkAlwaysOnTop = new CheckBox() { Text = "窗口置顶", Left = 340, Top = 60, Width = 90, Checked = false };
            chkFullscreen = new CheckBox() { Text = "全屏", Left = 440, Top = 60, Width = 70, Checked = false };
            grp.Controls.AddRange(new Control[] { lb, cmbSize, lb2, cmbBitrate, lb3, cmbFps, chkScreenOff, chkStayAwake, chkAudio, chkAlwaysOnTop, chkFullscreen });
            this.Controls.Add(grp);
            y += 120;

            lblStatus = new Label() { Text = "状态: 就绪", Left = 12, Top = y, Width = 740 };
            this.Controls.Add(lblStatus);
            y += 26;

            txtLog = new TextBox()
            {
                Left = 12,
                Top = y,
                Width = 740,
                Height = this.Height - y - 45,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.Black,
                ForeColor = Color.Gainsboro,
                WordWrap = true
            };
            txtLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.Controls.Add(txtLog);
        }

        void Log(string msg)
        {
            if (this.InvokeRequired) { this.BeginInvoke((Action)(() => Log(msg))); return; }
            txtLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + "\r\n");
        }
        void SetStatus(string msg)
        {
            if (this.InvokeRequired) { this.BeginInvoke((Action)(() => SetStatus(msg))); return; }
            lblStatus.Text = "状态: " + msg;
        }
        void SetBusy(bool b)
        {
            if (this.InvokeRequired) { this.BeginInvoke((Action)(() => SetBusy(b))); return; }
            busy = b;
            btnDetect.Enabled = !b;
            btnScanOnly.Enabled = !b;
            btnLaunch.Enabled = !b;
        }
        void SetText(TextBox t, string v)
        {
            if (t.InvokeRequired) { t.BeginInvoke((Action)(() => t.Text = v)); return; }
            t.Text = v;
        }

        string Run(string exe, string args, int timeoutMs, out int exitCode)
        {
            exitCode = -1;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    System.Threading.Tasks.Task<string> soT = p.StandardOutput.ReadToEndAsync();
                    System.Threading.Tasks.Task<string> seT = p.StandardError.ReadToEndAsync();
                    int waited = 0;
                    while (!p.WaitForExit(150))
                    {
                        waited += 150;
                        if (cancelScan || waited >= timeoutMs) { try { p.Kill(); } catch { } break; }
                    }
                    try { p.WaitForExit(1500); } catch { }
                    exitCode = p.HasExited ? p.ExitCode : -1;
                    string so = "", se = "";
                    try { if (soT.Wait(1500)) so = soT.Result; } catch { }
                    try { if (seT.Wait(1500)) se = seT.Result; } catch { }
                    return (so + "\n" + se).Trim();
                }
            }
            catch (Exception ex) { return "ERR: " + ex.Message; }
        }

        string RunWithInput(string exe, string args, string input, int timeoutMs, out int exitCode)
        {
            exitCode = -1;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardInput = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    try { p.StandardInput.WriteLine(input); p.StandardInput.Close(); } catch { }
                    string so = p.StandardOutput.ReadToEnd();
                    string se = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } }
                    exitCode = p.HasExited ? p.ExitCode : -1;
                    return (so + "\n" + se).Trim();
                }
            }
            catch (Exception ex) { return "ERR: " + ex.Message; }
        }

        void PairDevice()
        {
            string addr = txtPairAddr.Text.Trim();
            string code = txtPairCode.Text.Trim();
            if (addr.Length == 0 || code.Length == 0)
            {
                Log("请在『配对』处填入手机『无线调试→使用配对码配对设备』显示的 IP:端口 和 6 位配对码。");
                return;
            }
            SetBusy(true);
            Thread th = new Thread(delegate()
            {
                try
                {
                    SetStatus("配对中...");
                    Log("配对: adb pair " + addr + "  (码 " + code + ")");
                    int ec;
                    string outp = RunWithInput(adbPath, "pair " + addr, code, 15000, out ec);
                    Log("pair 返回: " + outp.Replace("\r", "").Replace("\n", " | "));
                    if (outp.IndexOf("Successfully paired", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Log("配对成功！接着点『自动探测并投屏』即可。");
                        SetStatus("配对成功");
                    }
                    else
                    {
                        Log("配对可能失败：请确认配对弹窗仍打开、IP:端口 和配对码正确。");
                        SetStatus("配对失败");
                    }
                }
                catch (Exception ex) { Log("配对异常: " + ex.Message); }
                finally { SetBusy(false); }
            });
            th.IsBackground = true;
            th.Start();
        }

        string MdnsDetect()
        {
            int ec;
            string outp = Run(adbPath, "mdns services", 6000, out ec);
            Log("adb mdns services => " + outp.Replace("\r", "").Replace("\n", " | "));
            Match m = Regex.Match(outp, @"(?<ip>\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}):(?<port>\d{2,5})");
            if (m.Success) return m.Groups["ip"].Value + ":" + m.Groups["port"].Value;
            return null;
        }

        string TailscalePhoneIp()
        {
            string ts = null;
            string[] cands = new string[] { @"E:\Tailscale\tailscale.exe", @"C:\Program Files\Tailscale\tailscale.exe", @"C:\Program Files (x86)\Tailscale\tailscale.exe" };
            foreach (string cand in cands) { if (File.Exists(cand)) { ts = cand; break; } }
            if (ts == null) return null;
            int ec;
            string outp = Run(ts, "status", 5000, out ec);
            if (outp.StartsWith("ERR")) return null;
            Log("tailscale status => " + outp.Replace("\r", "").Replace("\n", " | "));
            foreach (string raw in outp.Split('\n'))
            {
                string l = raw.Trim();
                if (l.Length == 0) continue;
                if (Regex.IsMatch(l, "redmi|k70|23117|manet", RegexOptions.IgnoreCase))
                {
                    Match m = Regex.Match(l, @"(100\.\d{1,3}\.\d{1,3}\.\d{1,3})");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            return null;
        }

        List<int> ScanPorts(string ip, int start, int end, int timeoutMs, int workers)
        {
            ConcurrentBag<int> open = new ConcurrentBag<int>();
            object gate = new object();
            int next = start - 1;
            int total = end - start + 1;
            int scanned = 0;
            workers = Math.Max(1, Math.Min(workers, total));
            Thread[] arr = new Thread[workers];
            for (int i = 0; i < workers; i++)
            {
                Thread t = new Thread(delegate()
                {
                    while (!cancelScan)
                    {
                        int p;
                        lock (gate) { next++; p = next; if (p > end) return; }
                        try
                        {
                            using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                            {
                                IAsyncResult ar = s.BeginConnect(ip, p, null, null);
                                if (ar.AsyncWaitHandle.WaitOne(timeoutMs))
                                {
                                    try { s.EndConnect(ar); open.Add(p); } catch { }
                                }
                            }
                        }
                        catch { }
                        int done = Interlocked.Increment(ref scanned);
                        if (done % 5000 == 0) Log("...已扫描 " + done + "/" + total + " 端口");
                    }
                });
                t.IsBackground = true;
                t.Start();
                arr[i] = t;
            }
            foreach (Thread t in arr) t.Join();
            return new List<int>(open);
        }

        bool HostLikelyDrops(string ip)
        {
            try
            {
                using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    IAsyncResult ar = s.BeginConnect(ip, 45871, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(700))
                    {
                        try { s.EndConnect(ar); } catch { }
                        return false;
                    }
                }
            }
            catch { return false; }
            return true;
        }

        bool SleepCancel(int ms)
        {
            int left = ms;
            while (left > 0)
            {
                if (cancelScan) return true;
                int s = Math.Min(100, left);
                Thread.Sleep(s);
                left -= s;
            }
            return cancelScan;
        }

        string OnlineSerial(string devicesOut, string preferIp)
        {
            string best = null;
            foreach (string raw in devicesOut.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("List of devices")) continue;
                string[] tk = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (tk.Length < 2 || tk[1] != "device") continue;
                string s = tk[0];
                if (preferIp != null && s.IndexOf(preferIp, StringComparison.Ordinal) >= 0) return s;
                if (s.StartsWith("adb-")) return s;   // Android 无线调试的 mDNS 名称（adb devices 里的真实 serial）
                if (best == null) best = s;
            }
            return best;
        }

        bool IsOurSerial(string s, string ip)
        {
            return s != null && (s.IndexOf(ip, StringComparison.Ordinal) >= 0 || s.StartsWith("adb-"));
        }

        string AdbConnectVerify(string ip, int port)
        {
            string serial = ip + ":" + port;
            if (cancelScan) return null;
            int e1;
            Run(adbPath, "connect " + serial, 6000, out e1);
            for (int i = 0; i < 4; i++)
            {
                if (SleepCancel(400)) return null;
                int e2;
                string o2 = Run(adbPath, "devices", 6000, out e2);
                string on = OnlineSerial(o2, ip);
                if (IsOurSerial(on, ip)) return on;   // 返回 adb 里的真实 serial（可能是 mDNS 名或 IP:端口）
                // 若显示 offline（会话变脏），断开重连一次
                if (i == 1 && Regex.IsMatch(o2, Regex.Escape(serial) + @"\s+offline"))
                {
                    if (cancelScan) return null;
                    Log("检测到 " + serial + " 处于 offline，正在断开重连...");
                    Run(adbPath, "disconnect " + serial, 4000, out e2);
                    if (SleepCancel(400)) return null;
                    Run(adbPath, "connect " + serial, 6000, out e2);
                }
            }
            if (cancelScan) return null;
            // 兜底：重启 adb 服务再连一次（解决顽固 offline）——可被取消中断
            int e3;
            Log("尝试重启 adb 服务后重连 " + serial + " ...");
            Run(adbPath, "disconnect " + serial, 4000, out e3);
            if (cancelScan) { Log("已取消探测。"); return null; }
            Run(adbPath, "kill-server", 6000, out e3);
            if (SleepCancel(700)) return null;
            Run(adbPath, "start-server", 8000, out e3);
            if (cancelScan) return null;
            Run(adbPath, "connect " + serial, 8000, out e3);
            if (SleepCancel(900)) return null;
            string o4 = Run(adbPath, "devices", 6000, out e3);
            string on4 = OnlineSerial(o4, ip);
            if (IsOurSerial(on4, ip)) return on4;
            return null;
        }

        void StartDetect(bool autoLaunch, string forcedIp, string forcedSerial)
        {
            if (busy) return;
            SetBusy(true);
            cancelScan = false;
            SetStopButton(true, "取消探测");
            string ip = !string.IsNullOrEmpty(forcedIp) ? forcedIp : txtIp.Text.Trim();
            int ps = 30000, pe = 61000;
            int.TryParse(txtPortStart.Text.Trim(), out ps);
            int.TryParse(txtPortEnd.Text.Trim(), out pe);
            if (ps < 1) ps = 30000;
            if (pe > 65535 || pe < ps) pe = 61000;

            Thread th = new Thread(delegate()
            {
                try
                {
                    SetStatus("探测中...");
                    string found = null;

                    // ① 优先：局域网 mDNS 自动发现（同一 WiFi 首选，最快、无需 Tailscale）
                    Log("① 优先 mDNS 局域网自动发现...");
                    try
                    {
                        string maddr = MdnsDetect();
                        if (maddr != null)
                        {
                            Match mm = Regex.Match(maddr, @"(\d{1,3}(?:\.\d{1,3}){3}):(\d{2,5})");
                            if (mm.Success)
                            {
                                found = AdbConnectVerify(mm.Groups[1].Value, int.Parse(mm.Groups[2].Value));
                                if (found != null) Log("局域网发现并连接: " + found);
                            }
                            else { found = maddr; Log("局域网发现设备: " + found); }
                        }
                    }
                    catch (Exception ex) { Log("mDNS 出错: " + ex.Message); }
                    if (cancelScan) { Log("已取消探测。"); return; }

                    // ② 其次：已知设备/上次端口（跨网络 / Tailscale 场景的快速尝试）
                    if (found == null)
                    {
                        string trySerial = !string.IsNullOrEmpty(forcedSerial) ? forcedSerial : lastSerial;
                        if (!string.IsNullOrEmpty(trySerial))
                        {
                            Log("② 尝试已知设备 " + trySerial + " ...");
                            string[] pp = trySerial.Split(':');
                            int lport;
                            if (pp.Length == 2 && int.TryParse(pp[1], out lport))
                            {
                                found = AdbConnectVerify(pp[0], lport);
                                if (found != null) Log("该端口仍可用: " + found);
                                if (cancelScan) { Log("已取消探测。"); return; }
                            }
                        }
                    }

                    // 2) 确定 IP
                    if (found == null)
                    {
                        if (string.IsNullOrEmpty(ip))
                        {
                            Log("③ mDNS 未发现，尝试从 Tailscale 识别手机 IP...");
                            string tip = TailscalePhoneIp();
                            if (tip != null) { ip = tip; SetText(txtIp, tip); Log("Tailscale 手机 IP: " + tip); }
                        }
                        if (string.IsNullOrEmpty(ip))
                        {
                            Log("无法确定手机 IP，请手动填写（Tailscale 一般是 100.x）。");
                            SetStatus("需要手机IP");
                            return;
                        }

                        // 3) 端口探测：优先直连（手机屏幕上的端口），再扫描
                        if (HostLikelyDrops(ip))
                            Log("注意：该 IP 对关闭端口无响应（可能不可达/被防火墙丢包），扫描会很慢；若不确定请点『取消探测』核对 IP。");
                        if (cancelScan) { Log("已取消探测。"); return; }

                        if (ps == pe)
                        {
                            Log("④ 直连指定端口 " + ip + ":" + ps + " ...");
                            found = AdbConnectVerify(ip, ps);
                            if (found != null) Log("直连成功: " + found);
                            if (cancelScan) { Log("已取消探测。"); return; }
                        }
                        else
                        {
                            // 先试起始端口（通常等于手机当前无线调试端口）。adb connect 自带较长超时，适合 Tailscale 等高延迟网络
                            Log("④ 先尝试起始端口 " + ip + ":" + ps + " ...");
                            found = AdbConnectVerify(ip, ps);
                            if (found != null) Log("起始端口可用: " + found);
                            if (cancelScan) { Log("已取消探测。"); return; }
                        }

                        if (found == null && ps != pe)
                        {
                            Log("⑤ 扫描 " + ip + " 端口 " + ps + "-" + pe + " ...");
                            Stopwatch sw = Stopwatch.StartNew();
                            int mid = Math.Min(pe, 50000);
                            List<int> ports = ScanPorts(ip, ps, mid, 1200, 600);
                            if (ports.Count == 0 && pe > 50000 && !cancelScan)
                            {
                                Log("   前段未发现，继续扫描 " + (mid + 1) + "-" + pe + " ...");
                                ports = ScanPorts(ip, mid + 1, pe, 1200, 600);
                            }
                            sw.Stop();
                            if (ports.Count == 0) Log("扫描结束，未发现开放端口（用时 " + sw.Elapsed.TotalSeconds.ToString("0.0") + "s）。");
                            else Log("开放端口: " + string.Join(",", ports.Select(delegate(int x) { return x.ToString(); }).ToArray()) + "（用时 " + sw.Elapsed.TotalSeconds.ToString("0.0") + "s）");

                            Log("⑥ 逐个尝试 adb 连接以确认 adb 端口...");
                            foreach (int pt in ports)
                            {
                                if (cancelScan) { Log("已取消探测。"); return; }
                                string s = AdbConnectVerify(ip, pt);
                                if (s != null) { found = s; break; }
                            }
                        }
                    }

                    if (found == null)
                    {
                        Log("未找到可用的 adb 连接端口。请确认：无线调试已开启、已配对、IP 正确。");
                        SetStatus("未找到设备");
                        return;
                    }

                    Log("连接成功: " + found);
                    lastSerial = found;
                    SetText(txtSerial, found);
                    string model = GetModel(found);
                    UpsertDevice(ip, found, model);
                    SaveSettings();
                    SetStatus("已连接 " + found + (string.IsNullOrEmpty(model) ? "" : " (" + model + ")"));
                    SetBusy(false);
                    if (autoLaunch) LaunchScrcpy(found);
                }
                catch (Exception ex)
                {
                    Log("探测异常: " + ex.Message);
                    SetStatus("出错");
                }
                finally
                {
                    if (cancelScan) { SetStatus("已取消"); }
                    SetBusy(false);
                    cancelScan = false;
                    bool running = scrcpyProc != null && !scrcpyProc.HasExited;
                    SetStopButton(running, "停止投屏");
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ConnectCurrentDevice()
        {
            string s = txtSerial.Text.Trim();
            if (s.Length == 0) { Log("请先在『当前设备』填写手机『无线调试』页显示的 IP:端口（或 adb serial）。"); return; }
            SetBusy(true);
            SetStatus("连接中...");
            Thread th = new Thread(delegate()
            {
                try
                {
                    string found = null;
                    Match m = Regex.Match(s, @"^(?<ip>\d{1,3}(?:\.\d{1,3}){3}):(?<port>\d{2,5})$");
                    if (m.Success)
                    {
                        Log("连接当前设备: adb connect " + s + " ...");
                        found = AdbConnectVerify(m.Groups["ip"].Value, int.Parse(m.Groups["port"].Value));
                        if (found == null)
                        {
                            Log("连接失败: " + s + "（确认无线调试已开、IP:端口正确、手机与电脑在同一可达网络）");
                            SetStatus("连接失败");
                            return;
                        }
                        Log("连接成功: " + found);
                        SetText(txtSerial, found);
                    }
                    else
                    {
                        int ec;
                        string o = Run(adbPath, "devices", 6000, out ec);
                        if (Regex.IsMatch(o, Regex.Escape(s) + @"\s+device")) { found = s; Log("设备已在线: " + s); }
                        else { Log("该 serial 当前不在线: " + s + "（若填的是 IP:端口，请确认格式为 IP:端口）"); SetStatus("连接失败"); return; }
                    }
                    string model = GetModel(found);
                    string ipOnly = found.Contains(":") ? found.Split(':')[0] : found;
                    try { UpsertDevice(ipOnly, found, model); SaveSettings(); } catch { }
                    SetText(txtSerial, found);
                    SetStatus("已连接 " + found + (string.IsNullOrEmpty(model) ? "" : " (" + model + ")"));
                    SetBusy(false);
                    LaunchScrcpy(found);
                }
                catch (Exception ex) { Log("连接异常: " + ex.Message); SetStatus("出错"); }
                finally { SetBusy(false); }
            });
            th.IsBackground = true;
            th.Start();
        }

        void LaunchWithSerial()
        {
            string s = txtSerial.Text.Trim();
            if (s.Length == 0) { Log("请先探测，或在上方『当前设备』填入 IP:端口。"); return; }
            LaunchScrcpy(s);
        }

        void LaunchScrcpy(string serial)
        {
            try
            {
                lock (scrcpyLock)
                {
                    if (scrcpyProc != null && !scrcpyProc.HasExited) { Log("已在投屏中。"); return; }
                }
                StringBuilder sb = new StringBuilder();
                sb.Append("-s \"").Append(serial).Append("\"");

                string size = cmbSize.SelectedItem as string;
                if (size != null && size != "原生") sb.Append(" --max-size=").Append(size);
                string br = cmbBitrate.SelectedItem as string;
                if (br != null) sb.Append(" --video-bit-rate=").Append(br);
                string fps = cmbFps.SelectedItem as string;
                if (fps != null && fps != "默认") sb.Append(" --max-fps=").Append(fps);
                if (chkScreenOff.Checked) sb.Append(" --turn-screen-off");
                if (chkStayAwake.Checked) sb.Append(" --stay-awake");
                if (!chkAudio.Checked) sb.Append(" --no-audio");
                if (chkAlwaysOnTop.Checked) sb.Append(" --always-on-top");
                if (chkFullscreen.Checked) sb.Append(" --fullscreen");

                string args = sb.ToString();
                Log("启动 scrcpy: " + args);

                ProcessStartInfo psi = new ProcessStartInfo(scrcpyPath, args);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                Process p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object s2, DataReceivedEventArgs e2) { if (!string.IsNullOrEmpty(e2.Data)) Log(e2.Data); };
                p.ErrorDataReceived += delegate(object s2, DataReceivedEventArgs e2) { if (!string.IsNullOrEmpty(e2.Data)) Log(e2.Data); };
                p.EnableRaisingEvents = true;
                p.Exited += delegate(object s2, EventArgs e2)
                {
                    Log("scrcpy 已退出。");
                    if (this.InvokeRequired) this.BeginInvoke((Action)(delegate { btnStop.Enabled = false; SetStatus("已停止"); }));
                    else { btnStop.Enabled = false; SetStatus("已停止"); }
                };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                lock (scrcpyLock) { scrcpyProc = p; }
                SetStopButton(true, "停止投屏");
                SetStatus("投屏中 " + serial);
            }
            catch (Exception ex)
            {
                Log("启动 scrcpy 失败: " + ex.Message);
            }
        }

        void OpenSoundSettings()
        {
            try { Process.Start("control", "mmsys.cpl,,0"); Log("已打开 Windows 声音设置：把『默认播放设备』切到『扬声器』即可听到手机声音。"); }
            catch (Exception ex) { Log("打开声音设置失败: " + ex.Message); }
        }

        void OnStopClick()
        {
            if (busy) { cancelScan = true; Log("已请求取消探测..."); return; }
            StopScrcpy();
        }

        void SetStopButton(bool enable, string text)
        {
            if (this.InvokeRequired) { this.BeginInvoke((Action)(() => SetStopButton(enable, text))); return; }
            btnStop.Enabled = enable;
            btnStop.Text = text;
        }

        void StopScrcpy()
        {
            try
            {
                lock (scrcpyLock)
                {
                    if (scrcpyProc != null && !scrcpyProc.HasExited) { scrcpyProc.Kill(); Log("已停止 scrcpy。"); }
                }
                btnStop.Enabled = false;
                SetStatus("已停止");
            }
            catch (Exception ex) { Log("停止失败: " + ex.Message); }
        }

        // ---------- 多设备记忆 ----------
        void LoadDevices()
        {
            try
            {
                devices.Clear();
                if (!File.Exists(devicesPath)) return;
                foreach (string raw in File.ReadAllLines(devicesPath))
                {
                    string line = raw;
                    if (line.Trim().Length == 0) continue;
                    string[] parts = line.Split('\t');
                    Device d = new Device();
                    d.Name = parts.Length > 0 ? parts[0] : "";
                    d.Ip = parts.Length > 1 ? parts[1] : "";
                    d.Serial = parts.Length > 2 ? parts[2] : "";
                    if (d.Ip.Length > 0) devices.Add(d);
                }
            }
            catch { }
        }

        void SaveDevices()
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (Device d in devices)
                {
                    string name = (d.Name ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                    string ip = (d.Ip ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                    string serial = (d.Serial ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                    lines.Add(name + "\t" + ip + "\t" + serial);
                }
                File.WriteAllLines(devicesPath, lines.ToArray());
            }
            catch { }
        }

        void RefreshDeviceCombo(Device select)
        {
            if (this.InvokeRequired) { this.BeginInvoke((Action)(() => RefreshDeviceCombo(select))); return; }
            cboDevices.Items.Clear();
            int sel = -1;
            for (int i = 0; i < devices.Count; i++)
            {
                Device d = devices[i];
                string label = (string.IsNullOrEmpty(d.Name) ? d.Ip : d.Name) + "  (" + d.Ip + ")";
                cboDevices.Items.Add(label);
                if (select != null && object.ReferenceEquals(d, select)) sel = i;
            }
            if (sel >= 0) cboDevices.SelectedIndex = sel;
            else if (cboDevices.Items.Count > 0) cboDevices.SelectedIndex = 0;
        }

        Device CurrentDevice()
        {
            int i = cboDevices.SelectedIndex;
            if (i >= 0 && i < devices.Count) return devices[i];
            return null;
        }

        void OnDeviceSelected()
        {
            Device d = CurrentDevice();
            if (d == null) return;
            if (!string.IsNullOrEmpty(d.Ip)) SetText(txtIp, d.Ip);
            SetText(txtSerial, string.IsNullOrEmpty(d.Serial) ? "" : d.Serial);
        }

        void SwitchToSelected()
        {
            Device d = CurrentDevice();
            if (d == null) { Log("请先在『设备』下拉框选一个设备（探测成功会自动记忆）。"); return; }
            if (!string.IsNullOrEmpty(d.Ip)) SetText(txtIp, d.Ip);
            Log("切换到设备: " + (string.IsNullOrEmpty(d.Name) ? d.Ip : d.Name));
            StartDetect(true, d.Ip, d.Serial);
        }

        void SaveCurrentDevice()
        {
            string ip = txtIp.Text.Trim();
            if (ip.Length == 0) { Log("请先填写手机 IP 再保存。"); return; }
            string serial = txtSerial.Text.Trim();
            string model = serial.Length > 0 ? GetModel(serial) : null;
            UpsertDevice(ip, serial, model);
            Log("已保存设备: " + ip);
        }

        void DeleteSelectedDevice()
        {
            Device d = CurrentDevice();
            if (d == null) { Log("当前没有可删除的设备。"); return; }
            devices.Remove(d);
            SaveDevices();
            RefreshDeviceCombo(null);
            Log("已删除设备: " + (string.IsNullOrEmpty(d.Name) ? d.Ip : d.Name));
        }

        void UpsertDevice(string ip, string serial, string name)
        {
            if (string.IsNullOrEmpty(ip)) return;
            Device d = null;
            foreach (Device x in devices) { if (x.Ip == ip) { d = x; break; } }
            if (d == null) { d = new Device(); d.Ip = ip; devices.Add(d); }
            if (!string.IsNullOrEmpty(name)) d.Name = name; else if (string.IsNullOrEmpty(d.Name)) d.Name = ip;
            if (!string.IsNullOrEmpty(serial)) d.Serial = serial;
            SaveDevices();
            RefreshDeviceCombo(d);
        }

        string GetModel(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return null;
            int ec;
            string o = Run(adbPath, "-s \"" + serial + "\" shell getprop ro.product.marketname", 4000, out ec);
            o = (o == null ? "" : o.Trim());
            if (o.Length == 0 || o.StartsWith("ERR"))
            {
                o = Run(adbPath, "-s \"" + serial + "\" shell getprop ro.product.model", 4000, out ec);
                o = (o == null ? "" : o.Trim());
            }
            if (o.Length == 0 || o.StartsWith("ERR")) return null;
            return o;
        }

        // ---------- 托盘最小化 ----------
        void SetupTray()
        {
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            tray = new NotifyIcon();
            tray.Icon = this.Icon != null ? this.Icon : SystemIcons.Application;
            tray.Text = "scrcpy 控制器";
            tray.Visible = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem miShow = new ToolStripMenuItem("显示主窗口");
            miShow.Click += (s, e) => RestoreFromTray();
            ToolStripMenuItem miDetect = new ToolStripMenuItem("自动探测并投屏");
            miDetect.Click += (s, e) => { RestoreFromTray(); StartDetect(true, null, null); };
            ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
            miExit.Click += (s, e) => { allowExit = true; tray.Visible = false; this.Close(); };
            menu.Items.Add(miShow);
            menu.Items.Add(miDetect);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => RestoreFromTray();
            this.Resize += (s, e) => { if (this.WindowState == FormWindowState.Minimized) { this.Hide(); ShowTrayBalloon("已最小化到托盘，双击托盘图标可恢复"); } };
            this.FormClosing += OnFormClosingHandler;
        }

        void RestoreFromTray()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        void ShowTrayBalloon(string msg)
        {
            try { tray.BalloonTipTitle = "scrcpy 控制器"; tray.BalloonTipText = msg; tray.ShowBalloonTip(2000); } catch { }
        }

        void OnFormClosingHandler(object s, FormClosingEventArgs e)
        {
            if (!allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                ShowTrayBalloon("已最小化到托盘，右键托盘图标可退出");
            }
        }

        void LoadSettings()
        {
            try
            {
                if (!File.Exists(settingsPath)) return;
                foreach (string line in File.ReadAllLines(settingsPath))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "ip": txtIp.Text = v; break;
                        case "portStart": txtPortStart.Text = v; break;
                        case "portEnd": txtPortEnd.Text = v; break;
                        case "size": if (cmbSize.Items.Contains(v)) cmbSize.SelectedItem = v; break;
                        case "bitrate": if (cmbBitrate.Items.Contains(v)) cmbBitrate.SelectedItem = v; break;
                        case "fps": if (cmbFps.Items.Contains(v)) cmbFps.SelectedItem = v; break;
                        case "screenoff": chkScreenOff.Checked = v == "1"; break;
                        case "stayawake": chkStayAwake.Checked = v == "1"; break;
                        case "audio": chkAudio.Checked = v == "1"; break;
                        case "ontop": chkAlwaysOnTop.Checked = v == "1"; break;
                        case "fullscreen": chkFullscreen.Checked = v == "1"; break;
                        case "lastserial": lastSerial = v; break;
                    }
                }
            }
            catch { }
        }

        void SaveSettings()
        {
            try
            {
                List<string> lines = new List<string>();
                lines.Add("ip=" + txtIp.Text.Trim());
                lines.Add("portStart=" + txtPortStart.Text.Trim());
                lines.Add("portEnd=" + txtPortEnd.Text.Trim());
                lines.Add("size=" + (cmbSize.SelectedItem as string));
                lines.Add("bitrate=" + (cmbBitrate.SelectedItem as string));
                lines.Add("fps=" + (cmbFps.SelectedItem as string));
                lines.Add("screenoff=" + (chkScreenOff.Checked ? "1" : "0"));
                lines.Add("stayawake=" + (chkStayAwake.Checked ? "1" : "0"));
                lines.Add("audio=" + (chkAudio.Checked ? "1" : "0"));
                lines.Add("ontop=" + (chkAlwaysOnTop.Checked ? "1" : "0"));
                lines.Add("fullscreen=" + (chkFullscreen.Checked ? "1" : "0"));
                lines.Add("lastserial=" + lastSerial);
                File.WriteAllLines(settingsPath, lines.ToArray());
            }
            catch { }
        }
    }
}
