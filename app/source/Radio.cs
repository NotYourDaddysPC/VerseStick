// Reads the radio as an ordinary USB game controller. It never touches the game.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

static class Native {
  [StructLayout(LayoutKind.Sequential)] public struct IfData { public int size; public Guid g; public int flags; public IntPtr r; }
  [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
  [DllImport("hid.dll")] public static extern bool HidD_SetNumInputBuffers(SafeFileHandle h, int n);
  [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SetupDiGetClassDevsW(ref Guid g, string e, IntPtr w, int f);
  [DllImport("setupapi.dll")] public static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IfData o);
  [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s, ref IfData i, IntPtr b, int n, out int need, IntPtr d);
  [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern SafeFileHandle CreateFileW(string p, uint a, int share, IntPtr sec, int mode, int fl, IntPtr t);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
  [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
  [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, IntPtr[] list);
  [DllImport("user32.dll")] static extern uint MapVirtualKeyExW(uint code, uint type, IntPtr layout);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] char[] text, int size, uint flags, IntPtr layout);
  // AltGr is Ctrl+Alt to Windows. True when it types something with this key (such as @) on one of this PC's keyboards, so it can't be a hotkey.
  public static bool Types(uint key, bool shift, IntPtr[] layouts) {
    if (layouts == null) { layouts = new IntPtr[Math.Max(0, GetKeyboardLayoutList(0, null))]; GetKeyboardLayoutList(layouts.Length, layouts); }
    var down = new byte[256]; down[0x11] = down[0x12] = down[0xA2] = down[0xA5] = 0x80; if (shift) down[0x10] = down[0xA0] = 0x80;
    foreach (IntPtr l in layouts) { var c = new char[8]; int n = ToUnicodeEx(key, MapVirtualKeyExW(key, 0, l), down, c, 8, 4, l); if (n < 0 || n > 0 && c[0] >= ' ') return true; }
    return false;
  }

  public static string FindRadio() {
    Guid g; HidD_GetHidGuid(out g);
    IntPtr set = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x12);   // present device interfaces
    try {
      for (int i = 0; ; i++) {
        var d = new IfData(); d.size = Marshal.SizeOf(d);
        if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) return null;
        int need; SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
        if (need <= 0) continue;
        IntPtr b = Marshal.AllocHGlobal(need);
        try {
          Marshal.WriteInt32(b, IntPtr.Size == 8 ? 8 : 6);
          int n;
          if (SetupDiGetDeviceInterfaceDetailW(set, ref d, b, need, out n, IntPtr.Zero)) {
            string p = Marshal.PtrToStringUni(new IntPtr(b.ToInt64() + 4));
            if (p.IndexOf("vid_1209&pid_4f54", StringComparison.OrdinalIgnoreCase) >= 0) return p;
          }
        } finally { Marshal.FreeHGlobal(b); }
      }
    } finally { SetupDiDestroyDeviceInfoList(set); }
  }
}

// What the radio is doing right now, decoded from its USB reports
class Radio {
  public const int ReportSize = 22;               // id, 8 axes x 2 bytes, 32 buttons, battery
  const int Glow = 300;                           // ms a tile stays lit after a quick tap
  public double[] Axis = { 0, 0, 0, 0, 0, 0, -1, -1 };
  public int Mode = -1, Gear = -1, Battery = -1;  // Mode and Gear: 0 up, 1 middle, 2 down, -1 unknown
  public bool Connected, WrongModel;
  uint buttons;
  readonly long[] lit = new long[33];
  public readonly object Lock = new object();
  static long Now { get { return Environment.TickCount & 0x7fffffffL; } }

  // The radio sends about 1000 reports a second, so one read can hold several
  public void FeedAll(byte[] b, int n) {
    if (n % ReportSize != 0) { Feed(b, n); return; }
    var one = new byte[ReportSize];
    for (int o = 0; o < n; o += ReportSize) { Array.Copy(b, o, one, 0, ReportSize); Feed(one, ReportSize); }
  }
  public bool Feed(byte[] r, int n) {
    lock (Lock) {
      WrongModel = n != ReportSize;
      Connected = true;
      if (WrongModel) return false;
      for (int i = 0; i < 8; i++) {
        double v = ((r[1 + i * 2] | r[2 + i * 2] << 8) - 1024) / 1024.0;
        Axis[i] = Math.Max(-1, Math.Min(1, i == 1 ? -v : v));      // the model sends pitch reversed
      }
      buttons = BitConverter.ToUInt32(r, 17);
      if (!(r[21] == 100 && Battery >= 0 && Battery < 15)) Battery = r[21];   // the radio wrongly sends 100 when almost empty
      long now = Now;
      for (int b = 1; b <= 32; b++) if ((buttons >> (b - 1) & 1) != 0) lit[b] = now;
      if ((buttons >> 25 & 0xd) != 0) Gear = 1;        // camera views 26, 28 and 29 only work with SD in the middle; 27 is just the rest between them
      for (int p = 0; p < 3; p++) {
        // SB only sends a short pulse when it moves. SD holds its button down, or pulses too on an older model
        if ((buttons >> (12 + p) & 1) != 0) Mode = p;
        if ((buttons >> (15 + p) & 1) != 0) Gear = p;
      }
      if ((buttons >> 18 & 0x7f) != 0) Mode = 1;       // power buttons only work with SB in the middle
      return true;
    }
  }
  public void Lost() { lock (Lock) { Connected = false; WrongModel = false; Mode = Gear = Battery = -1; buttons = 0; } }
  public bool Lit(int b) { return (buttons >> (b - 1) & 1) != 0 || lit[b] != 0 && Now - lit[b] < Glow && Now >= lit[b]; }

  public void Start() {
    var t = new Thread(delegate() {
      for (;;) {
        try {
          string p = Native.FindRadio();
          if (p != null) using (var h = Native.CreateFileW(p, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            if (!h.IsInvalid) using (var f = new FileStream(h, FileAccess.Read, 1)) {
              Native.HidD_SetNumInputBuffers(h, 512);
              var b = new byte[64]; int n;
              while ((n = f.Read(b, 0, 64)) > 0) FeedAll(b, n);
            }
        } catch (Exception) { }   // unplugged, PC asleep, read cancelled: always try again
        Lost(); Thread.Sleep(1000);
      }
    });
    t.IsBackground = true; t.Start();
  }
}

