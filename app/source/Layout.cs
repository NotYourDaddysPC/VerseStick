using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

// One control on the screen. Button is the number Star Citizen sees. Hold: it stays pressed while you hold it;
// otherwise the radio sends one tap per press.
class Tile {
  public string Id, Tag, Name, Color; public int Button; public bool Hold;
  public Tile(string id, string tag, string name, string color, int button) { Id = id; Tag = tag; Name = name; Color = color; Button = button; }
  public Tile Copy() { return (Tile)MemberwiseClone(); }
  public string Key { get { return Tag + "|" + Name + "|" + Color + "|" + Button + "|" + Hold; } }
}
class SwitchInfo {
  public string Id, Tag; public string[] Pos, Color;
  public SwitchInfo(string id, string tag, params string[] p) { Id = id; Tag = tag; Pos = new[] { p[0], p[2], p[4] }; Color = new[] { p[1], p[3], p[5] }; }
  public SwitchInfo Copy() { var s = (SwitchInfo)MemberwiseClone(); s.Pos = (string[])Pos.Clone(); s.Color = (string[])Color.Clone(); return s; }
  public string Label { get { return Tag.Length > 4 ? Tag.Substring(4) : ""; } set { Tag = Tag.Substring(0, 2) + "  " + value; } }
  public string Key { get { return Tag + "|" + string.Join("|", Pos) + "|" + string.Join("|", Color); } }
}
class Unsupported : Exception { public Unsupported(string m) : base(m) { } }

// The text of the files the app edits. Layout is null on a radio that never got one.
class RadioFiles {
  public string Model, Layout, Light;
  public bool Same(RadioFiles o) { return Model == o.Model && Layout == o.Layout && Light == o.Light; }
}

// Everything the app can change, read from the radio's own files and written back into them
class Layout {
  public static readonly string[] Sections = { "top", "mid", "act", "but" };
  public static readonly string[] Sticks = { "Roll", "Pitch", "Yaw" };
  static readonly int[] StickInput = { 0, 1, 3 };
  // USB channel of each control that can be swapped: SE, SF, right trim up, down, left, right, then buttons 1 to 6
  static readonly int[] Channel = { 9, 8, 16, 17, 18, 19, 10, 11, 12, 13, 14, 15 };

  public SwitchInfo[] Switches = {
    new SwitchInfo("sa", "SA  Throttle", "Forward", "green", "Fwd / Rev", "amber", "Reverse", "coral"),
    new SwitchInfo("sb", "SB  Mode", "SCM", "blue", "Power", "amber", "NAV", "violet"),
    new SwitchInfo("sc", "SC  Stick", "Flight", "green", "Hover", "amber", "Precise", "amber"),
    new SwitchInfo("sd", "SD  Gear", "Up", "white", "Views", "blue", "Down", "blue") };
  public Tile[] Act = { new Tile("act1", "SE", "Boost", "coral", 2), new Tile("act2", "SF", "Fire / QT", "", 1), new Tile("act3", "R up", "Decoy", "", 9),
    new Tile("act4", "R down", "Noise", "", 10), new Tile("act5", "R left", "Target", "", 11), new Tile("act6", "R right", "Hostile", "", 12) };
  public Tile[] But = { new Tile("but1", "1", "Brake", "red", 3), new Tile("but2", "2", "Decouple", "orange", 4), new Tile("but3", "3", "Missile", "pink", 5),
    new Tile("but4", "4", "Mode", "royal", 6), new Tile("but5", "5", "ATC", "teal", 7), new Tile("but6", "6", "Ready", "lime", 8) };
  public Tile[] Pow = { new Tile("pow1", "1 Weapons", "Less", "coral", 19), new Tile("pow2", "2 Weapons", "More", "coral", 20), new Tile("pow3", "3 Engines", "Less", "green", 21),
    new Tile("pow4", "4 Engines", "More", "green", 22), new Tile("pow5", "5 Shields", "Less", "blue", 23), new Tile("pow6", "6 Shields", "More", "blue", 24) };
  // With SD in the middle, buttons 1 to 3 are three extra buttons instead, whatever SB says
  public Tile[] View = { new Tile("view1", "1 View", "In / out", "blue", 26), new Tile("view2", "2 View", "Saved 1", "violet", 28), new Tile("view3", "3 View", "Saved 2", "teal", 29) };
  public Tile Reset = new Tile("reset1", "R right", "Reset", "amber", 25);
  public bool[] Show = { true, true, true, true };
  public int[] Expo = { 25, 25, 25 };
  public bool GlowModes;                       // the gimbal lights follow SB, in the colors its words have on the screen
  public string Glow = "blue"; public int Bright = 7;    // gimbal lights; Glow is "" for a color the app does not know

  public Layout() { foreach (var t in Swappable()) t.Hold = t.Button <= 3 || t.Button >= 8 && t.Button <= 10; }

  public List<Tile> Swappable() { var l = new List<Tile>(Act); l.AddRange(But); return l; }
  public List<Tile> Tiles() { var l = Swappable(); l.AddRange(Pow); l.AddRange(View); l.Add(Reset); return l; }
  public Tile Find(string id) { return Tiles().Find(delegate(Tile t) { return t.Id == id; }); }
  public SwitchInfo FindSwitch(string id) { return Array.Find(Switches, delegate(SwitchInfo s) { return s.Id == id; }); }
  public Layout Copy() {
    var c = (Layout)MemberwiseClone(); Converter<Tile, Tile> k = delegate(Tile t) { return t.Copy(); };
    c.Act = Array.ConvertAll(Act, k); c.But = Array.ConvertAll(But, k); c.Pow = Array.ConvertAll(Pow, k); c.View = Array.ConvertAll(View, k); c.Reset = Reset.Copy();
    c.Switches = Array.ConvertAll(Switches, delegate(SwitchInfo s) { return s.Copy(); }); c.Show = (bool[])Show.Clone(); c.Expo = (int[])Expo.Clone(); return c;
  }
  List<string> Keys() {
    var l = new List<string>(); foreach (var s in Switches) l.Add(s.Key); foreach (var t in Tiles()) l.Add(t.Key);
    foreach (bool b in Show) l.Add(b.ToString()); foreach (int e in Expo) l.Add(e.ToString()); l.Add(Bright == 0 ? "off" : Glow + Bright); l.Add(GlowModes.ToString()); return l;
  }
  public int Changes(Layout o) { var a = Keys(); var b = o.Keys(); int n = 0; for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) n++; return n; }
  public void Swap(string a, string b) {
    Tile x = Find(a), y = Find(b); string n = x.Name; int k = x.Button; bool h = x.Hold;
    x.Name = y.Name; x.Button = y.Button; x.Hold = y.Hold; y.Name = n; y.Button = k; y.Hold = h;
  }
  static bool Gated(string id, bool sd) { return sd ? id == "but1" || id == "but2" || id == "but3" : id.StartsWith("but") || id == "act6"; }      // these change jobs while SD or SB is in the middle
  // What to know about a job sitting on control `on`; `from` is where it is now, or null
  public static List<string> Effects(string on, Tile job, string from) {
    var l = new List<string>();
    if (on == "act1") l.Add(job.Hold ? job.Name + " on SE stays on until you press SE again, because SE locks in." : job.Name + " on SE works on every second press, because SE locks in.");
    bool sb = Gated(on, false) && !(from != null && Gated(from, false)), sd = Gated(on, true) && !(from != null && Gated(from, true));
    if (sb || sd) l.Add(job.Name + " won’t work while " + (sb && sd ? "SB or SD" : sb ? "SB" : "SD") + " is in the middle.");
    return l;
  }

  // ---- layout.lua: lists of words, one per line ----
  public string ToLua() {
    var b = new StringBuilder("-- Written by the Radio HUD app. The SCFlight screen reads it when the radio starts.\nreturn {\n");
    var show = new List<string> { "show" }; for (int i = 0; i < 4; i++) if (Show[i]) show.Add(Sections[i]);
    Row(b, show.ToArray());
    foreach (var s in Switches) Row(b, s.Id, s.Tag, s.Pos[0], s.Color[0], s.Pos[1], s.Color[1], s.Pos[2], s.Color[2]);
    foreach (var t in Tiles()) Row(b, t.Id, t.Tag, t.Name, t.Color);
    return b.Append("}\n").ToString();
  }
  static void Row(StringBuilder b, params string[] w) { b.Append("  { \"" + string.Join("\", \"", w) + "\" },\n"); }
  // Only characters the radio can show, and none that could break the file
  public static bool Printable(string s) { foreach (char c in s) if (c < ' ' || c > '~' || c == '"' || c == '\\') return false; return true; }
  static string Word(string s, int max) { if (s.Trim() == "" || s.Length > max) throw new Unsupported("The radio’s screen settings have a name this app can’t use."); return s; }
  void ReadLua(string text) {
    foreach (string line in text.Replace("\r", "").Split('\n')) {
      if (!line.TrimStart().StartsWith("{")) continue;
      var w = new List<string>(); foreach (Match m in Regex.Matches(line, "\"([^\"\\\\]*)\"")) w.Add(m.Groups[1].Value);
      if (w.Count == 0) continue;
      if (w[0] == "show") { bool any = false; for (int i = 0; i < 4; i++) any |= Show[i] = w.IndexOf(Sections[i], 1) > 0; if (!any) throw new Unsupported("The radio’s screen settings hide everything."); continue; }
      var s = FindSwitch(w[0]); var t = Find(w[0]);
      if (s != null && w.Count == 8) {
        s.Tag = Word(w[1], 12); for (int i = 0; i < 3; i++) { s.Pos[i] = Word(w[2 + i * 2], 9); s.Color[i] = Known(w[3 + i * 2], false); }
      } else if (t != null && w.Count == 4) { t.Tag = Word(w[1], 10); t.Name = Word(w[2], 9); t.Color = Known(w[3], t.Id.StartsWith("act")); }
      else throw new Unsupported("The radio’s screen settings were not written by this app.");
    }
  }
  static string Known(string c, bool none) { if (none && c == "" || Palette.Screen.ContainsKey(c)) return c; throw new Unsupported("The radio’s screen settings use a color this app doesn’t know."); }

  // ---- the model file ----
  public static Layout Read(RadioFiles f) {
    var l = new Layout(); if (f.Layout != null) l.ReadLua(f.Layout);
    var y = new Yaml(f.Model); var all = l.Swappable(); var seen = new List<int>();
    for (int i = 0; i < all.Count; i++) {
      string at = "usbJoystickCh/" + Channel[i] + "/"; int n = y.Int(at + "btn_num") + 1, p = y.Int(at + "param");
      if (y.Get(at + "mode") != "CH_BUTTON" || n < 1 || n > 12 || p < 0 || p > 1 || seen.Contains(n)) throw new Unsupported("The buttons on this model were changed in a way this app doesn’t know.");
      seen.Add(n); all[i].Button = n; all[i].Hold = p == 0;
    }
    int[] fixedCh = { 20, 21, 22, 23, 24, 25 }, first = { 13, 16, 19, 21, 23, 25 };
    for (int i = 0; i < 6; i++) if (y.Int("usbJoystickCh/" + fixedCh[i] + "/btn_num") + 1 != first[i]) throw new Unsupported("The mode, gear or power buttons on this model were changed.");
    for (int i = 0; i < 3; i++) l.Expo[i] = int.Parse(y.Lines[y.Expo(StickInput[i])].Value, CultureInfo.InvariantCulture);
    var c = LightLine.Match(f.Light); if (!c.Success) throw new Unsupported("The gimbal light file was changed in a way this app doesn’t know.");
    int[] rgb = { int.Parse(c.Groups[2].Value), int.Parse(c.Groups[3].Value), int.Parse(c.Groups[4].Value) };
    l.Glow = ""; l.Bright = 0; var by = ByMode.Match(f.Light); l.GlowModes = by.Success && by.Groups[2].Value == "true" && ModeLine.IsMatch(f.Light);
    if (rgb[0] + rgb[1] + rgb[2] == 0) l.Glow = "blue";
    else foreach (var k in Palette.Led) for (int b = 1; b <= 100 && l.Glow == ""; b++) { var v = Palette.Dim(k.Value, b); if (v[0] == rgb[0] && v[1] == rgb[1] && v[2] == rgb[2]) { l.Glow = k.Key; l.Bright = b; } }
    return l;
  }
  static readonly Regex ByMode = new Regex(@"(local BY_MODE = )(true|false)"), ModeLine = new Regex(@"local MODES = \{[^\r\n]*\}");
  // The light script with this layout's colors in it
  string LightText(string f, Layout was) {
    if (GlowModes && !ByMode.IsMatch(f)) {      // the first version only knew one steady color
      if (LightLine.Replace(f, "").Replace("\r", "") != LightLine.Replace(Assets.OldLight, "").Replace("\r", "")) throw new Unsupported("The gimbal light file was changed by hand, so its lights can’t follow SB.");
      f = LightLine.Replace(Assets.Light, LightLine.Match(f).Value, 1);
    }
    if (Glow != "" && (Glow != was.Glow || Bright != was.Bright)) { var c = Palette.Dim(Palette.Led[Glow], Bright); f = LightLine.Replace(f, "${1}" + c[0] + ", " + c[1] + ", " + c[2] + "${5}", 1); }
    if (ByMode.IsMatch(f)) f = ByMode.Replace(f, "${1}" + (GlowModes ? "true" : "false"), 1);
    bool colors = !was.GlowModes || Bright != was.Bright || Glow != was.Glow || string.Join(" ", FindSwitch("sb").Color) != string.Join(" ", was.FindSwitch("sb").Color);
    if (GlowModes && Glow != "" && colors) f = ModeLine.Replace(f, "local MODES = { " + string.Join(", ", Array.ConvertAll(ModeColors(), delegate(int[] c) { return "{ " + c[0] + ", " + c[1] + ", " + c[2] + " }"; })) + " }", 1);
    return f;
  }
  public int[][] ModeColors() { int b = Bright; return Array.ConvertAll(FindSwitch("sb").Color, delegate(string c) { return Palette.Dim(Palette.Glow(c), b); }); }
  static readonly Regex LightLine = new Regex(@"(local BLUE = \{ *)(\d{1,3}), *(\d{1,3}), *(\d{1,3})( *\})");

  // Changes only the values that differ from `was`, so everything else in the files stays exactly as it is
  public RadioFiles Write(RadioFiles f, Layout was) {
    var o = new RadioFiles { Model = f.Model, Light = f.Light, Layout = f.Layout };
    if (Changes(was) == 0) return o;
    o.Layout = ToLua();
    var y = new Yaml(f.Model); var a = Swappable(); var b = was.Swappable();
    for (int i = 0; i < a.Count; i++) {
      string at = "usbJoystickCh/" + Channel[i] + "/";
      if (a[i].Button != b[i].Button) y.Set(at + "btn_num", a[i].Button - 1);
      if (a[i].Hold != b[i].Hold) y.Set(at + "param", a[i].Hold ? 0 : 1);
      if (i >= 6 && a[i].Color != b[i].Color) { var c = Palette.Button[a[i].Color]; string s = "customSwitches/SW" + (i - 5) + "/offColor/"; y.Set(s + "r", c[0]); y.Set(s + "g", c[1]); y.Set(s + "b", c[2]); }
    }
    for (int i = 0; i < 3; i++) if (Expo[i] != was.Expo[i]) y.SetLine(y.Expo(StickInput[i]), Expo[i]);
    o.Model = y.Text;
    o.Light = LightText(f.Light, was);
    if (Read(o).Changes(this) != 0) throw new Unsupported("The new files don’t read back as you set them, so nothing was sent.");
    return o;
  }
}

static class Palette {
  static Dictionary<string, int[]> Make(params object[] a) { var d = new Dictionary<string, int[]>(); for (int i = 0; i < a.Length; i += 4) d[(string)a[i]] = new[] { (int)a[i + 1], (int)a[i + 2], (int)a[i + 3] }; return d; }
  // Screen colors, the same numbers as in main.lua
  public static readonly Dictionary<string, int[]> Screen = Make("white", 226, 231, 239, "grey", 160, 170, 188, "coral", 240, 132, 122, "red", 244, 104, 100, "orange", 244, 160, 84,
    "amber", 232, 188, 110, "green", 126, 200, 160, "lime", 112, 212, 124, "teal", 72, 204, 204, "blue", 64, 176, 240, "royal", 104, 160, 255, "violet", 172, 148, 250, "pink", 240, 120, 190);
  // The dim lights in buttons 1 to 6
  public static readonly Dictionary<string, int[]> Button = Make("coral", 63, 14, 8, "red", 63, 0, 0, "orange", 63, 22, 0, "amber", 63, 36, 0, "green", 8, 48, 20, "lime", 0, 63, 0,
    "teal", 0, 50, 50, "blue", 0, 32, 63, "royal", 0, 20, 63, "violet", 30, 0, 63, "pink", 63, 0, 30);
  public static readonly Dictionary<string, int[]> Led = Make("red", 255, 32, 16, "amber", 255, 140, 0, "green", 0, 255, 80, "teal", 0, 255, 208, "blue", 0, 71, 255, "violet", 120, 0, 255, "white", 255, 255, 255);
  // A screen color as a gimbal light: lights need purer colors than a screen to look the same
  public static int[] Glow(string screen) { return screen == "white" ? Led["white"] : screen == "grey" ? new[] { 90, 100, 115 } : Array.ConvertAll(Button[screen], delegate(int v) { return v * 4; }); }
  public static int[] Dim(int[] c, int percent) { return Array.ConvertAll(c, delegate(int v) { return (v * percent + 50) / 100; }); }
}

// Just enough of a reader for EdgeTX model files to find one value by its path and replace it in place
class Yaml {
  public struct Line { public string Head, Value, Tail; public int Indent; public string Key; }
  public readonly List<Line> Lines = new List<Line>();
  static readonly Regex Shape = new Regex("^( *)([A-Za-z0-9_]+):( *)(.*?)( *\r?)$");
  public Yaml(string text) {
    foreach (string s in text.Split('\n')) {
      var m = Shape.Match(s); var l = new Line { Head = s, Value = "", Tail = "", Indent = -1, Key = "" };
      if (m.Success) { l.Indent = m.Groups[1].Length; l.Key = m.Groups[2].Value; l.Value = m.Groups[4].Value; l.Tail = m.Groups[5].Value; l.Head = s.Substring(0, s.Length - l.Value.Length - l.Tail.Length); }
      Lines.Add(l);
    }
  }
  public string Text { get { var p = new List<string>(); foreach (var l in Lines) p.Add(l.Head + l.Value + l.Tail); return string.Join("\n", p.ToArray()); } }
  static Unsupported Missing(string p) { return new Unsupported("This model is missing something the app needs (" + p + ")."); }
  int Find(string path) {
    int i = -1, indent = -1;
    foreach (string key in path.Split('/')) {
      int child = -1, hit = -1;
      for (int j = i + 1; j < Lines.Count; j++) {
        var l = Lines[j]; if (l.Key == "") { if (indent >= 0 && l.Head.Trim() == "-") break; continue; }
        if (l.Indent <= indent) break;
        if (child < 0) child = indent < 0 ? 0 : l.Indent;
        if (l.Indent == child && l.Key == key) { hit = j; break; }
      }
      if (hit < 0) throw Missing(path);
      i = hit; indent = Lines[i].Indent;
    }
    return i;
  }
  public string Get(string path) { return Lines[Find(path)].Value; }
  public int Int(string path) { int v; if (!int.TryParse(Get(path), out v)) throw Missing(path); return v; }
  public void Set(string path, int v) { SetLine(Find(path), v); }
  public void SetLine(int i, int v) { var l = Lines[i]; l.Value = v.ToString(CultureInfo.InvariantCulture); Lines[i] = l; }
  // Line with the expo of one stick input
  public int Expo(int input) {
    int found = -1, start = Find("expoData");
    for (int j = start + 1; j < Lines.Count && !(Lines[j].Key != "" && Lines[j].Indent == 0);) {
      int type = -1, value = -1; string chn = "", sw = ""; j++;
      for (; j < Lines.Count && Lines[j].Head.Trim() != "-" && !(Lines[j].Key != "" && Lines[j].Indent == 0); j++) {
        var l = Lines[j]; if (l.Key == "chn") chn = l.Value; else if (l.Key == "swtch") sw = l.Value; else if (l.Key == "type") type = j; else if (l.Key == "value") value = j;
      }
      if (chn != input.ToString()) continue;
      int v; if (found >= 0 || type < 0 || value < 0 || Lines[type].Value != "1" || sw != "\"NONE\"" || !int.TryParse(Lines[value].Value, out v)) throw new Unsupported("The stick inputs on this model were changed in a way this app doesn’t know.");
      found = value;
    }
    if (found < 0) throw Missing("expoData");
    return found;
  }
}
