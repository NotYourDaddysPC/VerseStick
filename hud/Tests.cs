using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

// Run with:  "Radio HUD.exe" --test <folder for pictures>
static class Tests {
  static void Is(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); }
  static byte[] Report(double[] ax, params int[] on) {
    var r = new byte[Radio.ReportSize]; uint b = 0;
    for (int i = 0; i < 8; i++) { int v = (int)Math.Round(1024 + (i == 1 ? -ax[i] : ax[i]) * 1024); r[1 + i * 2] = (byte)v; r[2 + i * 2] = (byte)(v >> 8); }
    foreach (int n in on) b |= 1u << (n - 1);
    BitConverter.GetBytes(b).CopyTo(r, 17); r[21] = 78; return r;
  }
  // Follows a stand-in server and logs every change; the window stays off every monitor
  public static int SeatRun(string dir, int port) {
    var log = new StreamWriter(Path.Combine(dir, "seat-result.txt")) { AutoFlush = true };
    File.WriteAllText(Path.Combine(dir, "seat-settings.txt"), "0 1");
    var seat = new Seat(Path.Combine(dir, "seat-pass.txt"), port); seat.Start();
    var w = new Hud(new Radio(), Path.Combine(dir, "seat-settings.txt"), seat); w.SourceInitialized += delegate { w.Left = -9000; w.Top = -9000; };
    string was = ""; int t0 = Environment.TickCount; var t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(50);
    t.Tick += delegate { string s = seat.Now + (w.IsVisible ? " shown" : " hidden"); int ms = Environment.TickCount - t0;
      if (s != was) log.WriteLine((ms / 1000.0).ToString("0.0") + " " + (was = s)); if (ms > 26000) w.Close(); };
    t.Start(); new Application().Run(w); log.WriteLine("END"); log.Close(); return 0;
  }
  public static int Run(string dir) {
    var log = new StreamWriter(Path.Combine(dir, "test-result.txt")) { AutoFlush = true };
    try {
      var rest = new double[] { 0, 0, 0, 0, 0, 0, -1, -1 };
      var r = new Radio(); var v = new Screen320(r); v.Save(Path.Combine(dir, "0-none.png"));
      r.Feed(new byte[20], 18); Is(r.WrongModel, "other model spotted"); v.Save(Path.Combine(dir, "1-wrong.png"));
      r.Feed(Report(rest), 22); Is(!r.WrongModel && r.Mode == -1 && r.Gear == -1 && r.Battery == 78, "rest");
      for (int b = 1; b <= 25; b++) Is(!r.Lit(b), "nothing lit at rest");
      foreach (int m in new[] { 1, 2, 0 }) { r.Feed(Report(rest, 13 + m), 22); Is(r.Mode == m, "SB"); r.Feed(Report(rest), 22); Is(r.Mode == m, "SB kept after its pulse"); }
      foreach (int g in new[] { 2, 0 }) { r.Feed(Report(rest, 16 + g), 22); r.Feed(Report(rest), 22); Is(r.Gear == g, "SD"); }
      Thread.Sleep(350);
      for (int b = 1; b <= 25; b++) if (b < 13 || b > 18) {
        r.Feed(Report(rest, b), 22); for (int o = 1; o <= 25; o++) Is(r.Lit(o) == (o == b), "button " + b);
        r.Feed(Report(rest), 22); Is(r.Lit(b), "glow"); Thread.Sleep(330); Is(!r.Lit(b), "glow ends"); }
      for (int i = 0; i < 8; i++) foreach (double x in new[] { -1, -.5, 0, .5, 1 }) {
        var a = (double[])rest.Clone(); a[i] = x; r.Feed(Report(a), 22); for (int j = 0; j < 8; j++) Is(Math.Abs(r.Axis[j] - a[j]) < .001, "axis " + i); }
      r.Feed(Report(rest, 13), 22);   // SB up
      r.Feed(Report(new[] { .3, -.4, .7, .3, .4, -.3, .3, -.3 }, 3, 2), 22); v.Save(Path.Combine(dir, "2-flight.png"));
      Thread.Sleep(350);
      r.Feed(Report(new[] { .2, .1, .24, .1, 0, 0, .3, -.3 }, 14), 22); r.Feed(Report(new[] { .2, .1, .24, .1, 0, 0, .3, -.3 }, 20), 22); v.Save(Path.Combine(dir, "3-power.png"));
      v.Notice = "Ctrl+Alt+H is taken, use Ctrl+Alt+J"; v.NoticeFrames = 5; v.Save(Path.Combine(dir, "4-notice.png")); v.NoticeFrames = 0;
      var two = new byte[64]; Report(rest, 5).CopyTo(two, 0); Report(rest, 13).CopyTo(two, 22);
      r.FeedAll(two, 44); Is(!r.WrongModel && r.Lit(5) && r.Mode == 0, "two reports in one read");
      r.FeedAll(two, 20); Is(r.WrongModel, "other model still spotted");
      r.Feed(Report(rest, 24), 22); Is(r.Mode == 1, "power button means SB is in the middle");
      var low = Report(rest); low[21] = 4; r.Feed(low, 22); r.Feed(low, 22); low[21] = 100; r.Feed(low, 22); Is(r.Battery == 4, "empty battery is not shown as full");
      low[21] = 60; r.Feed(low, 22); low[21] = 100; r.Feed(low, 22); Is(r.Battery == 100, "full battery");
      foreach (double x in new[] { -1.0, 1.0 }) { r.Feed(Report(new[] { x, x, x, x, x, x, x, x }, 15), 22); v.Save(Path.Combine(dir, x < 0 ? "5-min.png" : "6-max.png")); }
      r.Lost(); Is(!r.Connected && r.Mode == -1, "unplugged");
      log.WriteLine("LOGIC PASS");

      // The real radio, if it is connected
      var live = new Radio(); live.Start(); Thread.Sleep(2500);
      lock (live.Lock) log.WriteLine("LIVE connected=" + live.Connected + " wrongModel=" + live.WrongModel + " battery=" + live.Battery + " mode=" + live.Mode + " axes=" + string.Join(" ", Array.ConvertAll(live.Axis, delegate(double x) { return x.ToString("0.00"); })));

      // The real window, kept off every monitor
      File.WriteAllText(Path.Combine(dir, "test-settings.txt"), "0 1");
      log.WriteLine("HEIGHT " + new Hud(live, Path.Combine(dir, "test-settings.txt"), new Seat("", 1)).Check());
      var w = new Hud(live, Path.Combine(dir, "test-settings.txt"), new Seat("", 1)); w.Left = -9000; w.SourceInitialized += delegate { w.Left = -9000; w.Top = -9000; };
      var cpu = System.Diagnostics.Process.GetCurrentProcess(); TimeSpan c0 = TimeSpan.Zero;
      var t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(5); int step = 0;
      t.Tick += delegate {
        if (step++ == 0) { cpu.Refresh(); c0 = cpu.TotalProcessorTime; return; }
        cpu.Refresh(); int ex = Native.GetWindowLong(new WindowInteropHelper(w).Handle, -20);
        log.WriteLine("WINDOW clickThrough=" + ((ex & 0x20) != 0) + " noFocus=" + ((ex & 0x08000000) != 0) + " topmost=" + ((ex & 8) != 0) + " layered=" + ((ex & 0x80000) != 0) + " active=" + w.IsActive
          + " left=" + w.Left + " keyNotice=[" + w.Notice + "] cpuOfOneCore=" + ((cpu.TotalProcessorTime - c0).TotalSeconds / 5 * 100).ToString("0.0") + "% ram=" + cpu.WorkingSet64 / 1048576 + "MB");
        w.Close(); };
      t.Start(); new Application().Run(w);
      log.WriteLine("ALL DONE"); return 0;
    } catch (Exception e) { log.WriteLine(e.ToString()); return 1; } finally { log.Close(); }
  }
}
