using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// The clickable picture of the radio's screen
class Editor : FrameworkElement {
  public readonly Art Art = new Art { Hits = new List<Art.Hit>() };
  public Layout Shown; public int Layer; public bool Views; public event Action<string> Picked = delegate { };
  public Editor() { Width = 480; Height = 320; Focusable = true; FocusVisualStyle = null; AutomationProperties.SetName(this, "Radio screen. Use the arrow keys to pick a tile."); }
  protected override void OnRender(DrawingContext d) { Art.Draw(d, Shown, new Pose { Mode = Layer, Gear = Views ? 1 : 0, Lit = delegate(Tile t) { return t.Id == Art.Selected; } }, true, 100); }
  string At(Point p) { foreach (var h in Art.Hits) if (h.Box.Contains(p)) return h.Id; return null; }
  protected override void OnMouseMove(MouseEventArgs e) { string h = At(e.GetPosition(this)); Cursor = h == null ? null : Cursors.Hand; if (h != Art.Hover) { Art.Hover = h; InvalidateVisual(); } }
  protected override void OnMouseLeave(MouseEventArgs e) { if (Art.Hover != null) { Art.Hover = null; InvalidateVisual(); } }
  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); string h = At(e.GetPosition(this)); if (h != null) Picked(h); e.Handled = true; }
  protected override void OnKeyDown(KeyEventArgs e) {
    int step = e.Key == Key.Right || e.Key == Key.Down ? 1 : e.Key == Key.Left || e.Key == Key.Up ? -1 : 0; if (step == 0 || Art.Hits.Count == 0) return;
    int i = Art.Hits.FindIndex(delegate(Art.Hit h) { return h.Id == Art.Selected; }); Picked(Art.Hits[(i + step + Art.Hits.Count) % Art.Hits.Count].Id); e.Handled = true;
  }
}

partial class App {
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
  const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
  static readonly string[] ScreenColors = { "coral", "red", "orange", "amber", "green", "lime", "teal", "blue", "royal", "violet", "pink" };
  static readonly Dictionary<string, string> ColorNames = new Dictionary<string, string> { { "white", "White" }, { "grey", "Gray" }, { "coral", "Coral" }, { "red", "Red" }, { "orange", "Orange" }, { "amber", "Amber" }, { "green", "Green" }, { "lime", "Lime" }, { "teal", "Teal" }, { "blue", "Blue" }, { "royal", "Royal blue" }, { "violet", "Violet" }, { "pink", "Pink" } };

  public readonly Window Win; public readonly Hud Hud; readonly Radio radio; readonly Seat seat; readonly string home;
  public Layout Cur, Sent; RadioFiles onRadio; readonly List<Step> undo = new List<Step>(); string editing = "";
  public string Selected = "act1"; int layer, position; bool views, onHud, updating; public bool Busy;
  readonly Editor editor = new Editor(); readonly HudView mini, close; readonly Dictionary<string, object> named = new Dictionary<string, object>();
  public volatile string Drive; volatile bool polling = true; public Func<List<string>> FindRadios = Card.Radios;
  readonly CheckBox[] sections = new CheckBox[4]; readonly Slider[] sticks = new Slider[3], look = new Slider[4]; readonly TextBlock[] stickNum = new TextBlock[3], lookNum = new TextBlock[4]; ComboBox corner, monitor;

  T Get<T>(string n) where T : class { return (T)Win.FindName(n); }
  public object Find(string n) { object o = Win.FindName(n); return o != null ? o : named.ContainsKey(n) ? named[n] : null; }

  public App(Radio radio, Seat seat, HudSettings settings, string home) {
    this.radio = radio; this.seat = seat; this.home = home; Directory.CreateDirectory(home);
    onRadio = Card.LoadCopy(home); try { Sent = Layout.Read(onRadio); } catch (Unsupported) { onRadio = new RadioFiles { Model = Assets.Model, Light = Assets.Light }; Sent = Layout.Read(onRadio); }
    Cur = Sent.Copy(); LoadPending(); FindGame(); Hud = new Hud(radio, Sent, settings, seat);
    using (var s = Assets.Open("window")) Win = (Window)XamlReader.Load(s);
    using (var s = Assets.Open("icon")) Win.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    Win.Height = Math.Min(Win.Height, SystemParameters.WorkArea.Height - 20); Win.Width = Math.Min(Win.Width, SystemParameters.WorkArea.Width - 20);
    Win.SourceInitialized += delegate { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(Win).Handle, 20, ref on, 4); };
    Win.Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; EndEdit(); if (Busy) return; if (both) CloseDialog(); SavePending(); Win.Hide(); };
    mini = new HudView(radio, Sent) { IsHitTestVisible = true, Cursor = Cursors.SizeAll }; close = new HudView(radio, Sent) { Width = 480 };
    Get<Viewbox>("ScreenBox").Child = editor; Get<Viewbox>("CloseUp").Child = close; Get<Canvas>("Monitor").Children.Add(mini);
    Wire(); Render();
    var tick = new DispatcherTimer(); tick.Interval = TimeSpan.FromMilliseconds(500); tick.Tick += delegate { Status(); }; tick.Start();
    var t = new Thread(delegate() { while (polling) { try { if (radio.Connected) Drive = null; else { var l = FindRadios(); Drive = l.Count == 0 ? null : string.Join("|", l.ToArray()); } } catch (Exception) { Drive = null; } try { playing = asking && GameBinds.GameRunning(); early = TooEarly(early, closed, playing, radio.Connected); closed = asking && !playing; } catch (Exception) { } Thread.Sleep(1000); } }); t.IsBackground = true; t.Start();
    Hud.Moved += RenderHud; Hud.MayQuit = delegate { return !Busy; };
  }
  public void Stop() { polling = false; SavePending(); }
  public void Open() { Win.Show(); if (Win.WindowState == WindowState.Minimized) Win.WindowState = WindowState.Normal; Win.Activate(); if (Get<Grid>("Overlay").Visibility != Visibility.Visible) FindGame(); Render(); }

  // ---- changes and undo: one step per edit, however many letters or slider moves it took ----
  public void Change(string what, Action act) {
    var before = Now(); act();
    if (Same(before)) return;
    if (what == "" || what != editing) undo.Add(before); editing = what;
    if (what != "" && Same(undo[undo.Count - 1])) { undo.RemoveAt(undo.Count - 1); editing = ""; }      // back where it started
  }
  Step Now() { return new Step { Look = Cur.Copy(), Plan = new Dictionary<int, string>(Plan) }; }
  bool Same(Step s) { if (Cur.Changes(s.Look) != 0 || Plan.Count != s.Plan.Count) return false; foreach (var p in Plan) { string v; if (!s.Plan.TryGetValue(p.Key, out v) || v != p.Value) return false; } return true; }
  public void EndEdit() { editing = ""; }
  public int UndoCount { get { return undo.Count; } }
  public void UndoOne() { EndEdit(); if (undo.Count == 0) return; var s = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); Cur = s.Look; Plan.Clear(); foreach (var p in s.Plan) Plan[p.Key] = p.Value; if (game != null) Tidy(); Render(); }

  static TextBlock Block(string s, Style st) { return new TextBlock { Text = s, Style = st }; }
  Style St(string n) { return (Style)Win.FindResource(n); }
  static DockPanel Row(FrameworkElement left, double width, FrameworkElement fill, FrameworkElement right) {
    var d = new DockPanel { Margin = new Thickness(0, 5, 0, 5) }; left.Width = width; d.Children.Add(left); if (right != null) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); } d.Children.Add(fill); return d;
  }
  Slider Slide(string name, double min, double max, double tick) { var s = new Slider { Minimum = min, Maximum = max, TickFrequency = tick, SmallChange = tick, LargeChange = tick * 5 }; AutomationProperties.SetName(s, name); s.LostMouseCapture += delegate { EndEdit(); }; s.LostKeyboardFocus += delegate { EndEdit(); }; return s; }

  void Wire() {
    editor.Picked += delegate(string id) { EndEdit(); Selected = id; position = id == "sb" ? layer : id == "sd" && views ? 1 : 0; Render(); };
    Get<Button>("Toggle").Click += delegate { EndEdit(); onHud = !onHud; Render(); };
    Get<Button>("Undo").Click += delegate { UndoOne(); };
    Get<Button>("Send").Click += delegate { Start("send"); }; Get<Button>("Restore").Click += delegate { Start("restore"); }; Get<Button>("ReadRadio").Click += delegate { Start("read"); };
    foreach (string n in new[] { "Layer1", "Layer2" }) for (int i = 0; i < 3; i++) {
      int k = i; var b = new RadioButton { Content = "SB " + new[] { "up", "middle", "down" }[i], Style = St("Seg"), GroupName = n, Margin = new Thickness(0) };
      b.Checked += delegate { if (!updating) SetLayer(k); }; Get<StackPanel>(n).Children.Add(b);
    }
    foreach (string n in new[] { "Views1", "Views2" }) { var c = Get<CheckBox>(n); c.Click += delegate { SetViews(c.IsChecked == true); }; }
    string[] sec = { "Switches SA to SD", "Sticks and thrust", "SE, SF and right trim", "Buttons 1 to 6" };
    for (int i = 0; i < 4; i++) { int k = i; var c = sections[i] = new CheckBox { Content = sec[i] }; c.Click += delegate { bool on = c.IsChecked == true; Change("", delegate { Cur.Show[k] = on; }); Render(); }; Get<StackPanel>("Sections").Children.Add(c); }
    for (int i = 0; i < 3; i++) {
      int k = i; var s = sticks[i] = Slide(Layout.Sticks[i] + " softness", 0, 80, 5); stickNum[i] = Block("", St("Num")); stickNum[i].Width = 44; var l = Block(Layout.Sticks[i], St("Lab")); l.Foreground = CurveColor(i);
      s.ValueChanged += delegate { if (!updating) { Change("expo" + k, delegate { Cur.Expo[k] = (int)s.Value; }); Render(); } }; Get<StackPanel>("Sticks").Children.Add(Row(l, 44, s, stickNum[i]));
    }
    var gs = Get<CheckBox>("GlowSB"); gs.Click += delegate { Change("", delegate { Cur.GlowModes = gs.IsChecked == true; if (Cur.GlowModes && Cur.Glow == "") Cur.Glow = "blue"; if (Cur.GlowModes && Cur.Bright == 0) Cur.Bright = 7; }); Render(); };
    var br = Get<Slider>("Bright"); br.LostMouseCapture += delegate { EndEdit(); }; br.LostKeyboardFocus += delegate { EndEdit(); };
    br.ValueChanged += delegate { if (!updating) { Change("bright", delegate { Cur.Bright = (int)br.Value; if (Cur.Glow == "") Cur.Glow = "blue"; }); Render(); } };

    WireGame();

    // HUD settings
    corner = new ComboBox(); foreach (string c in new[] { "Bottom right", "Bottom left", "Top left", "Top right" }) corner.Items.Add(c); AutomationProperties.SetName(corner, "Start from");
    corner.SelectionChanged += delegate { if (!updating && corner.SelectedIndex >= 0) { Hud.Set.Corner = corner.SelectedIndex; Hud.Set.Lift = Hud.Set.Slide = 0; HudChanged(); } };
    monitor = new ComboBox(); AutomationProperties.SetName(monitor, "Monitor"); monitor.SelectionChanged += delegate { if (!updating && monitor.SelectedIndex >= 0) { Hud.Set.Monitor = monitor.SelectedIndex; HudChanged(); } };
    var box = Get<StackPanel>("Look"); box.Children.Add(Row(Block("Start from", St("Lab")), 96, corner, null)); box.Children.Add(Row(Block("Monitor", St("Lab")), 96, monitor, null));
    string[] nm = { "Up / down", "Left / right", "Size", "Background" };
    for (int i = 0; i < 4; i++) {
      int k = i; var s = look[i] = Slide(nm[i], i == 2 ? 75 : 0, i == 2 ? 150 : 100, i == 2 ? 5 : 1); lookNum[i] = Block("", St("Num")); lookNum[i].Width = 70;
      s.ValueChanged += delegate { if (updating) return; int v = (int)Math.Round(s.Value); if (k == 0) Hud.Set.Lift = v; if (k == 1) Hud.Set.Slide = v; if (k == 2) Hud.Set.Size = v; if (k == 3) Hud.Set.Solid = v; HudChanged(); };
      box.Children.Add(Row(Block(nm[i], St("Lab")), 96, s, lookNum[i]));
    }
    Get<RadioButton>("WhenSeat").Checked += delegate { if (!updating) { Hud.Set.Always = false; Hud.Automatic(); HudChanged(); } }; Get<RadioButton>("WhenAlways").Checked += delegate { if (!updating) { Hud.Set.Always = true; Hud.Automatic(); HudChanged(); } };
    Get<Button>("PassButton").Click += delegate { Passphrase(); };
    Get<Button>("ResetLook").Click += delegate { Hud.Set.ResetLook(); HudChanged(); };
    var boot = Get<CheckBox>("Boot"); boot.IsChecked = StartsWithWindows(); boot.Click += delegate { SetStart(boot.IsChecked == true); };
    var keys = Get<Grid>("Keys"); keys.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) }); keys.ColumnDefinitions.Add(new ColumnDefinition());
    string[] kk = { "Ctrl+Alt+O", "Open this window", "Ctrl+Alt+H", "Hide or show the HUD", "Ctrl+Alt+P", "Next corner or monitor", "Ctrl+Alt+S", "Next size", "Ctrl+Alt+arrows", "Nudge it", "Ctrl+Alt+Q", "Quit" };
    for (int i = 0; i < kk.Length; i++) { if (i % 2 == 0) keys.RowDefinitions.Add(new RowDefinition()); var t = Block(kk[i], St("Hint")); t.Margin = new Thickness(0, 3, 0, 3); if (i % 2 == 0) t.Foreground = Brushes.White; Grid.SetRow(t, i / 2); Grid.SetColumn(t, i % 2); keys.Children.Add(t); }
    Point from = new Point(); int lift = 0, slide = 0;
    mini.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { var r = Hud.Now(); lift = r.Lift; slide = r.Slide; from = e.GetPosition(Get<Canvas>("Monitor")); mini.CaptureMouse(); };
    mini.MouseMove += delegate(object o, MouseEventArgs e) { if (!mini.IsMouseCaptured) return; var p = e.GetPosition(Get<Canvas>("Monitor")); Drag(lift - (int)(p.Y - from.Y), slide + (int)(p.X - from.X)); };
    mini.MouseLeftButtonUp += delegate { mini.ReleaseMouseCapture(); };
    Win.PreviewKeyDown += delegate(object o, KeyEventArgs e) {
      if (e.Key == Key.Escape && Get<Grid>("Overlay").Visibility == Visibility.Visible) { if (!Busy) CloseDialog(); e.Handled = true; }
      else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox) && !onHud && Get<Grid>("Overlay").Visibility != Visibility.Visible) { UndoOne(); e.Handled = true; }
    };
  }
  public void Drag(int lift, int slide) { Hud.Set.Lift = lift; Hud.Set.Slide = slide; var r = Hud.Now(); Hud.Set.Lift = r.Lift; Hud.Set.Slide = r.Slide; HudChanged(); }
  void HudChanged() { Hud.Place(); Hud.Set.Save(); RenderHud(); Status(); }
  public void SetLayer(int k) {
    EndEdit(); layer = k; bool pw = k == 1; KeepButton();
    if (pw && Selected == "act6") Selected = "reset1"; else if (!pw && Selected == "reset1") Selected = "act6"; else if (Selected == "sb") position = k;
    Render();
  }

  public void SetViews(bool on) { EndEdit(); views = on; KeepButton(); if (Selected == "sd") position = on ? 1 : 0; Render(); }
  // The same real button stays picked when its job changes
  void KeepButton() {
    if (!Selected.StartsWith("but") && !Selected.StartsWith("pow") && !Selected.StartsWith("view")) return;
    char n = Selected[Selected.Length - 1]; Selected = (views && n <= '3' ? "view" : layer == 1 ? "pow" : "but") + n;
  }

  // ---- passphrase: only ever written to its file, never shown ----
  string PassFile { get { return System.IO.Path.Combine(home, "passphrase.txt"); } }
  bool HasPass() { try { return File.Exists(PassFile) && new FileInfo(PassFile).Length > 0; } catch (IOException) { return false; } }
  void Passphrase() {
    string note = "";
    try {
      if (HasPass()) File.WriteAllText(PassFile, "");
      else { string s = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : ""; if (s == "" || s.Length > 300 || s.IndexOf('\n') >= 0) note = "Copy the passphrase in Star Citizen first, then click Paste."; else File.WriteAllText(PassFile, s); }
    } catch (IOException) { note = "The passphrase file could not be saved."; } catch (UnauthorizedAccessException) { note = "The passphrase file could not be saved."; } catch (ExternalException) { note = "Windows is busy with the clipboard. Try again."; }
    RenderHud(); if (note != "") { Get<TextBlock>("PassNote").Text = note; Get<TextBlock>("PassNote").Visibility = Visibility.Visible; }
  }
  static bool StartsWithWindows() { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && (k.GetValue("Radio HUD") as string) == StartCommand; }
  static string StartCommand { get { return "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --tray"; } }
  static void SetStart(bool on) { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) if (on) k.SetValue("Radio HUD", StartCommand); else k.DeleteValue("Radio HUD", false); }

  // ---- drawing the window ----
  static Brush CurveColor(int i) { return Art.Named(new[] { "blue", "amber", "green" }[i]); }
  static Brush Rgb(int[] c) { return Art.C(c[0], c[1], c[2]); }
  public void Render() {
    updating = true;
    Get<TextBlock>("Title").Text = onHud ? "Settings" : "Star Citizen controls"; Get<Button>("Toggle").Content = onHud ? "Back to controls" : "Settings";
    Get<ScrollViewer>("Controls").Visibility = Get<DockPanel>("ControlsFoot").Visibility = onHud ? Visibility.Collapsed : Visibility.Visible; Get<ScrollViewer>("HudPage").Visibility = Get<DockPanel>("HudFoot").Visibility = onHud ? Visibility.Visible : Visibility.Collapsed;
    foreach (string n in new[] { "Layer1", "Layer2" }) ((RadioButton)Get<StackPanel>(n).Children[layer]).IsChecked = true;
    Get<CheckBox>("Views1").IsChecked = Get<CheckBox>("Views2").IsChecked = views;
    int on = 0; foreach (bool b in Cur.Show) if (b) on++; for (int i = 0; i < 4; i++) { sections[i].IsChecked = Cur.Show[i]; sections[i].IsEnabled = !(Cur.Show[i] && on == 1); }
    for (int i = 0; i < 3; i++) { sticks[i].Value = Cur.Expo[i]; stickNum[i].Text = Cur.Expo[i] + "%"; } DrawCurve();
    Get<Slider>("Bright").Value = Cur.Bright; Get<TextBlock>("BrightNum").Text = Cur.Bright == 0 ? "Off" : Cur.Bright + "%";
    var ring = Get<Ellipse>("Ring"); ring.Stroke = Cur.Bright == 0 ? Art.C(62, 70, 87) : Cur.Glow == "" ? Brushes.Gray : Rgb(Cur.GlowModes ? Palette.Glow(Cur.FindSwitch("sb").Color[layer]) : Palette.Led[Cur.Glow]); ring.Opacity = Cur.Bright == 0 ? 1 : .35 + Math.Min(40, Cur.Bright) / 62.0;
    var gn = Get<TextBlock>("GlowNote"); Get<CheckBox>("GlowSB").IsChecked = Cur.GlowModes; Get<WrapPanel>("GlowColors").Visibility = Cur.GlowModes ? Visibility.Collapsed : Visibility.Visible; var sbw = Cur.FindSwitch("sb").Pos;
    gn.Text = Cur.GlowModes ? sbw[0] + ", " + sbw[1] + " and " + sbw[2] + " each use their own screen color. Click SB to change them." : Cur.Glow == "" ? "The radio has a color this app doesn’t know. It stays until you pick another." : ""; gn.Visibility = gn.Text == "" ? Visibility.Collapsed : Visibility.Visible;
    Swatches(Get<WrapPanel>("GlowColors"), "glow", new List<string>(Palette.Led.Keys), Palette.Led, Cur.Glow, false, delegate(string c) { Change("", delegate { Cur.Glow = c; if (Cur.Bright == 0) Cur.Bright = 7; }); });
    Inspect(); RenderGame(); updating = false; Redraw(); RenderHud(); Status();
  }
  void Redraw() {      // the parts that follow while you type
    editor.Shown = Cur; editor.Layer = layer; editor.Views = views; editor.Art.Selected = Selected; editor.InvalidateVisual();
    int n = Cur.Changes(Sent); Get<TextBlock>("Dirty").Text = n == 0 ? "No unsent changes" : n + (n == 1 ? " unsent change" : " unsent changes");
    Get<Button>("Send").IsEnabled = n > 0; Get<Button>("Undo").IsEnabled = undo.Count > 0; Get<Button>("Restore").IsEnabled = Card.Backups(home).Count > 0 || GameBackups; Foot(n); unsaved = true;
  }
  void DrawCurve() {
    var c = Get<Canvas>("Curve"); c.Children.Clear();
    foreach (int v in new[] { 0, 1 }) c.Children.Add(new Line { X1 = v == 0 ? 52 : 4, X2 = v == 0 ? 52 : 100, Y1 = v == 0 ? 4 : 52, Y2 = v == 0 ? 100 : 52, Stroke = Art.C(62, 70, 87), StrokeThickness = 1 });
    for (int i = 0; i < 3; i++) { double k = Cur.Expo[i] / 100.0; var p = new Polyline { Stroke = CurveColor(i), StrokeThickness = 5 - i * 1.6 }; for (int x = -20; x <= 20; x++) { double t = x / 20.0; p.Points.Add(new Point(52 + t * 46, 52 - (k * t * t * t + (1 - k) * t) * 46)); } c.Children.Add(p); }
  }
  void Swatches(Panel p, string name, List<string> keys, Dictionary<string, int[]> map, string now, bool match, Action<string> pick) {
    bool had = p.IsKeyboardFocusWithin; p.Children.Clear(); if (match) keys.Insert(0, "");
    foreach (string k in keys) {
      string key = k; bool sel = key == now; var b = new Button { Margin = new Thickness(0, 0, 7, 7), Padding = new Thickness(0), ToolTip = key == "" ? "Uses the SB mode’s color" : ColorNames[key] };
      if (key == "") { b.Content = "Match mode"; b.FontSize = 13; b.Padding = new Thickness(9, 4, 9, 4); b.Background = Art.C(15, 18, 24); if (sel) b.BorderBrush = Brushes.White; }
      else { b.Width = b.Height = 30; b.Background = Rgb(map[key]); b.BorderBrush = sel ? Brushes.White : b.Background; if (sel) b.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,5 L4,9 L11,1"), Stroke = map == Palette.Led && key != "white" ? Brushes.White : Art.C(12, 18, 28), StrokeThickness = 2.6 }; }
      AutomationProperties.SetName(b, (key == "" ? "Match mode" : ColorNames[key]) + (sel ? ", selected" : "")); named[name + ":" + key] = b;
      b.Click += delegate { EndEdit(); pick(key); Render(); }; p.Children.Add(b);
      if (had && sel) b.Focus();
    }
  }
  static string Where(Tile t) { return t.Id.StartsWith("but") ? "Button " + t.Tag : t.Tag.StartsWith("R ") ? "Right trim " + t.Tag.Substring(2) : t.Tag + " switch"; }

  // One text box. Too long or unusual text is refused as you type, so the radio's screen always fits it.
  TextBox NameBox(string name, string value, int max, double room, Action<string> set) {
    var t = new TextBox { Text = value, MaxLength = max }; string good = value, start = value; AutomationProperties.SetName(t, name); named[name] = t; bool fixing = false;
    t.TextChanged += delegate {
      if (fixing) return; string v = t.Text.Trim();
      if (!Layout.Printable(v) || Art.WidthOf(v, 12.5) > room) { fixing = true; int at = t.CaretIndex; t.Text = good; t.CaretIndex = Math.Min(Math.Max(0, at - 1), good.Length); fixing = false; Say(Layout.Printable(v) ? "That’s too wide for the radio’s screen." : "The radio can only show plain letters, numbers and symbols, without \" or \\."); return; }
      good = t.Text; Say(""); string use = v == "" ? start : v; Change("text:" + Selected + name, delegate { set(use); }); Redraw();
    };
    Action done = delegate { string v = t.Text.Trim(); fixing = true; t.Text = v == "" ? start : v; fixing = false; start = good = t.Text; EndEdit(); };
    t.LostKeyboardFocus += delegate { done(); }; t.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { done(); t.SelectAll(); e.Handled = true; } };
    return t;
  }
  TextBlock say; void Say(string s) { if (say != null) { say.Text = s; say.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; } }

  void Inspect() {
    var box = Get<StackPanel>("Inspector"); box.Children.Clear(); say = Block("", St("Warn")); say.Visibility = Visibility.Collapsed;
    Action<UIElement> add = delegate(UIElement e) { box.Children.Add(e); }; const double L = 84;
    var s = Cur.FindSwitch(Selected);
    if (s != null) {
      string id = s.Id, key = id.ToUpperInvariant(); string[] pos = { "Up", "Middle", "Down" };
      add(Block(key + " switch", St("H"))); add(Row(Block("Label", St("Lab")), L, NameBox("Label", s.Label, 8, 64, delegate(string v) { Cur.FindSwitch(id).Label = v; }), null));
      for (int i = 0; i < 3; i++) { int k = i; var t = NameBox(pos[i], s.Pos[i], 9, 84, delegate(string v) { Cur.FindSwitch(id).Pos[k] = v; }); t.Foreground = Art.Named(s.Color[i]); add(Row(Block(pos[i], St("Lab")), L, t, null)); }
      add(say); var c = new ComboBox(); foreach (string p in pos) c.Items.Add(p); c.SelectedIndex = position; AutomationProperties.SetName(c, "Color for"); named["ColorFor"] = c;
      c.SelectionChanged += delegate { if (!updating) { position = c.SelectedIndex; Render(); } }; add(Row(Block("Color for", St("Lab")), L, c, null));
      var w = new WrapPanel { Margin = new Thickness(L, 4, 0, 0) }; var all = new List<string> { "white", "grey" }; all.AddRange(ScreenColors); int at = position;
      Swatches(w, "color", all, Palette.Screen, s.Color[at], false, delegate(string v) { Change("", delegate { Cur.FindSwitch(id).Color[at] = v; }); }); add(w);
      add(Block(id == "sa" ? "Sets which way the throttle pushes. Only the words and colors can change here. The HUD can’t show this switch, because the radio doesn’t send it over USB."
        : id == "sc" ? "Sets what the right stick does. Precise also cuts thrust, side, up/down and yaw to half. Only the words and colors can change here. The HUD can’t show this switch, because the radio doesn’t send it over USB."
        : id == "sb" ? "Sends game buttons 13, 14 and 15, one per position. In the middle, buttons 1 to 6 control ship power and right trim right resets it." : "Sends game buttons 16, 17 and 18, one per position. Up and down move the landing gear. The middle doesn’t move the gear. It turns buttons 1 to 3 into three extra buttons, even in Power mode.", St("Hint")));
      return;
    }
    var tile = Cur.Find(Selected); string sel = Selected; bool pw = sel.StartsWith("pow"), but = sel.StartsWith("but"), act = sel.StartsWith("act"), view = sel.StartsWith("view");
    add(Block(pw ? "Button " + tile.Tag[0] + " in Power mode" : view ? "Button " + tile.Tag[0] + " with SD in the middle" : sel == "reset1" ? "Right trim right in Power mode" : Where(tile), St("H")));
    if (pw) add(Row(Block("Group", St("Lab")), L, NameBox("Group", tile.Tag.Substring(2), 8, 53, delegate(string v) { int i = sel[3] - '1'; foreach (int j in new[] { i, i ^ 1 }) Cur.Pow[j].Tag = (j + 1) + " " + v; }), null));
    if (view) add(Row(Block("Group", St("Lab")), L, NameBox("Group", tile.Tag.Substring(2), 8, 53, delegate(string v) { for (int j = 0; j < 3; j++) Cur.View[j].Tag = (j + 1) + " " + v; }), null));
    if (act || but || view) ActionRow(add, tile, L);
    add(Row(Block("Name", St("Lab")), L, NameBox("Name", tile.Name, 9, 67, delegate(string v) { Cur.Find(sel).Name = v; }), null)); add(say);
    var colors = new WrapPanel(); Swatches(colors, "color", new List<string>(ScreenColors), Palette.Screen, tile.Color, act, delegate(string v) { Change("", delegate { Cur.Find(sel).Color = v; }); });
    var cl = Block("Color", St("Lab")); cl.VerticalAlignment = VerticalAlignment.Top; cl.Margin = new Thickness(0, 5, 0, 0); add(Row(cl, L, colors, null));
    if (but) add(Block("Also sets the light in the real button. It turns white while you press it.", St("Hint"))); if (pw || view) add(Block("Only changes the screens, not the light in the button.", St("Hint")));
    add(Row(Block("Sends", St("Lab")), L, new TextBlock { Text = "Game button " + tile.Button + (act || but ? tile.Hold ? ", held as long as you press" : ", one tap per press" : view ? ", one tap per press" : ""), TextWrapping = TextWrapping.Wrap }, null));
    if (view) { add(Block(game != null ? "Works while SD is in the middle. Pick any tap action for it. It can’t be swapped." : "An extra button that works while SD is in the middle. It does nothing until it has a job in Star Citizen. It can be renamed, but not swapped.", St("Hint"))); return; }
    if (!act && !but) { add(Block((pw ? "Tap for one step, hold for the maximum or minimum. " : "Puts ship power back to normal. ") + "Power controls can be renamed, but not swapped.", St("Hint"))); return; }
    var with = new ComboBox(); AutomationProperties.SetName(with, "Swap with"); with.Items.Add("Choose a control"); with.SelectedIndex = 0; var ids = new List<string> { null };
    foreach (var o in Cur.Swappable()) if (o.Id != sel) { with.Items.Add(Where(o) + ": " + o.Name); ids.Add(o.Id); }
    const string plain = "Trades the name and game button. It works in Star Citizen as soon as it’s on the radio.";
    var go = new Button { Content = "Swap", IsEnabled = false, Margin = new Thickness(10, 0, 0, 0) }; var note = Block(plain, St("Hint")); named["SwapWith"] = with; named["Swap"] = go; named["SwapNote"] = note;
    with.SelectionChanged += delegate {
      string o = ids[with.SelectedIndex]; go.IsEnabled = o != null; if (o == null) { note.Text = plain; note.Style = St("Hint"); return; }
      var w = Effects(sel, Cur.Find(o), o); w.AddRange(Effects(o, Cur.Find(sel), sel)); note.Style = St(w.Count > 0 ? "Warn" : "Hint"); note.Text = w.Count > 0 ? "After swapping: " + string.Join(" ", w.ToArray()) : "No side effects. It works in Star Citizen as soon as it’s on the radio.";
    };
    go.Click += delegate { string o = ids[with.SelectedIndex]; if (o == null) return; EndEdit(); Change("", delegate { Cur.Swap(sel, o); }); Render(); ((ComboBox)named["SwapWith"]).Focus(); };
    add(Row(Block("Swap with", St("Lab")), L, with, go)); add(note); foreach (string e in Effects(sel, tile, null)) add(Block(e, St("Warn")));
  }

  void RenderHud() {
    updating = true; Hud.View.Shown = mini.Shown = close.Shown = Sent; var r = Hud.Now(); var set = Hud.Set; var m = Get<Canvas>("Monitor");
    m.Width = r.Screen.Width; m.Height = r.Screen.Height; mini.Zoom = set.Size / 100.0; mini.Solid = close.Solid = set.Solid; mini.Width = r.W; mini.Height = r.H; Canvas.SetLeft(mini, r.X - r.Screen.Left); Canvas.SetTop(mini, r.Y - r.Screen.Top);
    mini.Sample = Hud.View.Working ? new Pose { Mode = layer, Gear = views ? 1 : 0 } : null; close.Sample = new Pose { Mode = layer, Gear = views ? 1 : 0 }; close.Height = close.Tall; mini.InvalidateVisual(); close.InvalidateVisual();
    int n = Hud.Screens().Count; if (monitor.Items.Count != n) { monitor.Items.Clear(); for (int i = 0; i < n; i++) monitor.Items.Add(i == 0 ? "Main monitor" : "Monitor " + (i + 1)); }
    corner.SelectedIndex = set.Corner; monitor.SelectedIndex = Math.Min(set.Monitor, n - 1); monitor.IsEnabled = n > 1;
    look[0].Minimum = r.LiftMin; look[0].Maximum = r.LiftMax; look[0].Value = r.Lift; look[1].Minimum = r.SlideMin; look[1].Maximum = r.SlideMax; look[1].Value = r.Slide; look[2].Value = set.Size; look[3].Value = set.Solid;
    lookNum[0].Text = Way(r.Lift, "up", "down"); lookNum[1].Text = Way(r.Slide, "right", "left"); lookNum[2].Text = set.Size + "%"; lookNum[3].Text = set.Solid + "%";
    Get<RadioButton>("WhenSeat").IsChecked = !set.Always; Get<RadioButton>("WhenAlways").IsChecked = set.Always; Get<StackPanel>("PassBox").Visibility = set.Always ? Visibility.Collapsed : Visibility.Visible;
    bool pass = HasPass(); Get<TextBlock>("PassText").Text = pass ? "••••••••••••" : "Not set"; Get<Button>("PassButton").Content = pass ? "Remove" : "Paste"; var pn = Get<TextBlock>("PassNote");
    pn.Text = !pass ? "Without a passphrase, the HUD is always on." : seat.Now == Seat.State.Refused ? "Star Citizen refused this passphrase, so the HUD stays on. Remove it and paste a new one." : ""; pn.Visibility = pn.Text == "" ? Visibility.Collapsed : Visibility.Visible;
    Get<Button>("ResetLook").IsEnabled = !set.IsDefaultLook; var kn = Get<TextBlock>("KeyNote"); kn.Text = Hud.KeyNote; kn.Visibility = Hud.KeyNote == "" ? Visibility.Collapsed : Visibility.Visible;
    Get<TextBlock>("CloseNote").Text = Cur.Changes(Sent) == 0 ? "This copies your radio screen. A switch that says “Flip once” shows its position after you move it." : "Your unsent changes show up here after you send them to the radio.";
    updating = false;
  }
  static string Way(int v, string a, string b) { return v == 0 ? "0" : Math.Abs(v) + " " + (v > 0 ? a : b); }
  Seat.State lastSeat = (Seat.State)(-1); bool lastWorking;
  // Star Citizen only looks for controllers when it starts, so this only counts when the app saw it start
  volatile bool early; bool closed; public static bool TooEarly(bool was, bool closed, bool playing, bool joystick) { return playing && (was || closed && !joystick); }
  void Status() {
    bool joy, wrong; lock (radio.Lock) { joy = radio.Connected; wrong = radio.WrongModel; } string d = Drive; Hud.View.Storage = mini.Storage = !joy && d != null;
    Get<TextBlock>("RadioStat").Text = early ? joy ? "Radio: restart Star Citizen so it finds it" : "Radio: connect it, then restart Star Citizen" : joy ? wrong ? "Radio: another model" : "Radio: joystick, Star Citizen" : d != null ? "Radio: USB Storage" : "Radio: not found"; Get<Ellipse>("RadioDot").Fill = Art.Named(joy && !wrong && !early ? "green" : joy || d != null ? "amber" : "coral");
    var s = seat.Now; bool al = Hud.Set.Always;
    Get<TextBlock>("GameStat").Text = al ? "Game: not needed" : s == Seat.State.Pilot ? "Game: pilot seat" : s == Seat.State.NoPassphrase ? "Game: no passphrase" : s == Seat.State.Refused ? "Game: passphrase refused" : s == Seat.State.NoService ? "Game: not found" : "Game: not in the pilot seat";
    Get<Ellipse>("GameDot").Fill = Art.Named(al ? "grey" : s == Seat.State.Pilot ? "green" : s == Seat.State.NoService ? "coral" : "amber");
    var mn = Get<TextBlock>("MonitorNote"); mn.Text = Hud.IsVisible ? "" : "Hidden right now. " + (al || s == Seat.State.Pilot || s == Seat.State.NoPassphrase ? "Press Ctrl+Alt+H to show it." : "It shows when you take the pilot seat."); mn.Visibility = mn.Text == "" ? Visibility.Collapsed : Visibility.Visible; mini.Opacity = Hud.IsVisible ? 1 : .35;
    if (Win.IsVisible && onHud && (s != lastSeat || Hud.View.Working != lastWorking) && !mini.IsMouseCaptured) RenderHud(); lastSeat = s; lastWorking = Hud.View.Working;
    FollowGame(); if (unsaved && !Busy) SavePending();
    if (waiting != null) waiting();
  }

  // ---- send, restore and read ----
  Action waiting; StackPanel Dlg { get { return Get<StackPanel>("Dialog"); } }
  public string DialogText { get { string s = ""; foreach (var c in Dlg.Children) { var t = c as TextBlock; if (t != null) s += t.Text + "\n"; } return s; } }
  void CloseDialog() { waiting = null; fit = null; both = armed = false; Get<Grid>("Overlay").Visibility = Visibility.Collapsed; Get<Grid>("Everything").IsEnabled = true; Render(); }
  void Page(string title, string head, string text, params object[] more) {
    Dlg.Children.Clear(); var t = Block(title, St("H")); t.FontSize = 18; Dlg.Children.Add(t); if (head != "") { var h = Block(head, St("H")); h.TextWrapping = TextWrapping.Wrap; h.Margin = new Thickness(0, 6, 0, 0); Dlg.Children.Add(h); }
    if (text != "") Dlg.Children.Add(Block(text, St("Hint"))); foreach (object o in more) if (o != null) Dlg.Children.Add((UIElement)o);
  }
  void Buttons(params object[] a) {      // label, action, label, action; the last one is the main button
    var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) }; Button last = null;
    for (int i = 0; i < a.Length; i += 2) { var act = (Action)a[i + 1]; last = new Button { Content = a[i], Margin = new Thickness(10, 0, 0, 0) }; if (i == a.Length - 2) last.Style = St("Go"); last.Click += delegate { act(); }; named["dlg:" + a[i]] = last; p.Children.Add(last); }
    Dlg.Children.Add(p); var f = last; f.Dispatcher.BeginInvoke(new Action(delegate { f.Focus(); }), DispatcherPriority.Input);
  }
  public void Start(string kind) {
    EndEdit(); Get<Grid>("Overlay").Visibility = Visibility.Visible; Get<Grid>("Everything").IsEnabled = false;
    Get<Grid>("Overlay").UpdateLayout(); if (kind == "send" && TwoParts) SendBoth(); else if (kind == "restore") AskRestore(); else Ask(kind);
  }
  static readonly Dictionary<string, string[]> Words = new Dictionary<string, string[]> {
    { "send", new[] { "Send to radio", "Send", "Done, and every file matches" } }, { "restore", new[] { "Restore a backup", "Restore", "Restored, and every file matches" } }, { "read", new[] { "Read from radio", "Read", "The editor now matches the radio" } } };
  void Ask(string kind) {
    string[] w = Words[kind]; string d = Drive;
    if (d == null) {
      Page(w[0], "Switch the radio to USB Storage first", "Land and get out of the pilot seat before you unplug it, because your controls will stop. Then plug it back in and choose USB Storage on the radio. This continues by itself once the radio shows up.");
      Buttons("Cancel", new Action(CloseDialog)); waiting = delegate { if (Drive != null) { waiting = null; Ask(kind); } }; return;
    }
    waiting = delegate { if (Drive == null) { waiting = null; Ask(kind); } };
    if (d.IndexOf('|') >= 0) { Page(w[0], "Two radios are connected", "Unplug the one you don’t want to change, then try again."); Buttons("Close", new Action(CloseDialog)); return; }
    int n = Cur.Changes(Sent); bool cut = false; try { cut = Card.CutShort(d, home) != null; } catch (IOException) { } catch (UnauthorizedAccessException) { } ComboBox pick = null; List<Card.Backup> all = null;
    if (kind == "restore") { all = Card.Backups(home); all.Reverse(); pick = new ComboBox { Margin = new Thickness(0, 12, 0, 0) }; foreach (var b in all) pick.Items.Add(b.Title); pick.SelectedIndex = 0; AutomationProperties.SetName(pick, "Backup"); named["Backup"] = pick; }
    Page(w[0], "Radio found on drive " + d.Substring(0, 2), (cut ? "An earlier send was cut short, so the app puts the old files back first. " : "") + (kind == "read" ? n > 0 ? "This replaces your unsent changes in the editor. You can undo it." + (cut ? "" : " Nothing on the radio changes.") : cut ? "" : "Nothing on the radio changes."
      : "Only the Star Citizen files will change. The app backs them up on this PC first." + (kind == "restore" && n > 0 ? " Your unsent changes in the editor are replaced, but you can undo that." : "")), pick);
    Buttons("Cancel", new Action(CloseDialog), w[1], new Action(delegate { waiting = null; Run(kind, d, kind == "restore" ? all[pick.SelectedIndex].Folder : null); }));
  }
  void Run(string kind, string drive, string backup) {
    Busy = true; var steps = new List<TextBlock>(); string[] text = kind == "read" ? new[] { "Read the Star Citizen files" } : new[] { "Back up the radio’s current files", "Copy the " + (kind == "send" ? "new" : "backup") + " files", "Read them back and compare" };
    Page(Words[kind][0], "Don’t unplug the radio", ""); foreach (string s in text) { var t = Block("○  " + s, St("Hint")); t.FontSize = 15; steps.Add(t); Dlg.Children.Add(t); }
    var ui = Dispatcher.CurrentDispatcher;
    Action<int> step = delegate(int k) { ui.BeginInvoke(new Action(delegate { for (int i = 0; i < steps.Count; i++) { steps[i].Text = (i < k ? "✓" : i == k ? "●" : "○") + steps[i].Text.Substring(1); steps[i].Foreground = i <= k ? Brushes.White : Art.Named("grey"); } })); };
    Work(kind, drive, backup, step, delegate(string error, bool conflict, bool repaired, string saved) {
      if (conflict) { Conflict(Words[kind][0], "Nothing was changed."); return; }
      if (error != null) { Page(Words[kind][0], "Not finished", error); Buttons("Close", new Action(CloseDialog), "Try again", new Action(delegate { Ask(kind); })); return; }
      Page(Words[kind][0], Words[kind][2], (repaired ? "An earlier send was cut short, so the old files were put back first. " : "") + "Eject the drive in Windows, then restart the radio and choose USB Joystick. Do that before you start Star Citizen." + saved); Buttons("Close", new Action(CloseDialog)); Render();
    });
  }
  void Conflict(string title, string what) { Page(title, "The radio has different settings than this app last saw", what + " Read from the radio first, then make your changes again. You can undo the read to look at what you had."); Buttons("Close", new Action(CloseDialog), "Read from radio", new Action(delegate { Ask("read"); })); }
  // Talks to the radio on its own thread, then reports back: an error, a conflict, whether old files were put back first, and a note if the app's own copy failed
  void Work(string kind, string drive, string backup, Action<int> step, Action<string, bool, bool, string> done) {
    var want = Cur.Copy(); var expected = Sent.Copy(); var ui = Dispatcher.CurrentDispatcher;
    var work = new Thread(delegate() {
      RadioFiles files = null; Layout got = null; string error = null; bool conflict = false, repaired = false;
      try {
        step(0); repaired = Card.Repair(drive, home); var card = new Card(drive, home);
        if (kind == "restore") files = card.Restore(backup, step);
        else { got = Layout.Read(card.Files); if (kind == "read") files = card.Files; else if (got.Changes(expected) != 0) conflict = true; else files = card.Send(want, step); }
        if (files != null) got = Layout.Read(files);
      } catch (CardError e) { error = e.Message; } catch (Unsupported e) { error = e.Message; } catch (IOException) { error = "The radio stopped answering. Plug it back in as USB Storage and try again."; } catch (UnauthorizedAccessException) { error = "Windows won’t let the app change the radio’s files. The card may be locked."; }
      ui.BeginInvoke(new Action(delegate {
        Busy = false; string saved = "";
        if (!conflict && error == null) {
          Landed(kind, got); onRadio = files; Sent = got; Cur = got.Copy(); const string sorry = " The app could not save its own copy, so use Read from radio next time you open it.";
          try { Card.SaveCopy(home, files); } catch (IOException) { saved = sorry; } catch (UnauthorizedAccessException) { saved = sorry; }
          SavePending(); Hud.View.Shown = Sent; Hud.Place();
        }
        done(error, conflict, repaired, saved);
      }));
    }); work.IsBackground = false; work.Start();
  }
}

static class Program {
  [STAThread] static int Main(string[] args) {
    if (args.Length > 2 && args[0] == "--test") return Tests.Run(args[1], args[2]);
    if (args.Length > 2 && args[0] == "--seat") return Tests.SeatRun(args[1], int.Parse(args[2]));
    bool first; using (new Mutex(true, "TX15RadioHudApp", out first)) using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, "TX15RadioHudAppOpen")) {
      if (!first) { open.Set(); return 0; }
      if (Array.IndexOf(args, "--offstage") >= 0) Hud.Offstage = true;      // for testing
      var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; string home = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
      try { Directory.CreateDirectory(home); File.WriteAllText(System.IO.Path.Combine(home, "check.tmp"), ""); File.Delete(System.IO.Path.Combine(home, "check.tmp")); }
      catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; MessageBox.Show("Radio HUD can’t save its files in this folder. Move the app folder somewhere else, such as Documents, and start it again.", "Radio HUD"); return 1; }
      var r = new Radio(); r.Start(); var seat = new Seat(System.IO.Path.Combine(home, "passphrase.txt"), 2942); seat.Start();
      var a = new App(r, seat, new HudSettings(System.IO.Path.Combine(home, "hud-settings.txt")), home);
      using (var tray = new System.Windows.Forms.NotifyIcon()) {
        using (var s = Assets.Open("icon")) tray.Icon = new System.Drawing.Icon(s, System.Windows.Forms.SystemInformation.SmallIconSize); tray.Text = "Radio HUD"; tray.Visible = true;
        var menu = new System.Windows.Forms.ContextMenuStrip(); menu.Items.Add("Open", null, delegate { a.Open(); }); menu.Items.Add("Hide or show the HUD", null, delegate { a.Hud.Toggle(); }); menu.Items.Add("Quit", null, delegate { if (!a.Busy) app.Shutdown(); }); tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object o, System.Windows.Forms.MouseEventArgs e) { if (e.Button == System.Windows.Forms.MouseButtons.Left) a.Open(); };
        a.Hud.OpenApp += a.Open; a.Hud.Show();
        ThreadPool.RegisterWaitForSingleObject(open, delegate { app.Dispatcher.BeginInvoke(new Action(a.Open)); }, null, -1, false);
        if (Array.IndexOf(args, "--tray") < 0) a.Open();
        app.Run(); a.Stop(); tray.Visible = false;
      }
    }
    return 0;
  }
}
