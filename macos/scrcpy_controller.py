#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Scrcpy 控制器 · 跨平台 GUI（Windows / macOS / Linux）

基于原生 scrcpy 的安卓无线投屏/远程控制图形界面：
自动探测 IP/端口、多设备记忆、一键切换、默认熄屏、音频转发、配对。

依赖：Python3（含 tkinter）+ scrcpy + adb
  macOS 安装：  brew install scrcpy python-tk
  Windows：     使用同目录 scrcpy\\ 文件夹（含 scrcpy.exe / adb.exe），或安装到 PATH
  Linux：       apt install scrcpy adb python3-tk

运行： python3 scrcpy_controller.py
"""

import os
import sys
import re
import json
import socket
import shutil
import platform
import threading
import subprocess
import time
import tkinter as tk
from tkinter import ttk, scrolledtext, messagebox

APP_TITLE = "Scrcpy 控制器 · 安卓无线投屏"
HOME = os.path.expanduser("~")
CONF_DIR = os.path.join(HOME, ".scrcpy-controller")
SETTINGS_PATH = os.path.join(CONF_DIR, "settings.json")
DEVICES_PATH = os.path.join(CONF_DIR, "devices.json")


def base_dir():
    if getattr(sys, "frozen", False):
        return os.path.dirname(sys.executable)
    return os.path.dirname(os.path.abspath(__file__))


def find_tool(name):
    b = base_dir()
    cands = [
        os.path.join(b, "scrcpy", name),
        os.path.join(b, "scrcpy", name + ".exe"),
        os.path.join(b, name),
        os.path.join(b, name + ".exe"),
    ]
    for c in cands:
        if os.path.isfile(c):
            return c
    return shutil.which(name)


SCRCPY = find_tool("scrcpy")
ADB = find_tool("adb")


def run(cmd, timeout=None, input_text=None):
    try:
        p = subprocess.run(
            cmd, capture_output=True, text=True, timeout=timeout, input=input_text
        )
        return p.returncode, (p.stdout or "") + (p.stderr or "")
    except subprocess.TimeoutExpired:
        return -1, "TIMEOUT"
    except Exception as e:  # noqa
        return -2, str(e)


def adb_devices():
    if not ADB:
        return ""
    _, out = run([ADB, "devices"], timeout=8)
    return out


def mdns_detect():
    if not ADB:
        return None
    _, out = run([ADB, "mdns", "services"], timeout=6)
    m = re.search(r"(\d{1,3}(?:\.\d{1,3}){3}):(\d{2,5})", out)
    return "%s:%s" % (m.group(1), m.group(2)) if m else None


def is_serial_device(serial):
    out = adb_devices()
    return re.search(re.escape(serial) + r"\s+device", out) is not None


def adb_connect_verify(ip, port):
    if not ADB:
        return None
    serial = "%s:%d" % (ip, port)
    run([ADB, "connect", serial], timeout=6)
    for _ in range(6):
        time.sleep(0.4)
        if is_serial_device(serial):
            return serial
    return None


def scan_ports(ip, start, end, timeout=1.2, workers=400, stop_flag=None, progress=None):
    open_ports = []
    lock = threading.Lock()
    state = {"idx": start}
    total = end - start + 1
    done = {"n": 0}

    def worker():
        while True:
            with lock:
                if stop_flag is not None and stop_flag.is_set():
                    return
                if state["idx"] > end:
                    return
                p = state["idx"]
                state["idx"] += 1
            s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            s.settimeout(timeout)
            try:
                if s.connect_ex((ip, p)) == 0:
                    with lock:
                        open_ports.append(p)
            except Exception:
                pass
            finally:
                s.close()
            with lock:
                done["n"] += 1
                if progress and done["n"] % 4000 == 0:
                    progress(done["n"], total)

    threads = [threading.Thread(target=worker, daemon=True)
               for _ in range(min(workers, max(1, total)))]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    return sorted(open_ports)


def adb_pair(addr, code):
    if not ADB:
        return False, "adb 未找到"
    rc, out = run([ADB, "pair", addr, code], timeout=15)
    if "Successfully paired" in out:
        return True, out
    rc2, out2 = run([ADB, "pair", addr], timeout=15, input_text=code + "\n")
    return ("Successfully paired" in out2), (out + "\n" + out2)


def get_model(serial):
    if not ADB:
        return None
    _, out = run([ADB, "-s", serial, "shell", "getprop", "ro.product.marketname"], timeout=5)
    out = out.strip()
    if not out or out.startswith("error") or "getprop" in out and len(out) > 60:
        out = ""
    if not out:
        _, out = run([ADB, "-s", serial, "shell", "getprop", "ro.product.model"], timeout=5)
        out = out.strip()
    return out or None


def ensure_conf():
    try:
        os.makedirs(CONF_DIR, exist_ok=True)
    except Exception:
        pass


def load_json(path, default):
    try:
        with open(path, "r", encoding="utf-8") as f:
            return json.load(f)
    except Exception:
        return default


def save_json(path, obj):
    try:
        ensure_conf()
        with open(path, "w", encoding="utf-8") as f:
            json.dump(obj, f, ensure_ascii=False, indent=2)
    except Exception:
        pass


class App(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title(APP_TITLE)
        self.geometry("820x680")
        self.minsize(720, 560)
        self.configure(bg="#f5f6f8")
        self.proc = None
        self.busy = False
        self.cancel = threading.Event()
        self.devices = []          # [{name, ip, serial}]
        self.settings = {}
        self._build()
        self._load_settings()
        self.devices = load_json(DEVICES_PATH, [])
        self._refresh_devices(None)
        self.log("就绪。")
        self.log("scrcpy: %s" % SCRCPY)
        self.log("adb:    %s" % ADB)
        if not SCRCPY:
            self.log("⚠ 未找到 scrcpy，请安装：macOS `brew install scrcpy` / Windows 放到同目录 scrcpy 文件夹")
        if not ADB:
            self.log("⚠ 未找到 adb")

    # ---------- UI ----------
    def _build(self):
        pad = {"padx": 8, "pady": 4}

        # 设备行
        f0 = tk.Frame(self, bg="#f5f6f8"); f0.pack(fill="x", **pad)
        tk.Label(f0, text="设备:", bg="#f5f6f8").pack(side="left")
        self.cbo = ttk.Combobox(f0, width=30, state="readonly")
        self.cbo.pack(side="left", padx=4)
        self.cbo.bind("<<ComboboxSelected>>", lambda e: self._on_select())
        ttk.Button(f0, text="切换并投屏", command=self.switch_selected).pack(side="left", padx=2)
        ttk.Button(f0, text="保存当前", command=self.save_current).pack(side="left", padx=2)
        ttk.Button(f0, text="删除", command=self.del_selected).pack(side="left", padx=2)

        # IP / 端口范围
        f1 = tk.Frame(self, bg="#f5f6f8"); f1.pack(fill="x", **pad)
        tk.Label(f1, text="手机IP:", bg="#f5f6f8").pack(side="left")
        self.ip = tk.StringVar()
        tk.Entry(f1, textvariable=self.ip, width=18).pack(side="left", padx=4)
        tk.Label(f1, text="端口范围:", bg="#f5f6f8").pack(side="left", padx=(10, 0))
        self.pstart = tk.StringVar(value="30000")
        self.pend = tk.StringVar(value="61000")
        tk.Entry(f1, textvariable=self.pstart, width=7).pack(side="left", padx=2)
        tk.Label(f1, text="-", bg="#f5f6f8").pack(side="left")
        tk.Entry(f1, textvariable=self.pend, width=7).pack(side="left", padx=2)
        tk.Label(f1, text="(留空IP可尝试自动识别)", fg="gray", bg="#f5f6f8").pack(side="left", padx=6)

        # 按钮行
        f2 = tk.Frame(self, bg="#f5f6f8"); f2.pack(fill="x", **pad)
        self.btn_detect = ttk.Button(f2, text="自动探测并投屏", command=lambda: self.start_detect(True))
        self.btn_detect.pack(side="left")
        self.btn_scan = ttk.Button(f2, text="仅探测 IP/端口", command=lambda: self.start_detect(False))
        self.btn_scan.pack(side="left", padx=4)
        self.btn_launch = ttk.Button(f2, text="连接并投屏", command=self.launch_with_serial)
        self.btn_launch.pack(side="left", padx=4)
        self.btn_stop = ttk.Button(f2, text="停止投屏", command=self.on_stop, state="disabled")
        self.btn_stop.pack(side="left", padx=4)

        # 当前设备 / 配对
        f3 = tk.Frame(self, bg="#f5f6f8"); f3.pack(fill="x", **pad)
        tk.Label(f3, text="当前设备:", bg="#f5f6f8").pack(side="left")
        self.serial = tk.StringVar()
        tk.Entry(f3, textvariable=self.serial, width=26, state="readonly").pack(side="left", padx=4)
        tk.Label(f3, text="配对IP:端口:", bg="#f5f6f8").pack(side="left", padx=(12, 0))
        self.pairaddr = tk.StringVar()
        tk.Entry(f3, textvariable=self.pairaddr, width=18).pack(side="left", padx=2)
        tk.Label(f3, text="配对码:", bg="#f5f6f8").pack(side="left")
        self.paircode = tk.StringVar()
        tk.Entry(f3, textvariable=self.paircode, width=8).pack(side="left", padx=2)
        ttk.Button(f3, text="配对设备", command=self.do_pair).pack(side="left", padx=4)

        # 选项
        f4 = tk.LabelFrame(self, text="投屏选项", bg="#f5f6f8", padx=8, pady=6)
        f4.pack(fill="x", **pad)
        tk.Label(f4, text="分辨率:", bg="#f5f6f8").grid(row=0, column=0, sticky="w")
        self.size = ttk.Combobox(f4, width=8, state="readonly", values=["原生", "1920", "1600", "1280", "1024"])
        self.size.set("原生"); self.size.grid(row=0, column=1, padx=4)
        tk.Label(f4, text="码率:", bg="#f5f6f8").grid(row=0, column=2, sticky="w")
        self.bitrate = ttk.Combobox(f4, width=6, state="readonly", values=["8M", "6M", "4M", "2M"])
        self.bitrate.set("8M"); self.bitrate.grid(row=0, column=3, padx=4)
        tk.Label(f4, text="帧率:", bg="#f5f6f8").grid(row=0, column=4, sticky="w")
        self.fps = ttk.Combobox(f4, width=6, state="readonly", values=["默认", "60", "30"])
        self.fps.set("默认"); self.fps.grid(row=0, column=5, padx=4)
        self.screen_off = tk.BooleanVar(value=True)
        self.stay_awake = tk.BooleanVar(value=True)
        self.audio = tk.BooleanVar(value=True)
        self.ontop = tk.BooleanVar(value=False)
        self.fullscreen = tk.BooleanVar(value=False)
        tk.Checkbutton(f4, text="控制时熄屏", variable=self.screen_off, bg="#f5f6f8").grid(row=1, column=0, columnspan=2, sticky="w", pady=(6, 0))
        tk.Checkbutton(f4, text="保持唤醒", variable=self.stay_awake, bg="#f5f6f8").grid(row=1, column=2, sticky="w", pady=(6, 0))
        tk.Checkbutton(f4, text="转发音频", variable=self.audio, bg="#f5f6f8").grid(row=1, column=3, sticky="w", pady=(6, 0))
        tk.Checkbutton(f4, text="窗口置顶", variable=self.ontop, bg="#f5f6f8").grid(row=1, column=4, sticky="w", pady=(6, 0))
        tk.Checkbutton(f4, text="全屏", variable=self.fullscreen, bg="#f5f6f8").grid(row=1, column=5, sticky="w", pady=(6, 0))

        # 日志
        self.logbox = scrolledtext.ScrolledText(self, height=16, bg="#111", fg="#dddddd", insertbackground="#fff")
        self.logbox.pack(fill="both", expand=True, padx=8, pady=6)
        self.logbox.configure(state="disabled")

    def log(self, msg):
        ts = time.strftime("%H:%M:%S")
        self.logbox.configure(state="normal")
        self.logbox.insert("end", "[%s] %s\n" % (ts, msg))
        self.logbox.see("end")
        self.logbox.configure(state="disabled")

    # ---------- 设备记忆 ----------
    def _refresh_devices(self, select):
        labels = ["%s  (%s)" % (d.get("name") or d.get("ip"), d.get("ip")) for d in self.devices]
        self.cbo["values"] = labels
        if select is not None and select in self.devices:
            self.cbo.current(self.devices.index(select))
        elif labels:
            self.cbo.current(0)

    def current_device(self):
        i = self.cbo.current()
        if 0 <= i < len(self.devices):
            return self.devices[i]
        return None

    def _on_select(self):
        d = self.current_device()
        if not d:
            return
        self.ip.set(d.get("ip", ""))
        self.serial.set(d.get("serial", "") or "")

    def switch_selected(self):
        d = self.current_device()
        if not d:
            self.log("请先选一个设备（探测成功会自动记忆）。")
            return
        if d.get("ip"):
            self.ip.set(d["ip"])
        self.start_detect(True, forced_ip=d.get("ip"), forced_serial=d.get("serial"))

    def save_current(self):
        ip = self.ip.get().strip()
        if not ip:
            self.log("请先填写手机 IP 再保存。")
            return
        serial = self.serial.get().strip()
        model = get_model(serial) if serial else None
        self.upsert(ip, serial, model)

    def del_selected(self):
        d = self.current_device()
        if not d:
            return
        self.devices.remove(d)
        save_json(DEVICES_PATH, self.devices)
        self._refresh_devices(None)
        self.log("已删除设备: %s" % (d.get("name") or d.get("ip")))

    def upsert(self, ip, serial, name):
        if not ip:
            return
        found = next((x for x in self.devices if x.get("ip") == ip), None)
        if not found:
            found = {"ip": ip, "name": name or ip, "serial": serial or ""}
            self.devices.append(found)
        else:
            if name:
                found["name"] = name
            if serial:
                found["serial"] = serial
        save_json(DEVICES_PATH, self.devices)
        self._refresh_devices(found)

    # ---------- 探测 ----------
    def set_busy(self, b):
        self.busy = b
        st = "disabled" if b else "normal"
        for w in (self.btn_detect, self.btn_scan, self.btn_launch):
            w.configure(state=st)
        self.btn_stop.configure(state="normal" if b else "disabled", text="取消探测" if b else "停止投屏")

    def start_detect(self, auto_launch, forced_ip=None, forced_serial=None):
        if self.busy:
            return
        self.cancel.clear()
        self.set_busy(True)
        ip = forced_ip or self.ip.get().strip()
        try:
            ps = int(self.pstart.get()); pe = int(self.pend.get())
        except Exception:
            ps, pe = 30000, 61000
        threading.Thread(target=self._detect_thread, args=(auto_launch, ip, forced_serial, ps, pe), daemon=True).start()

    def _detect_thread(self, auto_launch, ip, forced_serial, ps, pe):
        try:
            self.log("开始探测...")
            found = None
            # ⓪ 已知端口
            try_serial = forced_serial or self.settings.get("lastSerial")
            if try_serial:
                self.log("⓪ 尝试已知设备 %s ..." % try_serial)
                addr = try_serial.split(":")
                if len(addr) == 2 and addr[1].isdigit():
                    found = adb_connect_verify(addr[0], int(addr[1]))
                    if found:
                        self.log("该端口仍可用: %s" % found)
            # ① mDNS
            if not found and not self.cancel.is_set():
                self.log("① 尝试 mDNS 自动发现...")
                found = mdns_detect()
                if found:
                    self.log("mDNS 发现: %s" % found)
            # ② IP：优先直连（手机当前端口），再扫描
            if not found and not self.cancel.is_set():
                if not ip:
                    self.log("请填写手机 IP（局域网 192.168.x.x，Tailscale 100.x）。")
                    return
                # 先试起始端口（通常等于手机当前无线调试端口）。adb connect 自带长超时，适合 Tailscale 高延迟
                self.log("② 先尝试起始端口 %s:%d ..." % (ip, ps))
                found = adb_connect_verify(ip, ps)
                if found:
                    self.log("起始端口可用: %s" % found)
                if not found and ps != pe and not self.cancel.is_set():
                    self.log("②' 扫描 %s 端口 %d-%d ..." % (ip, ps, pe))
                    t0 = time.time()
                    mid = min(pe, 50000)
                    ports = scan_ports(ip, ps, mid, stop_flag=self.cancel,
                                       progress=lambda d, t: self.log("...已扫描 %d/%d" % (d, t)))
                    if not ports and pe > 50000 and not self.cancel.is_set():
                        self.log("   前段未发现，继续 %d-%d ..." % (mid + 1, pe))
                        ports = scan_ports(ip, mid + 1, pe, stop_flag=self.cancel)
                    self.log("开放端口: %s (%.1fs)" % (ports or "无", time.time() - t0))
                    self.log("③ adb 连接验证...")
                    for p in ports:
                        if self.cancel.is_set():
                            return
                        s = adb_connect_verify(ip, p)
                        if s:
                            found = s
                            break
            if self.cancel.is_set():
                self.log("已取消探测。")
                return
            if not found:
                self.log("未找到可用设备：确认无线调试已开、已配对、IP 正确。")
                return
            self.log("连接成功: %s" % found)
            self.settings["lastSerial"] = found
            self.serial.set(found)
            model = get_model(found)
            conn_ip = found.split(":")[0]
            self.upsert(conn_ip, found, model)
            self.save_settings()
            if auto_launch:
                self.launch_scrcpy(found)
        finally:
            self.set_busy(False)

    # ---------- 配对 ----------
    def do_pair(self):
        addr = self.pairaddr.get().strip()
        code = self.paircode.get().strip()
        if not addr or not code:
            self.log("请在『配对』填 IP:端口 和 6 位配对码（手机无线调试里的）。")
            return
        self.log("配对: adb pair %s ..." % addr)
        threading.Thread(target=self._pair_thread, args=(addr, code), daemon=True).start()

    def _pair_thread(self, addr, code):
        ok, out = adb_pair(addr, code)
        self.log("pair 返回: %s" % out.replace("\n", " | "))
        self.log("配对成功！接着点『自动探测并投屏』。" if ok else "配对失败：核对 IP:端口、配对码，弹窗需开着。")

    # ---------- 投屏 ----------
    def launch_with_serial(self):
        s = self.serial.get().strip()
        if not s:
            self.log("请先探测，或填『当前设备』IP:端口。")
            return
        self.launch_scrcpy(s)

    def _scrcpy_args(self, serial):
        if not SCRCPY:
            return None
        args = [SCRCPY, "-s", serial]
        if self.size.get() and self.size.get() != "原生":
            args += ["--max-size", self.size.get()]
        if self.bitrate.get():
            args += ["--video-bit-rate", self.bitrate.get()]
        if self.fps.get() and self.fps.get() != "默认":
            args += ["--max-fps", self.fps.get()]
        if self.screen_off.get():
            args.append("--turn-screen-off")
        if self.stay_awake.get():
            args.append("--stay-awake")
        if not self.audio.get():
            args.append("--no-audio")
        if self.ontop.get():
            args.append("--always-on-top")
        if self.fullscreen.get():
            args.append("--fullscreen")
        return args

    def launch_scrcpy(self, serial):
        if self.proc and self.proc.poll() is None:
            self.log("已在投屏中。")
            return
        args = self._scrcpy_args(serial)
        if not args:
            self.log("未找到 scrcpy，无法投屏。")
            return
        self.log("启动 scrcpy: %s" % " ".join(args[1:]))
        try:
            self.proc = subprocess.Popen(args, stdout=subprocess.PIPE,
                                         stderr=subprocess.STDOUT, text=True, bufsize=1)
            self.btn_stop.configure(state="normal", text="停止投屏")
            threading.Thread(target=self._pump_proc, daemon=True).start()
        except Exception as e:
            self.log("启动 scrcpy 失败: %s" % e)

    def _pump_proc(self):
        p = self.proc
        try:
            for line in p.stdout:
                self.log(line.rstrip())
        except Exception:
            pass
        self.log("scrcpy 已退出。")
        try:
            self.btn_stop.configure(state="disabled")
        except Exception:
            pass

    def on_stop(self):
        if self.busy:
            self.cancel.set()
            self.log("已请求取消探测...")
            return
        if self.proc and self.proc.poll() is None:
            try:
                self.proc.terminate()
            except Exception:
                pass

    # ---------- 配置 ----------
    def _load_settings(self):
        s = load_json(SETTINGS_PATH, {})
        self.settings = s
        self.ip.set(s.get("ip", ""))
        self.pstart.set(str(s.get("portStart", "30000")))
        self.pend.set(str(s.get("portEnd", "61000")))
        if s.get("size"):
            self.size.set(s["size"])
        if s.get("bitrate"):
            self.bitrate.set(s["bitrate"])
        if s.get("fps"):
            self.fps.set(s["fps"])
        self.screen_off.set(s.get("screenOff", True))
        self.stay_awake.set(s.get("stayAwake", True))
        self.audio.set(s.get("audio", True))
        self.ontop.set(s.get("ontop", False))
        self.fullscreen.set(s.get("fullscreen", False))

    def save_settings(self):
        self.settings.update({
            "ip": self.ip.get().strip(),
            "portStart": self.pstart.get().strip(),
            "portEnd": self.pend.get().strip(),
            "size": self.size.get(),
            "bitrate": self.bitrate.get(),
            "fps": self.fps.get(),
            "screenOff": self.screen_off.get(),
            "stayAwake": self.stay_awake.get(),
            "audio": self.audio.get(),
            "ontop": self.ontop.get(),
            "fullscreen": self.fullscreen.get(),
        })
        save_json(SETTINGS_PATH, self.settings)


def main():
    ensure_conf()
    app = App()
    app.mainloop()


if __name__ == "__main__":
    main()
