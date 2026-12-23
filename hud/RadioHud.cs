// Radio HUD: a see-through, click-through window that mirrors the TX15 "Star Citizen" screen.
// It only reads the radio as an ordinary USB game controller. It never touches the game.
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
      for (int p = 0; p < 3; p++) {
        // SB and SD only send a short pulse when they move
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

// Draws the screen in the radio's own 480 x 320 units
class Screen320 : FrameworkElement {
  readonly Radio radio;
  public double Zoom = 1;
  public Screen320(Radio r) { radio = r; IsHitTestVisible = false; }

  static Brush C(byte r, byte g, byte b, byte a = 255) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
  static readonly Brush Back = C(18, 21, 28, 150), Card = C(29, 34, 44, 205), Well = C(14, 17, 23, 190), Track = C(62, 70, 87),
    White = C(226, 231, 239), Soft = C(160, 170, 188), Dark = C(12, 18, 28), Blue = C(64, 176, 240), Amber = C(232, 188, 110),
    Violet = C(172, 148, 250), Coral = C(240, 132, 122), Green = C(126, 200, 160);
  static readonly Typeface Face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

  class Tile { public string Tag, Name; public int Button; public Brush Tint; public Tile(string t, string n, int b, Brush c) { Tag = t; Name = n; Button = b; Tint = c; } }
  // Button numbers are the ones the game sees. Edit the words here if you change a binding.
  static readonly Tile[] Actions = {
    new Tile("SE", "Boost", 2, Coral), new Tile("SF", "Fire / QT", 1, null), new Tile("R up", "Decoy", 9, null),
    new Tile("R down", "Noise", 10, null), new Tile("R left", "Target", 11, null), new Tile("R right", "Hostile", 12, null) };
  static readonly Tile[] Buttons = {
    new Tile("1", "Brake", 3, C(244, 104, 100)), new Tile("2", "Decouple", 4, C(244, 160, 84)), new Tile("3", "Missile", 5, C(240, 120, 190)),
    new Tile("4", "Mode", 6, C(104, 160, 255)), new Tile("5", "ATC", 7, C(72, 204, 204)), new Tile("6", "Ready", 8, C(112, 212, 124)) };
  static readonly Tile[] Power = {
    new Tile("1 Weapons", "Less", 19, Coral), new Tile("2 Weapons", "More", 20, Coral), new Tile("3 Engines", "Less", 21, Green),
    new Tile("4 Engines", "More", 22, Green), new Tile("5 Shields", "Less", 23, Blue), new Tile("6 Shields", "More", 24, Blue) };
  static readonly Tile Reset = new Tile("R right", "Reset", 25, Amber);

  static readonly Pen Edge = MakeEdge();
  static Pen MakeEdge() { var p = new Pen(C(232, 188, 110, 170), 1.5); p.Freeze(); return p; }

  public string Notice = ""; public int NoticeFrames;
  readonly Dictionary<Tuple<string, Brush, double, double>, FormattedText> texts = new Dictionary<Tuple<string, Brush, double, double>, FormattedText>();
  DrawingContext d;
  void Rect(double x, double y, double w, double h, Brush b, double r = 0) { if (w > 0 && h > 0) d.DrawRoundedRectangle(b, null, new Rect(x, y, w, h), r, r); }
  void Line(double x1, double y1, double x2, double y2, Brush b, double t) {
    d.DrawLine(new Pen(b, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(x1, y1), new Point(x2, y2)); }
  void Dot(double x, double y, double r, Brush b) { d.DrawEllipse(b, null, new Point(x, y), r, r); }
#pragma warning disable 618
  void Text(double x, double y, double w, double h, string s, Brush b, double size, int align = 0) {   // -1 left, 0 center, 1 right
    FormattedText t; var key = Tuple.Create(s, b, size, w);
    if (!texts.TryGetValue(key, out t)) {
      do { t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, b); size -= 0.5; } while (t.Width > w && size > 6);
      texts[key] = t;
    }
    d.DrawText(t, new Point(align < 0 ? x : align > 0 ? x + w - t.Width : x + (w - t.Width) / 2, y + (h - t.Height) / 2));
  }
#pragma warning restore 618
  void Switch(double x, double w, string tag, string[] names, Brush[] tints, int p) {
    Rect(x, 6, w, 54, Card, 8);
    Text(x + 10, 9, w - 30, 18, tag, Soft, 13, -1);
    Text(x + 10, 27, w - 30, 30, p < 0 ? "Flip once" : names[p], p < 0 ? Soft : tints[p], p < 0 ? 16 : 23, -1);
    for (int i = 0; i < 3; i++) Rect(x + w - 12, 14 + i * 13, 4, 11, i == p ? tints[i] : Track, 1);
  }
  void DrawTile(double x, double y, double w, Tile t, Brush accent, bool strip) {
    bool on = radio.Lit(t.Button);
    Rect(x, y, w, 49, on ? t.Tint ?? accent : Card, 6);
    if (t.Button >= 19 && !on) d.DrawRoundedRectangle(null, Edge, new Rect(x + .75, y + .75, w - 1.5, 47.5), 5.25, 5.25);   // power tiles stand out
    if (strip && !on) Rect(x + 10, y + 43, w - 20, 3, t.Tint, 1);
    Text(x + 3, y + 3, w - 6, 18, t.Tag, on ? Dark : Soft, 13);
    Text(x + 1, y + 20, w - 2, 22, t.Name, on ? Dark : White, 16);
  }
  void Slim(double x, double y, double w, double h, double v, Brush b) {
    Rect(x, y, w, h, Track, 2);
    if (h > w) { double m = y + h / 2, l = Math.Abs(v) * h / 2; Rect(x, v > 0 ? m - l : m, w, l, b); Rect(x - 3, m, w + 6, 1, Soft); }
    else { double m = x + w / 2, l = Math.Abs(v) * w / 2; Rect(v < 0 ? m - l : m, y, l, h, b); Rect(m, y - 3, 1, h + 6, Soft); }
  }

  protected override void OnRender(DrawingContext dc) { lock (radio.Lock) {
    d = dc; dc.PushTransform(new ScaleTransform(Zoom, Zoom)); Draw();
    if (NoticeFrames > 0) { NoticeFrames--; Rect(0, 280, 480, 40, Dark, 10); Text(10, 280, 460, 40, Notice, Amber, 15); }
    dc.Pop(); } }
  void Draw() {
    Rect(0, 0, 480, 320, Back, 10);
    if (!radio.Connected || radio.WrongModel) {
      Rect(6, 6, 468, 308, Card, 8);
      Text(20, 110, 440, 40, radio.Connected ? "Select the Star Citizen model" : "Radio not found", White, 26);
      Text(20, 160, 440, 30, radio.Connected ? "The radio is connected with a different model" : "Connect it by USB and choose USB Joystick", Soft, 16);
      return;
    }
    double[] a = radio.Axis;
    bool powering = radio.Mode == 1;
    Brush accent = radio.Mode == 2 ? Violet : Blue;
    Switch(6, 152, "SB  Mode", new[] { "SCM", "Power", "NAV" }, new[] { Blue, Amber, Violet }, radio.Mode);
    Switch(164, 152, "SD  Gear", new[] { "Up", "-", "Down" }, new[] { White, Soft, Blue }, radio.Gear);
    Rect(322, 6, 152, 54, Card, 8);
    Text(332, 9, 130, 18, "Radio battery", Soft, 13, -1);
    Brush bat = radio.Battery < 20 ? Coral : radio.Battery < 40 ? Amber : Green;
    Text(332, 27, 60, 30, radio.Battery + "%", bat, 23, -1);
    Rect(398, 38, 66, 9, Track, 3); Rect(398, 38, 66 * radio.Battery / 100.0, 9, bat, 3);

    // Move
    Rect(6, 66, 164, 138, Card, 8);
    Text(16, 69, 60, 18, "Move", Soft, 13, -1); Text(90, 69, 70, 18, "Up / down", Soft, 13, 1);
    Rect(18, 92, 104, 104, Well, 8); Rect(70, 98, 1, 92, Track); Rect(24, 144, 92, 1, Track);
    double dx = a[3] * 43, dy = a[2] * 43;
    if (Math.Abs(dx) + Math.Abs(dy) > .3) Line(70, 144, 70 + dx, 144 - dy, accent, 2);
    Dot(70 + dx, 144 - dy, 7, accent);
    Slim(144, 92, 10, 104, a[4], accent);

    // Turn
    Rect(176, 66, 164, 138, Card, 8);
    Text(186, 69, 100, 18, "Turn", Soft, 13, -1);
    Dot(258, 132, 46, Track); Dot(258, 132, 44, C(14, 17, 23));
    Rect(216, 131.5, 8, 1, Soft); Rect(292, 131.5, 8, 1, Soft); Rect(257.5, 90, 1, 6, Soft);
    double ang = a[0] * Math.PI / 3, wy = 132 - a[1] * 30, reach = Math.Sqrt(41 * 41 - (wy - 132) * (wy - 132)) * .86;
    double c = Math.Cos(ang), s = Math.Sin(ang);
    d.PushClip(new EllipseGeometry(new Point(258, 132), 43, 43));
    Line(258 - c * reach, wy - s * reach, 258 - c * 9, wy - s * 9, Amber, 3); Line(258 + c * 9, wy + s * 9, 258 + c * reach, wy + s * reach, Amber, 3);
    Dot(258, wy, 4, Amber); d.Pop();
    Text(186, 184, 26, 16, "Yaw", Soft, 13, -1); Slim(218, 189, 110, 7, a[5], Amber);

    // Thrust and knobs
    Rect(346, 66, 128, 138, Card, 8);
    int n = (int)Math.Floor(Math.Abs(a[2]) * 100 + .5);
    Brush tc = n == 0 ? Soft : a[2] > 0 ? Green : Coral;
    Text(356, 69, 108, 18, n == 0 ? "Thrust idle" : a[2] > 0 ? "Forward" : "Reverse", tc, 13, -1);
    Text(354, 88, 112, 52, n + "%", tc, 40);
    for (int i = 0; i < 2; i++) {
      Text(356, 157 + i * 20, 20, 16, "S" + (i + 1), Soft, 13, -1);
      Rect(380, 162 + i * 20, 84, 7, Track, 2); Rect(380, 162 + i * 20, 84 * (a[6 + i] + 1) / 2, 7, accent, 2);
    }
    for (int i = 0; i < 6; i++) {
      DrawTile(6 + i * 79, 210, 73, powering && i == 5 ? Reset : Actions[i], accent, false);
      DrawTile(6 + i * 79, 265, 73, powering ? Power[i] : Buttons[i], accent, true);
    }
  }
  public void Save(string path) {
    int w = (int)(480 * Zoom), h = (int)(320 * Zoom);
    Measure(new Size(w, h)); Arrange(new Rect(0, 0, w, h)); InvalidateVisual(); UpdateLayout();
    var v = new DrawingVisual(); using (var x = v.RenderOpen()) OnRender(x);
    var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(v);
    var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(bmp)); using (var f = File.Create(path)) e.Save(f);
  }
}

class Hud : Window {
  static readonly double[] Zooms = { .75, 1, 1.25, 1.5 };
  // Shows the HUD only in the pilot seat, once a passphrase has been set up
  readonly Seat seat; Seat.State last = (Seat.State)(-1); bool? byHand; readonly int began = Environment.TickCount;
  readonly Screen320 view; readonly string file; int corner = 0, size = 1, lift = 80, slide = 0; IntPtr hwnd;   // lift and slide: how far up and right of its corner it sits
  public string Notice { get { return view.Notice; } }
  public Hud(Radio r, string settings, Seat seat) {
    file = settings; this.seat = seat;
    try { var p = File.ReadAllText(file).Split(' '); corner = Math.Max(0, int.Parse(p[0])); size = Math.Max(0, Math.Min(3, int.Parse(p[1]))); if (p.Length > 2) lift = int.Parse(p[2]); if (p.Length > 3) slide = int.Parse(p[3]); }
    catch (Exception e) { if (!(e is IOException || e is FormatException || e is IndexOutOfRangeException || e is OverflowException)) throw; }
    Title = "Radio HUD"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; Topmost = true;
    ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Focusable = false;
    Content = view = new Screen320(r);
    Place();
    SourceInitialized += delegate {
      hwnd = new WindowInteropHelper(this).Handle;
      Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x20 | 0x80 | 0x08000000);  // click-through, no Alt+Tab, never focused
      uint[] keys = { 'H', 'P', 'S', 'Q', 0x26, 0x28, 0x25, 0x27 }, spare = { 'J', 'X', 'Z', 'K', 0x21, 0x22, 0x24, 0x23 };   // hide, position, size, quit, up, down, left, right
      string[] kn = { "H", "P", "S", "Q", "Up", "Down", "Left", "Right" }, sn = { "J", "X", "Z", "K", "PageUp", "PageDown", "Home", "End" }; string note = "";
      for (int i = 0; i < 8; i++) if (!Native.RegisterHotKey(hwnd, i + 1, 0x4003, keys[i])) {
        bool ok = Native.RegisterHotKey(hwnd, i + 1, 0x4003, spare[i]);
        note += "Ctrl+Alt+" + kn[i] + (ok ? " is taken, use Ctrl+Alt+" + sn[i] : " is taken") + "  ";
      }
      if (note != "") { view.Notice = note.Trim(); view.NoticeFrames = 450; }
      HwndSource.FromHwnd(hwnd).AddHook(Hook);
      Place();
    };
    var draw = new DispatcherTimer(DispatcherPriority.Render); draw.Interval = TimeSpan.FromMilliseconds(33);
    draw.Tick += delegate { if (IsVisible) view.InvalidateVisual(); }; draw.Start();
    var follow = new DispatcherTimer(); follow.Interval = TimeSpan.FromMilliseconds(200); follow.Tick += delegate { Follow(); }; follow.Start();
    var top = new DispatcherTimer(); top.Interval = TimeSpan.FromSeconds(2);
    top.Tick += delegate { if (IsVisible) Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); }; top.Start();
  }
  // Free of the window so it can be tested: should the HUD be up right now?
  public static bool Want(Seat.State s, bool? byHand, bool starting) {
    if (byHand.HasValue) return byHand.Value;
    return starting || s == Seat.State.Pilot || s == Seat.State.NoPassphrase || s == Seat.State.Refused;
  }
  void Follow() {
    var s = seat.Now;
    if (s != last) {
      bool was = last == Seat.State.Pilot, now = s == Seat.State.Pilot;
      if (was != now) byHand = null;                       // sitting down or getting up puts it back on automatic
      last = s;
      string n = s == Seat.State.Refused ? "Star Citizen refused the passphrase. Check passphrase.txt" : s == Seat.State.NoService ? "Waiting for Star Citizen's Game Telemetry"
        : s == Seat.State.Waiting || s == Seat.State.OnFoot ? "Connected. Hidden until you take the pilot seat" : "";
      if (n != "") { view.Notice = n; view.NoticeFrames = 240; } else if (now) view.NoticeFrames = 0;
    }
    bool want = Want(s, byHand, Environment.TickCount - began < 8000);
    if (want && !IsVisible) Show(); else if (!want && IsVisible) Hide();
  }
  void Place() {
    var all = new List<System.Windows.Forms.Screen>(System.Windows.Forms.Screen.AllScreens);
    all.Sort(delegate(System.Windows.Forms.Screen a, System.Windows.Forms.Screen b) { return b.Primary.CompareTo(a.Primary); });
    corner %= all.Count * 4;
    var s = all[corner / 4].Bounds; int c = corner % 4;     // bottom right, bottom left, top left, top right
    double k = System.Drawing.Graphics.FromHwnd(IntPtr.Zero).DpiX / 96.0;
    view.Zoom = Zooms[size]; Width = 480 * view.Zoom; Height = 320 * view.Zoom;
    double lo = s.Left / k, hi = s.Right / k - Width, side = c == 1 || c == 2 ? lo + 24 : hi - 24;
    slide = (int)Math.Max(lo - side, Math.Min(hi - side, slide));
    Left = side + slide;
    double min = s.Top / k, max = s.Bottom / k - Height, home = c >= 2 ? min + 24 : max - 24;
    lift = (int)Math.Max(home - max, Math.Min(home - min, lift));      // never off the screen
    Top = home - lift;
    view.InvalidateVisual();
  }
  IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) {
    if (msg != 0x312) return IntPtr.Zero;
    done = true;
    switch (w.ToInt32()) {
      case 1: byHand = !IsVisible; Follow(); break;
      case 2: corner++; lift = slide = 0; Place(); Remember(); break;
      case 3: size = (size + 1) % Zooms.Length; Place(); Remember(); break;
      case 4: Close(); break;
      case 5: lift += 20; Place(); Remember(); break;
      case 6: lift -= 20; Place(); Remember(); break;
      case 7: slide -= 20; Place(); Remember(); break;
      case 8: slide += 20; Place(); Remember(); break;
    }
    return IntPtr.Zero;
  }
  public string Check() {   // used by the self-test: where the height keys put the window
    corner = 0; size = 1; lift = 80; Place(); double a = Top; bool z = false;
    Hook(IntPtr.Zero, 0x312, new IntPtr(5), IntPtr.Zero, ref z); double up = a - Top;
    Hook(IntPtr.Zero, 0x312, new IntPtr(6), IntPtr.Zero, ref z); bool back = Top == a;
    for (int i = 0; i < 200; i++) Hook(IntPtr.Zero, 0x312, new IntPtr(5), IntPtr.Zero, ref z); double top = Top;
    for (int i = 0; i < 200; i++) Hook(IntPtr.Zero, 0x312, new IntPtr(6), IntPtr.Zero, ref z); double low = Top + Height;
    lift = 80; Place(); double l = Left;
    Hook(IntPtr.Zero, 0x312, new IntPtr(7), IntPtr.Zero, ref z); double left = l - Left;
    Hook(IntPtr.Zero, 0x312, new IntPtr(8), IntPtr.Zero, ref z); back = back && Left == l;
    return "left=" + left + " start=" + a + " up=" + up + " back=" + back + " highest=" + top + " lowestEdge=" + low + " saved=" + File.ReadAllText(file);
  }
  void Remember() { try { File.WriteAllText(file, corner + " " + size + " " + lift + " " + slide); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}

static class Program {
  [STAThread] static int Main(string[] args) {
    if (args.Length > 2 && args[0] == "--seat") return Tests.SeatRun(args[1], int.Parse(args[2]));
    if (args.Length > 0 && args[0] == "--test") return Tests.Run(args[1]);
    bool first; using (new Mutex(true, "TX15RadioHud", out first)) {
      if (!first) return 0;
      var r = new Radio(); r.Start();
      string here = AppDomain.CurrentDomain.BaseDirectory;
      var seat = new Seat(Path.Combine(here, "passphrase.txt"), 2942); seat.Start();
      var w = new Hud(r, Path.Combine(here, "hud-settings.txt"), seat);
      new Application().Run(w);
    }
    return 0;
  }
}
