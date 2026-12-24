using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

class GameError : Exception { public GameError(string m) : base(m) { } }

// Star Citizen's own key binding file, actionmaps.xml. Only the js1_button entries asked for change; every other byte stays.
class GameBinds {
  const string RadioId = "4F541209";                                // USB product and vendor number of an EdgeTX radio, as the game writes them
  public const string Inside = @"user\client\0\Profiles\default\actionmaps.xml";
  static readonly string[] Channels = { "LIVE", "HOTFIX", "PTU", "EPTU", "TECH-PREVIEW", "4.0_PREVIEW" };
  static readonly string[] Folders = { @"Program Files\Roberts Space Industries", "Roberts Space Industries", @"Games\Roberts Space Industries", @"Program Files (x86)\Roberts Space Industries" };
  static readonly Encoding Raw = Encoding.GetEncoding(28591);       // keeps every byte as it is
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string a, string b, int flags);

  // Everything the game puts on a joystick by itself, per actionmap. From the game's default profile.
  static readonly Dictionary<string, string> Defaults = Table(
    "spaceship_view v_view_yaw=x v_view_pitch=y",
    "spaceship_movement v_pitch=y v_yaw=x v_roll=rotz v_strafe_up=button9 v_strafe_down=button10 v_strafe_left=hat1_left v_strafe_right=hat1_right v_afterburner=button8 v_toggle_landing_system=button12 v_autoland=button12",
    "spaceship_quantum v_toggle_qdrive_engagement=button1",
    "spaceship_scanning v_inc_scan_focus_level=button3 v_dec_scan_focus_level=button4",
    "spaceship_mining v_toggle_mining_laser_fire=button1 v_toggle_mining_laser_type=button2 v_increase_mining_throttle=button3 v_decrease_mining_throttle=button4",
    "spaceship_salvage v_salvage_toggle_fire_focused=button1",
    "turret_movement turret_pitch=y turret_yaw=x",
    "spaceship_weapons v_weapon_preset_attack=button1 v_weapon_preset_next=button1 v_weapon_preset_prev=button1",
    "spaceship_missiles v_weapon_toggle_launch_missile=button1 v_weapon_cycle_missile_fwd=button2",
    "spaceship_defensive v_weapon_countermeasure_decoy_launch=button3 v_weapon_countermeasure_noise_launch=button5",
    "tractor_beam tractor_beam_increase_distance=button3 tractor_beam_decrease_distance=button4",
    "mining weapon_change_mining_throttle=button3",
    "vehicle_general v_horn=button8 v_view_yaw=x v_view_pitch=y",
    "vehicle_driver v_move=slider1 v_yaw=x v_pitch=y v_brake=button7 v_boost=button8",
    "spectator spectate_next_target=button1 spectate_prev_target=button2 spectate_zoom_in=hat1_up spectate_zoom_out=hat1_down spectate_rotateyaw_mouse=x spectate_rotatepitch_mouse=y spectate_rotateyaw=x spectate_rotatepitch=y",
    "default respawn=button1 retry=button1 ready=button1 ui_select=button1 ui_secondary_select=button2 ui_hide_hint=button2 flashui_return=button2 flashui_backspace=button3 flashui_kp_2=button7 flashui_kp_3=button4 flashui_kp_4=button5 flashui_kp_7=button6 flashui_up=hat1_up flashui_down=hat1_down flashui_left=hat1_left flashui_right=hat1_right",
    "player_choice pc_interaction_mode=button6 pc_select=button1 pc_focus=button7");
  // Defaults that go when their button gets a job, although the app doesn't list them: the radio's stick already does these
  static readonly string[] Strafe = { "spaceship_movement/v_strafe_up", "spaceship_movement/v_strafe_down" };
  static Dictionary<string, string> Table(params string[] rows) {
    var d = new Dictionary<string, string>(); foreach (string r in rows) { string[] p = r.Split(' '); for (int i = 1; i < p.Length; i++) { string[] a = p[i].Split('='); d[p[0] + "/" + a[0]] = "js1_" + a[1]; } } return d;
  }

  public static Action<string> BeforeWrite = delegate { };          // the tests use this to make a write fail
  public static Func<bool> GameRunning = delegate {
    try { var p = Process.GetProcessesByName("StarCitizen"); foreach (var x in p) x.Dispose(); return p.Length > 0; } catch (Exception) { return true; }
  };
  public static Func<List<string>> Drives = delegate {
    var l = new List<string>(); foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) l.Add(d.Name); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
  };
  // The RSI Launcher's logs. It writes the game's folder there each time it starts the game, wherever that is.
  public static Func<string> LauncherLogs = delegate { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"rsilauncher\logs"); };
  static List<string> FromLauncher() {
    var l = new List<string>();
    try {
      var logs = new DirectoryInfo(LauncherLogs()); if (!logs.Exists) return l; var files = new List<FileInfo>(logs.GetFiles("*.log")); files.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); });
      foreach (var f in files) using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
        if (s.Length > 4 << 20) s.Seek(-(4 << 20), SeekOrigin.End);      // the newest part is enough
        var m = Regex.Matches(new StreamReader(s, Encoding.UTF8).ReadToEnd(), @"(?<![A-Za-z])[A-Za-z]:(?:\\{1,2}[^\\/:*?""<>|\r\n]+)*?\\{1,2}StarCitizen(?=\\)", RegexOptions.IgnoreCase);
        for (int i = m.Count - 1; i >= 0; i--) { string p = m[i].Value.Replace(@"\\", @"\"); foreach (string q in new[] { p, Path.Combine(p, "StarCitizen") }) if (!Has(l, q)) l.Add(q); }      // the library folder can have the same name
        if (In(l).Count > 0) return l;      // no need to read older logs
      }
    } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
    return l;
  }
  static bool Has(List<string> l, string p) { return l.Exists(delegate(string s) { return s.Equals(p, StringComparison.OrdinalIgnoreCase); }); }
  static List<string> In(List<string> roots) {
    var found = new List<KeyValuePair<int, string>>(); var seen = new List<string>();
    foreach (string r in roots) try { if (Directory.Exists(r)) foreach (string c in Directory.GetDirectories(r)) {
        string p = Path.Combine(c, Inside); if (Has(seen, p) || !System.IO.File.Exists(p)) continue; seen.Add(p);
        int rank = Array.IndexOf(Channels, Path.GetFileName(c).ToUpperInvariant()); found.Add(new KeyValuePair<int, string>((rank < 0 ? 99 : rank) * 1000 + found.Count, p)); }
      } catch (IOException) { } catch (UnauthorizedAccessException) { }
    found.Sort(delegate(KeyValuePair<int, string> a, KeyValuePair<int, string> b) { return a.Key.CompareTo(b.Key); }); return found.ConvertAll<string>(delegate(KeyValuePair<int, string> f) { return f.Value; });
  }
  // Where the launcher last started the game comes first, then the usual folders on every drive
  public static List<string> FindFiles() {
    var roots = FromLauncher(); foreach (string d in Drives()) foreach (string f in Folders) roots.Add(Path.Combine(d, f, "StarCitizen")); return In(roots);
  }
  // A folder the player picked: the game's own folder, one above it or one inside it
  public static List<string> FindUnder(string folder) {
    var roots = new List<string> { folder, Path.Combine(folder, "StarCitizen"), Path.Combine(folder, @"Roberts Space Industries\StarCitizen") }; var l = In(roots);
    for (var d = Directory.GetParent(folder); l.Count == 0 && d != null; d = d.Parent) if (d.Name.Equals("StarCitizen", StringComparison.OrdinalIgnoreCase)) l = In(new List<string> { d.FullName });
    return l;
  }

  public string File; public bool RadioIsJs1;
  readonly string home; byte[] bytes; string text;
  public GameBinds(string file, string home) {
    File = Path.GetFullPath(file); this.home = home;
    try { Take(ReadAll(File)); } catch (IOException) { throw new GameError("Star Citizen’s key binding file couldn’t be read."); } catch (UnauthorizedAccessException) { throw new GameError("Star Citizen’s key binding file couldn’t be read."); }
  }
  void Take(byte[] b) {
    string t = Raw.GetString(b); Node p = Profile(t, b); int radios = 0; bool one = false;
    foreach (Node o in p.Kids) if (o.Name == "options" && Same(o.Get("type"), "joystick") && (o.Get("Product") ?? "").IndexOf(RadioId, StringComparison.OrdinalIgnoreCase) >= 0) { radios++; if (o.Get("instance") == "1") one = true; }
    RadioIsJs1 = one && radios == 1; bytes = b; text = t;            // with two radios there is no way to tell them apart
  }
  static byte[] ReadAll(string f) {
    using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
  }

  // ---- reading: a small parser that knows where everything is, so that edits can leave the rest alone ----
  class Node {
    public string Name, Attrs; public int Start, Open, Close, End; public bool Single; public List<Node> Kids = new List<Node>();
    public string Get(string a) { var m = Regex.Match(Attrs, @"\s" + a + "\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')"); return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value + m.Groups[2].Value) : null; }
    public Node Kid(string tag, string name) { return Kids.Find(delegate(Node n) { return n.Name == tag && n.Get("name") == name; }); }
  }
  static readonly Regex Tag = new Regex("<!--[\\s\\S]*?-->|<\\?[\\s\\S]*?\\?>|<!\\[CDATA\\[[\\s\\S]*?\\]\\]>|<(/?)([^\\s/>!?]+)((?:\\s+[^\\s=]+\\s*=\\s*(?:\"[^\"]*\"|'[^']*'))*)\\s*(/?)>");
  static Node Parse(string t) {
    var root = new Node { Name = "", Attrs = "" }; var open = new Stack<Node>(); open.Push(root);
    foreach (Match m in Tag.Matches(t)) {
      if (!m.Groups[2].Success) continue; int end = m.Index + m.Length;
      if (m.Groups[1].Length > 0) { Node c = open.Pop(); c.Close = m.Index; c.End = end; continue; }
      var n = new Node { Name = m.Groups[2].Value, Attrs = m.Groups[3].Value, Start = m.Index, Open = end, Close = end, End = end, Single = m.Groups[4].Length > 0 };
      open.Peek().Kids.Add(n); if (!n.Single) open.Push(n);
    }
    return root;
  }
  static Node ProfileOf(string t) { return Parse(t).Kids[0].Kids.Find(delegate(Node n) { return n.Name == "ActionProfiles"; }); }
  // Checks the whole file with Windows' own XML reader first and refuses anything unusual
  static Node Profile(string t, byte[] b) {
    var bad = new GameError("Star Citizen’s key binding file isn’t in the form this app knows, so the app won’t touch it.");
    if (t.IndexOf('\0') >= 0) throw bad;
    var d = new XmlDocument { XmlResolver = null };
    try { using (var r = XmlReader.Create(new MemoryStream(b), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) d.Load(r); }
    catch (XmlException) { throw new GameError("Star Citizen’s key binding file is damaged, so the app won’t touch it."); }
    if (d.GetElementsByTagName("ActionProfiles").Count > 1) throw new GameError("Star Citizen’s key binding file has more than one profile in it, so the app can’t tell which one to change.");
    if (d.DocumentElement.Name != "ActionMaps" || d.DocumentElement.SelectNodes("ActionProfiles").Count != 1) throw bad;
    Node p = ProfileOf(t); var mine = new List<string>(); var windows = new List<string>(); var seen = new HashSet<string>();
    foreach (Node m in p.Kids) if (m.Name == "actionmap") { if (!seen.Add(m.Get("name") ?? "")) throw bad;
      foreach (Node a in m.Kids) if (a.Name == "action") { if (!seen.Add(m.Get("name") + "/" + a.Get("name"))) throw bad; foreach (Node r in a.Kids) if (r.Name == "rebind") mine.Add(m.Get("name") + "/" + a.Get("name") + "=" + r.Get("input")); } }
    foreach (XmlElement r in d.SelectNodes("/ActionMaps/ActionProfiles/actionmap/action/rebind")) { var a = (XmlElement)r.ParentNode; windows.Add(((XmlElement)a.ParentNode).GetAttribute("name") + "/" + a.GetAttribute("name") + "=" + r.GetAttribute("input")); }
    if (string.Join("\n", mine) != string.Join("\n", windows)) throw bad;      // both readers must see the same bindings
    return p;
  }

  static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
  static bool IsJs1(Node r) { return r.Name == "rebind" && (r.Get("input") ?? "").StartsWith("js1_", StringComparison.OrdinalIgnoreCase); }
  static bool IsJoystick(Node r) { return r.Name == "rebind" && Regex.IsMatch(r.Get("input") ?? "", @"^js\d+_", RegexOptions.IgnoreCase); }
  static bool Is(Node r, string input) { return r.Name == "rebind" && Same((r.Get("input") ?? "").Trim(), input); }
  static Node ActionAt(string t, string pair) { string[] p = pair.Split('/'); Node m = ProfileOf(t).Kid("actionmap", p[0]); return m == null ? null : m.Kid("action", p[1]); }
  static string ActionOf(string pair) { return pair.Substring(pair.IndexOf('/') + 1); }
  static bool Listed(string pair) { return Actions.ByGame(ActionOf(pair)) != null; }

  class Bound { public string Pair; public int Button; }
  // What each button really does: the file's entries, then the game's defaults that nothing in the file replaces.
  // Only actions the app lists; others, such as the ones for menus, are never reported and (Strafe aside) never changed.
  static List<Bound> Effective(string t, bool listed) {
    var l = new List<Bound>(); var set = new HashSet<string>();
    foreach (Node m in ProfileOf(t).Kids) if (m.Name == "actionmap") foreach (Node a in m.Kids) if (a.Name == "action") {
      string pair = m.Get("name") + "/" + a.Get("name"); if (a.Kids.Exists(IsJoystick)) set.Add(pair); if (Listed(pair) != listed) continue;
      foreach (Node r in a.Kids) if (r.Name == "rebind") { int n = ButtonOf(r.Get("input") ?? ""); if (n > 0 && !l.Exists(delegate(Bound b) { return b.Pair == pair && b.Button == n; })) l.Add(new Bound { Pair = pair, Button = n }); } }
    if (listed) foreach (var d in Defaults) { int n = ButtonOf(d.Value); if (n > 0 && !set.Contains(d.Key) && Listed(d.Key)) l.Add(new Bound { Pair = d.Key, Button = n }); }
    return l;
  }
  static int ButtonOf(string input) { var m = Regex.Match(input.Trim(), @"\Ajs1_button([1-9][0-9]{0,2})\z", RegexOptions.IgnoreCase); return m.Success ? int.Parse(m.Groups[1].Value) : 0; }
  static List<string> On(List<Bound> all, int button) { var l = new List<string>(); foreach (var b in all) if (b.Button == button) l.Add(b.Pair); return l; }
  static List<string> Names(List<string> pairs) { var l = new List<string>(); foreach (string p in pairs) if (!l.Contains(ActionOf(p))) l.Add(ActionOf(p)); return l; }
  public List<string> ActionsOn(int button) { return Names(On(Effective(text, true), button)); }
  // The listed action whose whole job is closest to what the button does now; null when it does nothing the app knows
  public GameAction JobOn(int button) {
    var on = ActionsOn(button); GameAction best = null; double top = 0;
    foreach (var a in Actions.All) {
      var job = new HashSet<string>(); foreach (var j in Actions.Job(a)) job.Add(j.Action);
      int both = 0; foreach (string s in on) if (job.Contains(s)) both++; if (both == 0) continue;
      double score = (double)both / (job.Count + on.Count - both) + (on.Contains(a.Action) ? 1e-6 : 0); if (score > top) { top = score; best = a; }
    }
    return best;
  }

  // ---- editing the text ----
  static string LineEnd(string t, int before) {
    int n = before > 0 ? t.LastIndexOf('\n', before - 1) : -1; if (n < 0) n = t.IndexOf('\n'); return n < 0 ? "" : n > 0 && t[n - 1] == '\r' ? "\r\n" : "\n";
  }
  // Where the line break and spaces right in front of a place begin, or the place itself if it is not first on its line
  static int LeadStart(string t, int at) {
    int i = at; while (i > 0 && (t[i - 1] == ' ' || t[i - 1] == '\t')) i--;
    if (i == 0 || t[i - 1] != '\n') return at; i--; return i > 0 && t[i - 1] == '\r' ? i - 1 : i;
  }
  static string Remove(string t, Node n) { int s = LeadStart(t, n.Start); return t.Remove(s, n.End - s); }
  static bool Blank(string t, Node n) { return n.Single || t.Substring(n.Open, n.Close - n.Open).Trim().Length == 0; }
  // Adds tags inside each other as the last thing in `into`, laid out like what is already there
  static string Add(string t, Node into, params string[] tags) {
    int ls = LeadStart(t, into.Start); string outer = t.Substring(ls, into.Start - ls), lead; if (outer.Length == 0) outer = LineEnd(t, into.Start);
    Node last = into.Kids.Count > 0 ? into.Kids[into.Kids.Count - 1] : null;
    if (last != null) { int s = LeadStart(t, last.Start); lead = t.Substring(s, last.Start - s); } else lead = outer.Length == 0 ? "" : outer + " ";
    var b = new StringBuilder(); Func<int, string> pad = delegate(int depth) { return lead.Length == 0 ? "" : lead + new string(' ', depth); };
    for (int i = 0; i < tags.Length; i++) b.Append(pad(i) + "<" + tags[i] + (i == tags.Length - 1 ? "/>" : ">"));
    for (int i = tags.Length - 2; i >= 0; i--) b.Append(pad(i) + "</" + tags[i].Split(' ')[0] + ">");
    if (last != null) return t.Insert(last.End, b.ToString());
    if (into.Single) { int e = into.End - 2; while (char.IsWhiteSpace(t[e - 1])) e--; return t.Substring(0, e) + ">" + b + outer + "</" + into.Name + ">" + t.Substring(into.End); }
    return t.Insert(into.Open, b + (t.IndexOf('\n', into.Open, into.Close - into.Open) < 0 ? outer : ""));
  }
  static string Rewrite(string t, Node r, string input) { return t.Substring(0, r.Start) + "<rebind input=\"" + input + "\"/>" + t.Substring(r.End); }
  // Makes `input` the action's one js1 entry; keyboard, mouse, gamepad and other sticks stay as they are
  static string Bind(string t, string pair, string input) {
    string[] p = pair.Split('/'); string rebind = "rebind input=\"" + input + "\""; Node prof = ProfileOf(t), m = prof.Kid("actionmap", p[0]), a = m == null ? null : m.Kid("action", p[1]);
    if (m == null) return Add(t, prof, "actionmap name=\"" + p[0] + "\"", "action name=\"" + p[1] + "\"", rebind);
    if (a == null) return Add(t, m, "action name=\"" + p[1] + "\"", rebind);
    var js = a.Kids.FindAll(IsJs1); if (js.Count == 0) return Add(t, a, rebind);
    for (int i = js.Count - 1; i > 0; i--) t = Remove(t, js[i]);
    // Extras such as multiTap="2" would make a plain press do nothing, so they go with the old button
    return js[0].Get("input") == input && Regex.Matches(js[0].Attrs, "=").Count == 1 ? t : Rewrite(t, js[0], input);
  }
  static string Unbind(string t, string pair, string input) {
    for (; ; ) {
      Node a = ActionAt(t, pair), r = a == null ? null : a.Kids.Find(delegate(Node x) { return Is(x, input); });
      if (r == null) return t;
      if (Defaults.ContainsKey(pair) && a.Kids.FindAll(IsJs1).Count == 1) return Rewrite(t, r, "js1_ ");      // a blank keeps the game's default away
      t = Remove(t, r); a = ActionAt(t, pair); if (!Blank(t, a)) continue;
      t = Remove(t, a); Node m = ProfileOf(t).Kid("actionmap", pair.Split('/')[0]); if (Blank(t, m)) t = Remove(t, m);
      return t;
    }
  }

  // ---- working out a change ----
  static List<string> Pairs(GameAction a) {
    var l = new List<string>(); foreach (string m in a.Maps ?? new string[0]) l.Add(m + "/" + a.Action);
    if (l.Count == 0 || l.Exists(delegate(string s) { return !Regex.IsMatch(s, @"\A\w+/\w+\z", RegexOptions.ECMAScript); })) throw new GameError("The app doesn’t know where “" + a.Label + "” belongs in the game."); return l;
  }
  // Which button every "map/action" goes on. An action picked for itself wins over the same one coming along with another job.
  static SortedDictionary<string, int> Targets(Dictionary<int, GameAction> want) {
    var to = new SortedDictionary<string, int>(StringComparer.Ordinal); var picked = new HashSet<string>();
    foreach (int n in want.Keys) { if (n == 27) throw new GameError("Game button 27 has to stay free, so nothing can be put on it."); if (n < 1 || n > 32) throw new GameError("The radio has no game button " + n + "."); }
    for (int round = 0; round < 2; round++) foreach (var w in want) if (w.Value != null) foreach (var a in round == 0 ? new List<GameAction> { w.Value } : Actions.Job(w.Value)) foreach (string pair in Pairs(a)) {
      int other; if (to.TryGetValue(pair, out other) && other != w.Key) { if (round == 1 && picked.Contains(pair)) continue; throw new GameError("“" + a.Label + "” can only be on one control at a time."); }
      to[pair] = w.Key; if (round == 0) picked.Add(pair);
    }
    return to;
  }
  // The strafe default that is still working on this button, or null
  static string StrafeOn(string t, int n) {
    foreach (string pair in Strafe) if (ButtonOf(Defaults[pair]) == n) { Node a = ActionAt(t, pair); if (a == null || !a.Kids.Exists(IsJoystick)) return pair; } return null;
  }
  string Plan(Dictionary<int, GameAction> want, SortedDictionary<string, int> to) {
    string t = text; var now = Effective(text, true); var buttons = new List<int>(want.Keys); buttons.Sort(); var touched = new HashSet<string>(to.Keys); var kept = new HashSet<int>();
    foreach (int n in buttons) {
      var on = On(now, n); GameAction job = want[n], old = JobOn(n);
      if (job != null && old != null && old.Id == job.Id) { bool all = true; foreach (var x in to) if (x.Value == n && (!on.Contains(x.Key) || now.Exists(delegate(Bound b) { return b.Pair == x.Key && b.Button != n && want.ContainsKey(b.Button); }))) all = false; if (all) { kept.Add(n); continue; } }      // it already does this job, and no other button being changed does too
      foreach (string pair in on) if (!to.ContainsKey(pair)) {
        Node a = ActionAt(t, pair); touched.Add(pair); t = a != null && a.Kids.Exists(IsJs1) ? Unbind(t, pair, "js1_button" + n) : Bind(t, pair, "js1_ ");
      }
      string s = job == null ? null : StrafeOn(t, n); if (s != null) { touched.Add(s); t = Bind(t, s, "js1_ "); }
    }
    foreach (var x in to) if (!kept.Contains(x.Value)) t = Bind(t, x.Key, "js1_button" + x.Value);
    if (t == text) return t;
    // Read the result back before it goes anywhere: right buttons, and nothing else different
    Profile(t, Raw.GetBytes(t)); var then = Effective(t, true); bool ok = Others(t, touched) == Others(text, touched);
    foreach (int n in buttons) if (!kept.Contains(n)) foreach (string pair in On(then, n)) ok &= to.ContainsKey(pair) && to[pair] == n;
    foreach (var x in to) ok &= On(then, x.Value).Contains(x.Key);
    if (!ok) throw new GameError("The app couldn’t work out this change safely, so nothing was changed."); return t;
  }
  // Every binding except the js1 ones of the actions being changed
  static string Others(string t, HashSet<string> touched) {
    var b = new StringBuilder(); foreach (Node m in ProfileOf(t).Kids) if (m.Name != "actionmap") b.Append(t.Substring(m.Start, m.End - m.Start) + "\n"); else foreach (Node a in m.Kids) foreach (Node r in a.Kids) {
      string pair = m.Get("name") + "/" + a.Get("name"); if (!touched.Contains(pair) || !IsJs1(r)) b.Append(pair + " " + t.Substring(r.Start, r.End - r.Start) + "\n"); }
    return b.ToString();
  }

  static string Say(string action) { var a = Actions.ByGame(action); return "“" + (a != null ? a.Label : Regex.Replace(action, "^v_", "").Replace('_', ' ')) + "”"; }
  public List<string> Preview(Dictionary<int, GameAction> want) {
    var l = new List<string>(); var to = Targets(want); string t = Plan(want, to); if (t == text) return l;
    List<Bound> was = Effective(text, true), then = Effective(t, true), unknown = Effective(t, false); var moved = new HashSet<string>(); foreach (string p in to.Keys) moved.Add(ActionOf(p)); var buttons = new List<int>(want.Keys); buttons.Sort();
    foreach (int n in buttons) {
      var before = On(was, n); var after = Names(On(then, n)); var gone = Names(before).FindAll(delegate(string s) { return !after.Contains(s) && !moved.Contains(s); });
      if (want[n] != null) {
        bool same = true; var from = new List<string>();
        foreach (var x in to) if (x.Value == n) { if (!before.Contains(x.Key)) same = false; foreach (var b in was) if (b.Pair == x.Key && b.Button != n && !from.Contains(b.Button.ToString())) from.Add(b.Button.ToString()); }
        if (!same || from.Count > 0) l.Add("“" + want[n].Label + "” goes on game button " + n + (from.Count > 0 ? " and leaves game button " + string.Join(" and ", from) : "") + ".");
        else if (gone.Count > 0) l.Add("“" + want[n].Label + "” stays on game button " + n + ".");
      }
      var old = JobOn(n); if (old != null && gone.Contains(old.Action)) { l.Add("“" + old.Label + "” comes off game button " + n + "."); foreach (var j in Actions.Job(old)) gone.Remove(j.Action); }
      foreach (string a in gone) l.Add(Say(a) + " comes off game button " + n + ".");
      string strafe = StrafeOn(text, n); if (strafe != null && StrafeOn(t, n) == null) l.Add("The game’s own “Strafe " + (strafe.EndsWith("up") ? "up" : "down") + "” comes off game button " + n + ", because the radio’s stick already does it.");
      if (want[n] != null) foreach (string a in Names(On(unknown, n))) l.Add(Say(a) + " stays on game button " + n + " too, because this app doesn’t manage it.");
    }
    if (l.Count == 0) l.Add("The entries for these buttons get tidied up. They keep doing the same thing."); return l;
  }

  // ---- writing ----
  static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
  void Ready() {
    if (GameRunning()) throw new GameError("Star Citizen is running. Close the game first, then try again.");
    FileAttributes at = System.IO.File.GetAttributes(File);
    if ((at & FileAttributes.ReadOnly) != 0) throw new GameError("Star Citizen’s key binding file is set to read-only, so the app can’t change it.");
    if ((at & FileAttributes.ReparsePoint) != 0) throw new GameError("Star Citizen’s key binding file is a link to another file, so the app won’t change it.");
    if (!Same(ReadAll(File), bytes)) throw new GameError("Star Citizen’s key bindings changed since the app read them. Nothing was changed; try again to use the new ones.");
  }
  void Check() {
    try { Ready(); return; } catch (IOException) { } catch (UnauthorizedAccessException) { }
    throw new GameError("Star Citizen’s key binding file couldn’t be read, so nothing was changed.");
  }
  // The new file is written beside the old one and only then takes its place, so there is never half a file
  static void Write(string path, byte[] data, Action check) {
    BeforeWrite(path); string tmp = path + ".new";
    using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { f.Write(data, 0, data.Length); f.Flush(true); }
    BeforeWrite(path + " (rename)"); check();
    if (!MoveFileEx(tmp, path, 1 | 8)) throw new IOException("rename " + Marshal.GetLastWin32Error());
  }
  void Change(byte[] data, string backup) {
    bool swapped = false;
    try {
      Write(File, data, Ready); swapped = true; BeforeWrite(File + " (check)");
      if (!Same(ReadAll(File), data)) throw new IOException("read back");
    } catch (Exception e) {
      Tidy();
      if (!swapped) { if (e is GameError) throw; throw new GameError("The key binding file couldn’t be written, so nothing in Star Citizen changed."); }
      bool back = false; try { Write(File, bytes, delegate { if (GameRunning()) throw new IOException("game started"); }); back = Same(ReadAll(File), bytes); } catch (Exception) { Tidy(); }
      throw new GameError(back ? "Something went wrong while changing the key bindings, so the app put your old file back. Nothing in Star Citizen changed." : "Something went wrong while changing the key bindings and the old file couldn’t be put back. A copy of it is in " + backup + ".");
    }
    Take(data);
  }
  void Tidy() { try { System.IO.File.Delete(File + ".new"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  // Returns the backup folder, or null when everything was already as asked and nothing was written
  public string Apply(Dictionary<int, GameAction> want) {
    if (!RadioIsJs1) throw new GameError("The radio isn’t joystick 1 in Star Citizen, so the app can’t change its buttons there. Connect it as the only joystick, start the game once, close it, then try again.");
    Check(); string t = Plan(want, Targets(want)); if (t == text) return null;
    string b = MakeBackup(); Change(Raw.GetBytes(t), b); return b;
  }

  // ---- backups on this PC, apart from the radio's: a folder with the file, and a note of where it came from ----
  static string BackupHome(string home) { return Path.Combine(home, "game-backups"); }
  static string Channel(string file) { var m = Regex.Match(file, @"([^\\]+)\\user\\client\\", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.ToUpperInvariant() : file.ToUpperInvariant(); }
  static string[] Note(string folder) { return System.IO.File.ReadAllLines(Path.Combine(folder, "files.txt")); }
  public static List<Card.Backup> Backups(string home) {
    var l = new List<Card.Backup>(); if (!Directory.Exists(BackupHome(home))) return l;
    foreach (string d in Directory.GetDirectories(BackupHome(home))) if (System.IO.File.Exists(Path.Combine(d, "files.txt"))) l.Add(new Card.Backup { Folder = d, Title = Note(d)[0] });
    l.Sort(delegate(Card.Backup a, Card.Backup b) { return string.CompareOrdinal(a.Folder, b.Folder); }); return l;
  }
  string MakeBackup() {
    try {
      string ch = Channel(File); bool first = !Backups(home).Exists(delegate(Card.Backup x) { return Note(x.Folder)[1] == ch; });
      DateTime now = DateTime.Now; string name = now.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture), dir = Path.Combine(BackupHome(home), name); for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(BackupHome(home), name + " (" + i.ToString("00") + ")");
      Directory.CreateDirectory(dir); string to = Path.Combine(dir, "actionmaps.xml"); Write(to, bytes, delegate { }); if (!Same(ReadAll(to), bytes)) throw new IOException("backup");
      Write(Path.Combine(dir, "files.txt"), Encoding.UTF8.GetBytes((first ? "Original, before your first change, " : "") + (ch.Contains("\\") ? "" : ch + ", ") + now.ToString("MMM d, h:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture) + "\r\n" + ch + "\r\n" + File), delegate { });      // last, so a half-made backup is never used
      return dir;
    } catch (IOException) { } catch (UnauthorizedAccessException) { }
    throw new GameError("The backup couldn’t be made, so nothing in Star Citizen was changed.");
  }
  // Puts the whole file back as it was in a backup, after backing up the one that is there now
  public void Restore(string backup) {
    byte[] b; string ch, from;
    try { var note = Note(backup); ch = note[1]; from = note.Length > 2 ? note[2] : File; b = ReadAll(Path.Combine(backup, "actionmaps.xml")); } catch (Exception) { throw new GameError("This backup couldn’t be read, so nothing was changed."); }
    if (ch != Channel(File)) throw new GameError("This backup is from a different Star Citizen version, so it can’t be put back here.");
    if (!from.Equals(File, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(from)) throw new GameError("This backup is from another Star Citizen folder on this PC, so it can’t be put back here.");
    try { Profile(Raw.GetString(b), b); } catch (GameError) { throw new GameError("This backup is damaged, so nothing was changed."); }
    Check(); if (!Same(b, bytes)) Change(b, MakeBackup());
  }
}
