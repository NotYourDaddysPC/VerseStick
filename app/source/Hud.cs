using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// What the screen should show at this moment
class Pose {
  public double[] Axis = { .3, -.03, .7, .28, .4, -.3, .32, -.3 };
  public int Mode, Gear, Battery = 78; public Func<Tile, bool> Lit = delegate { return false; };
}

// Draws the Star Citizen screen in the radio's own 480-wide units, either as the HUD or as the radio shows it
class Art {
  public class Hit { public string Id; public Rect Box; }
  static readonly Typeface Face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
  static readonly Dictionary<int, Brush> brushes = new Dictionary<int, Brush>();
  static readonly Dictionary<Tuple<string, Brush, double, double>, FormattedText> texts = new Dictionary<Tuple<string, Brush, double, double>, FormattedText>();
  static readonly string[] None = new string[0];
  public static Brush C(int r, int g, int b, int a = 255) {
    int k = a << 24 | r << 16 | g << 8 | b; Brush x;
    if (!brushes.TryGetValue(k, out x)) { x = new SolidColorBrush(Color.FromArgb((byte)a, (byte)r, (byte)g, (byte)b)); x.Freeze(); brushes[k] = x; } return x;
  }
  public static Brush Named(string n) { var c = Palette.Screen[n]; return C(c[0], c[1], c[2]); }

  DrawingContext d; Layout L; bool radio; Brush Back, Card, Well, Track, Soft;
  static readonly Brush White = C(226, 231, 239), Dark = C(12, 18, 28), Amber = C(232, 188, 110), Coral = C(240, 132, 122), Green = C(126, 200, 160);
  public List<Hit> Hits; public string Selected, Hover;

  void Rect(double x, double y, double w, double h, Brush b, double r = 0) { if (w > 0 && h > 0) d.DrawRoundedRectangle(b, null, new Rect(x, y, w, h), r, r); }
  void Line(double x1, double y1, double x2, double y2, Brush b, double t) { d.DrawLine(new Pen(b, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(x1, y1), new Point(x2, y2)); }
  void Dot(double x, double y, double r, Brush b) { d.DrawEllipse(b, null, new Point(x, y), r, r); }
#pragma warning disable 618
  public static double WidthOf(string s, double size) { return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, White).WidthIncludingTrailingWhitespace; }
  void Text(double x, double y, double w, double h, string s, Brush b, double size, int align = 0) {   // -1 left, 0 center, 1 right
    FormattedText t; var key = Tuple.Create(s, b, size, w); if (texts.Count > 800) texts.Clear();
    if (!texts.TryGetValue(key, out t)) {
      do { t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, b); size -= 0.5; } while (t.Width > w && size > 6);
      texts[key] = t;
    }
    d.DrawText(t, new Point(align < 0 ? x : align > 0 ? x + w - t.Width : x + (w - t.Width) / 2, y + (h - t.Height) / 2));
  }
#pragma warning restore 618
  void Area(string id, double x, double y, double w, double h) {
    if (Hits == null) return;
    var r = new Rect(x, y, w, h); Hits.Add(new Hit { Id = id, Box = r });
    if (id == Selected || id == Hover) { r.Inflate(-1.25, -1.25); d.DrawRoundedRectangle(null, new Pen(id == Selected ? Brushes.White : C(255, 255, 255, 120), id == Selected ? 2.5 : 1.5), r, 6, 6); }
  }
  void Switch(double x, double y, double w, double h, SwitchInfo s, int p) {
    Rect(x, y, w, h, Card, 8);
    Text(x + 10, y + 3, w - 30, 18, s.Tag, Soft, 13, -1);
    Text(x + 10, y + 21, w - (radio ? 26 : 30), h - 24, p < 0 ? "Flip once" : s.Pos[p], p < 0 ? Soft : Named(s.Color[p]), p < 0 ? 16 : 23, -1);
    double seg = Math.Floor((h - 20) / 3);
    for (int i = 0; i < 3; i++) Rect(x + w - 12, y + 8 + i * (seg + 2), 4, seg, i == p ? Named(s.Color[i]) : Track, 1);
    Area(s.Id, x, y, w, h);
  }
  static readonly Pen Edge = MakeEdge();
  static Pen MakeEdge() { var p = new Pen(C(232, 188, 110, 170), 1.5); p.Freeze(); return p; }
  void DrawTile(double x, double y, double h, Tile t, bool on, Brush accent, bool strip) {
    const double w = 73; Brush tint = t.Color == "" ? accent : Named(t.Color); double more = h - 49;
    Rect(x, y, w, h, on ? tint : Card, 6);
    if (!radio && t.Button >= 19 && !on) d.DrawRoundedRectangle(null, Edge, new Rect(x + .75, y + .75, w - 1.5, h - 1.5), 5.25, 5.25);   // power and view tiles stand out
    if (strip && !on) Rect(x + 10, y + h - 6, w - 20, 3, tint, 1);
    Text(x + 3, y + 3 + more / 4, w - 6, 18, t.Tag, on ? Dark : Soft, 13);
    Text(x + 1, y + 20 + more / 2, w - 2, 22, t.Name, on ? Dark : White, 16);
    Area(t.Id, x, y, w, h);
  }
  void Slim(double x, double y, double w, double h, double v, Brush b) {
    Rect(x, y, w, h, Track, 2);
    if (h > w) { double m = y + h / 2, l = Math.Abs(v) * h / 2; Rect(x, v > 0 ? m - l : m, w, l, b); Rect(x - 3, m, w + 6, 1, Soft); }
    else { double m = x + w / 2, l = Math.Abs(v) * w / 2; Rect(v < 0 ? m - l : m, y, l, h, b); Rect(m, y - 3, 1, h + 6, Soft); }
  }
  static int Solid(double percent, int extra) { return Math.Max(0, Math.Min(255, (int)Math.Round(percent * 2.55) + extra)); }
  void Begin(DrawingContext dc, bool asRadio, double solid) {
    d = dc; radio = asRadio; if (Hits != null) Hits.Clear();
    int back = radio ? 255 : Solid(solid, 0), card = radio ? 255 : Solid(solid, 55);
    Back = C(18, 21, 28, back); Card = C(29, 34, 44, card); Well = radio ? Back : C(14, 17, 23, Solid(solid, 40));
    Track = radio ? C(48, 55, 69) : C(62, 70, 87); Soft = radio ? C(142, 152, 170) : C(160, 170, 188);
  }
  public static double HudHeight(Layout l) { double h = 6; double[] row = { 54, 138, 49, 49 }; for (int i = 0; i < 4; i++) if (l.Show[i]) h += row[i] + 6; return h; }
  public void Message(DrawingContext dc, double solid, string a, string b) {
    Begin(dc, false, solid); Rect(0, 0, 480, 320, Back, 10); Rect(6, 6, 468, 308, Card, 8);
    Text(20, 110, 440, 40, a, White, 26); Text(20, 160, 440, 30, b, Soft, 16);
  }
  public void Note(DrawingContext dc, double height, string s) { d = dc; Rect(0, height - 40, 480, 40, Dark, 10); Text(10, height - 40, 460, 40, s, Amber, 15); }
  public void Draw(DrawingContext dc, Layout layout, Pose p, bool asRadio, double solid) {
    Begin(dc, asRadio, solid); L = layout;
    double[] a = p.Axis, row = { 54, 138, 49, 49 }; bool powering = p.Mode == 1, views = p.Gear == 1; var sb = L.Switches[1];
    Brush accent = Named(sb.Color[p.Mode == 2 ? 2 : 0]);
    if (radio) {      // like main.lua: the sticks take the space that is left, or the other rows grow
      double free = 314, used = 0; for (int i = 0; i < 4; i++) if (L.Show[i]) { free -= 6; if (i != 1) used += row[i]; }
      if (L.Show[1]) row[1] = free - used; else for (int i = 0; i < 4; i++) row[i] = Math.Floor(row[i] * free / used);
    }
    Rect(0, 0, 480, radio ? 320 : HudHeight(L), Back, radio ? 0 : 10);
    double y = 6;
    if (L.Show[0]) {
      if (radio) for (int i = 0; i < 4; i++) Switch(6 + i * 118, y, 112, row[0], L.Switches[i], i == 1 ? p.Mode : i == 3 ? p.Gear : 0);
      else {
        Switch(6, y, 152, row[0], sb, p.Mode); Switch(164, y, 152, row[0], L.Switches[3], p.Gear);
        Rect(322, y, 152, 54, Card, 8); Text(332, y + 3, 130, 18, "Radio battery", Soft, 13, -1);
        Brush bat = p.Battery < 20 ? Coral : p.Battery < 40 ? Amber : Green;
        Text(332, y + 21, 60, 30, p.Battery + "%", bat, 23, -1); Rect(398, y + 32, 66, 9, Track, 3); Rect(398, y + 32, 66 * p.Battery / 100.0, 9, bat, 3);
      }
      y += row[0] + 6;
    }
    if (L.Show[1]) { Sticks(a, y, row[1], accent); y += row[1] + 6; }
    for (int i = 0; i < 6; i++) {
      double x = 6 + i * 79, ty = y;
      if (L.Show[2]) { var t = powering && i == 5 ? L.Reset : L.Act[i]; DrawTile(x, ty, row[2], t, p.Lit(t), accent, false); ty += row[2] + 6; }
      if (L.Show[3]) { var t = views && i < 3 ? L.View[i] : powering ? L.Pow[i] : L.But[i]; DrawTile(x, ty, row[3], t, p.Lit(t), accent, true); }
    }
  }
  void Sticks(double[] a, double y, double h, Brush accent) {
    // Move
    Rect(6, y, 164, h, Card, 8);
    Text(16, y + 3, 60, 18, "Move", Soft, 13, -1); Text(90, y + 3, 70, 18, "Up / down", Soft, 13, 1);
    double pad = Math.Min(h - 34, 112), py = y + 26 + Math.Floor((h - 34 - pad) / 2), cx = 18 + pad / 2, cy = py + pad / 2, travel = pad / 2 - 9;
    Rect(18, py, pad, pad, Well, 8); Rect(cx, py + 6, 1, pad - 12, Track); Rect(24, cy, pad - 12, 1, Track);
    double dx = a[3] * travel, dy = a[2] * travel;
    if (Math.Abs(dx) + Math.Abs(dy) > .3) Line(cx, cy, cx + dx, cy - dy, accent, 2);
    Dot(cx + dx, cy - dy, 7, accent); Slim(144, py, 10, pad, a[4], accent);

    // Turn
    Rect(176, y, 164, h, Card, 8); Text(186, y + 3, 100, 18, "Turn", Soft, 13, -1);
    double r = Math.Min(h - 46, 140) / 2; cx = 258; cy = y + 20 + r + (h - 46 - 2 * r) / 2;
    Dot(cx, cy, r, Track); Dot(cx, cy, r - 2, C(14, 17, 23));
    Rect(cx - r + 4, cy - .5, 8, 1, Soft); Rect(cx + r - 12, cy - .5, 8, 1, Soft); Rect(cx - .5, cy - r + 4, 1, 6, Soft);
    double ang = a[0] * Math.PI / 3, wy = cy - a[1] * (r - 16), reach = Math.Sqrt((r - 5) * (r - 5) - (wy - cy) * (wy - cy)) * .86, c = Math.Cos(ang), s = Math.Sin(ang);
    d.PushClip(new EllipseGeometry(new Point(cx, cy), r - 3, r - 3));
    Line(cx - c * reach, wy - s * reach, cx - c * 9, wy - s * 9, Amber, 3); Line(cx + c * 9, wy + s * 9, cx + c * reach, wy + s * reach, Amber, 3);
    Dot(cx, wy, 4, Amber); d.Pop();
    Text(186, y + h - 20, 26, 16, "Yaw", Soft, 13, -1); Slim(218, y + h - 15, 110, 7, a[5], Amber);

    // Thrust and knobs
    Rect(346, y, 128, h, Card, 8);
    int n = (int)Math.Floor(Math.Abs(a[2]) * 100 + .5); Brush tc = n == 0 ? Soft : a[2] > 0 ? Green : Coral;
    Text(356, y + 3, 108, 18, n == 0 ? "Thrust idle" : a[2] > 0 ? "Forward" : "Reverse", tc, 13, -1);
    Text(354, y + 22 + (h - 138) / 4, 112, 52, n + "%", tc, 40);
    for (int i = 0; i < 2; i++) {
      Text(356, y + h - 47 + i * 20, 20, 16, "S" + (i + 1), Soft, 13, -1);
      Rect(380, y + h - 42 + i * 20, 84, 7, Track, 2); Rect(380, y + h - 42 + i * 20, 84 * (a[6 + i] + 1) / 2, 7, accent, 2);
    }
  }
}

// The HUD picture, live from the radio
class HudView : FrameworkElement {
  readonly Radio radio; readonly Art art = new Art();
  public double Zoom = 1, Solid = 59; public Layout Shown; public Pose Sample;   // Sample: a still picture for the settings page
  public string Notice = ""; public int NoticeFrames; public bool Storage;
  public HudView(Radio r, Layout l) { radio = r; Shown = l; IsHitTestVisible = false; }
  public bool Working { get { return Sample != null || radio.Connected && !radio.WrongModel; } }
  public double Tall { get { return Working ? Art.HudHeight(Shown) : 320; } }
  protected override void OnRender(DrawingContext dc) {
    lock (radio.Lock) {
      dc.PushTransform(new ScaleTransform(Zoom, Zoom)); double tall = Tall;
      if (Sample != null) art.Draw(dc, Shown, Sample, false, Solid);
      else if (radio.Connected && radio.WrongModel) art.Message(dc, Solid, "Select the Star Citizen model", "The radio is connected with a different model");
      else if (radio.Connected) art.Draw(dc, Shown, new Pose { Axis = radio.Axis, Mode = radio.Mode, Gear = radio.Gear, Battery = radio.Battery, Lit = delegate(Tile t) { return radio.Lit(t.Button); } }, false, Solid);
      else if (Storage) art.Message(dc, Solid, "Radio is in USB Storage", "Switch it back to USB Joystick to fly");
      else art.Message(dc, Solid, "Radio not found", "Connect it by USB and choose USB Joystick");
      if (NoticeFrames > 0) { NoticeFrames--; art.Note(dc, tall, Notice); }
      dc.Pop();
    }
  }
  public void Save(string path) { Picture.Save(this, (int)(480 * Zoom), (int)(Tall * Zoom), path); }
}
static class Picture {
  public static void Save(FrameworkElement e, int w, int h, string path) {
    e.Measure(new Size(w, h)); e.Arrange(new Rect(0, 0, w, h)); e.InvalidateVisual(); e.UpdateLayout();
    var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(e);
    var x = new PngBitmapEncoder(); x.Frames.Add(BitmapFrame.Create(bmp)); using (var f = File.Create(path)) x.Save(f);
  }
}

// HUD settings, one "name value" pair per line. The older "0 1 536 0" file is understood too.
class HudSettings {
  public int Corner, Monitor, Lift = 80, Slide, Size = 100, Solid = 59; public bool Always;    // corner: 0 bottom right, 1 bottom left, 2 top left, 3 top right
  readonly string file;
  public HudSettings(string file) {
    this.file = file; string[] w; try { w = File.ReadAllText(file).Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
    int n;
    if (w.Length > 1 && int.TryParse(w[0], out n)) {
      int[] z = { 75, 100, 125, 150 }; Corner = Math.Max(0, n) % 4; Monitor = Math.Max(0, n) / 4;
      if (int.TryParse(w[1], out n)) Size = z[Math.Max(0, Math.Min(3, n))]; if (w.Length > 2 && int.TryParse(w[2], out n)) Lift = n; if (w.Length > 3 && int.TryParse(w[3], out n)) Slide = n; return;
    }
    for (int i = 0; i + 1 < w.Length; i += 2) {
      if (!int.TryParse(w[i + 1], out n)) continue;
      switch (w[i]) { case "corner": Corner = Math.Max(0, Math.Min(3, n)); break; case "monitor": Monitor = Math.Max(0, n); break; case "lift": Lift = n; break; case "slide": Slide = n; break;
        case "size": Size = Math.Max(75, Math.Min(150, n)); break; case "background": Solid = Math.Max(0, Math.Min(100, n)); break; case "always": Always = n == 1; break; }
    }
  }
  public void ResetLook() { Corner = Monitor = Slide = 0; Lift = 80; Size = 100; Solid = 59; }
  public bool IsDefaultLook { get { return Corner == 0 && Monitor == 0 && Slide == 0 && Lift == 80 && Size == 100 && Solid == 59; } }
  public void Save() {
    try { File.WriteAllText(file, "corner " + Corner + "\r\nmonitor " + Monitor + "\r\nlift " + Lift + "\r\nslide " + Slide + "\r\nsize " + Size + "\r\nbackground " + Solid + "\r\nalways " + (Always ? 1 : 0) + "\r\n"); }
    catch (IOException) { } catch (UnauthorizedAccessException) { }
  }
}

class Hud : Window {
  readonly Seat seat; Seat.State last = (Seat.State)(-1); bool? byHand; readonly int began = Environment.TickCount; IntPtr hwnd; bool quitting;
  public readonly HudView View; public readonly HudSettings Set; public event Action Moved = delegate { }, OpenApp = delegate { };
  public static bool Offstage; public string KeyNote = ""; public Func<bool> MayQuit = delegate { return true; };
  public Hud(Radio r, Layout l, HudSettings s, Seat seat) {
    Set = s; this.seat = seat;
    Title = "Radio HUD overlay"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; Topmost = true;
    ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Focusable = false;
    Content = View = new HudView(r, l); Place();
    SourceInitialized += delegate {
      hwnd = new WindowInteropHelper(this).Handle;
      Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x20 | 0x80 | 0x08000000);  // click-through, no Alt+Tab, never focused
      uint[] keys = { 'H', 'P', 'S', 'Q', 0x26, 0x28, 0x25, 0x27, 'O' }, spare = { 'J', 'X', 'Z', 'K', 0x21, 0x22, 0x24, 0x23, 'U' };   // hide, position, size, quit, up, down, left, right, open
      string[] kn = { "H", "P", "S", "Q", "Up", "Down", "Left", "Right", "O" }, sn = { "J", "X", "Z", "K", "PageUp", "PageDown", "Home", "End", "U" }; string note = "";
      for (int i = 0; i < keys.Length; i++) if (!Native.RegisterHotKey(hwnd, i + 1, 0x4003, keys[i])) {
        bool ok = Native.RegisterHotKey(hwnd, i + 1, 0x4003, spare[i]);
        note += "Ctrl+Alt+" + kn[i] + (ok ? " is taken, use Ctrl+Alt+" + sn[i] : " is taken") + ".  ";
      }
      if (note != "") { KeyNote = note.Trim(); View.Notice = KeyNote; View.NoticeFrames = 450; }
      HwndSource.FromHwnd(hwnd).AddHook(Hook); Place();
    };
    var draw = new DispatcherTimer(DispatcherPriority.Render); draw.Interval = TimeSpan.FromMilliseconds(33);
    draw.Tick += delegate { if (IsVisible) View.InvalidateVisual(); }; draw.Start();
    var follow = new DispatcherTimer(); follow.Interval = TimeSpan.FromMilliseconds(200); follow.Tick += delegate { if (!quitting) Follow(); }; follow.Start();
    var top = new DispatcherTimer(); top.Interval = TimeSpan.FromSeconds(2);
    top.Tick += delegate { if (IsVisible) Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); }; top.Start();
    Closing += delegate { quitting = true; };
  }
  // Free of the window so it can be tested: should the HUD be up right now?
  public static bool Want(Seat.State s, bool? byHand, bool starting, bool always) {
    if (byHand.HasValue) return byHand.Value;
    return always || starting || s == Seat.State.Pilot || s == Seat.State.NoPassphrase || s == Seat.State.Refused;
  }
  public void Follow() {
    var s = seat.Now;
    if (s != last) {
      bool was = last == Seat.State.Pilot, now = s == Seat.State.Pilot;
      if (was != now && !Set.Always) byHand = null;        // sitting down or getting up puts it back on automatic
      last = s;
      string n = Set.Always ? "" : s == Seat.State.Refused ? "Star Citizen refused the passphrase. Paste a new one in HUD settings" : s == Seat.State.NoService ? "Waiting for Star Citizen's Game Telemetry"
        : s == Seat.State.Waiting || s == Seat.State.OnFoot ? "Connected. Hidden until you take the pilot seat" : "";
      if (n != "") { View.Notice = n; View.NoticeFrames = 240; } else if (now) View.NoticeFrames = 0;
    }
    if (Math.Abs(Height - View.Tall * View.Zoom) > .5) Place();      // sections hidden, or a message is up
    bool want = Want(s, byHand, Environment.TickCount - began < 8000, Set.Always);
    if (want && !IsVisible) Show(); else if (!want && IsVisible) Hide();
  }
  public void Automatic() { byHand = null; Follow(); }
  public void Toggle() { byHand = !IsVisible; Follow(); Moved(); }
  public static List<System.Windows.Forms.Screen> Screens() {
    var all = new List<System.Windows.Forms.Screen>(System.Windows.Forms.Screen.AllScreens);
    all.Sort(delegate(System.Windows.Forms.Screen a, System.Windows.Forms.Screen b) { int p = b.Primary.CompareTo(a.Primary); return p != 0 ? p : string.CompareOrdinal(a.DeviceName, b.DeviceName); }); return all;
  }
  public struct Room { public Rect Screen; public double X, Y, W, H; public int LiftMin, LiftMax, SlideMin, SlideMax, Lift, Slide; }
  // Where the HUD goes for a given screen; the saved spot is kept, so a taller message can't move it for good
  public static Room Fit(HudSettings s, Rect m, double tall) {
    var r = new Room { Screen = m, W = 480 * s.Size / 100.0, H = tall * s.Size / 100.0 };
    double side = s.Corner == 1 || s.Corner == 2 ? m.Left + 24 : m.Right - r.W - 24, home = s.Corner >= 2 ? m.Top + 24 : m.Bottom - r.H - 24;
    r.LiftMin = (int)Math.Ceiling(home - (m.Bottom - r.H)); r.LiftMax = (int)Math.Floor(home - m.Top); r.SlideMin = (int)Math.Ceiling(m.Left - side); r.SlideMax = (int)Math.Floor(m.Right - r.W - side);
    r.Lift = Math.Max(r.LiftMin, Math.Min(r.LiftMax, s.Lift)); r.Slide = Math.Max(r.SlideMin, Math.Min(r.SlideMax, s.Slide)); r.X = side + r.Slide; r.Y = home - r.Lift; return r;
  }
  public Room Now() {
    var all = Screens(); var s = all[Math.Min(Set.Monitor, all.Count - 1)].Bounds; double k; using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96.0;
    return Fit(Set, new Rect(s.Left / k, s.Top / k, s.Width / k, s.Height / k), View.Tall);
  }
  public void Place() { var r = Now(); View.Zoom = Set.Size / 100.0; View.Solid = Set.Solid; Width = r.W; Height = r.H; Left = Offstage ? -9000 : r.X; Top = r.Y; View.InvalidateVisual(); }
  void Nudge(int up, int right) { var r = Now(); Set.Lift = r.Lift + up; Set.Slide = r.Slide + right; r = Now(); Set.Lift = r.Lift; Set.Slide = r.Slide; }
  IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) {
    if (msg != 0x312) return IntPtr.Zero;
    done = true; int k = w.ToInt32();
    if (k == 1) { Toggle(); return IntPtr.Zero; }
    if (k == 4) { if (MayQuit()) Application.Current.Shutdown(); return IntPtr.Zero; }
    if (k == 9) { OpenApp(); return IntPtr.Zero; }
    if (k == 2) { if (++Set.Corner > 3) { Set.Corner = 0; Set.Monitor = (Set.Monitor + 1) % Screens().Count; } Set.Lift = Set.Slide = 0; }
    if (k == 3) Set.Size = Set.Size < 100 ? 100 : Set.Size < 125 ? 125 : Set.Size < 150 ? 150 : 75;
    if (k >= 5) Nudge(k == 5 ? 20 : k == 6 ? -20 : 0, k == 8 ? 20 : k == 7 ? -20 : 0);
    Place(); Set.Save(); Moved(); return IntPtr.Zero;
  }
}
