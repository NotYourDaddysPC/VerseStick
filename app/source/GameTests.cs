using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

// Tests for GameBinds. They work on made-up files in `dir` and never look for a real Star Citizen folder.
static class GameTests {
  static readonly Encoding Raw = Encoding.GetEncoding(28591);
  static void Is(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); }
  const string Radio = "<options type=\"joystick\" instance=\"1\" Product=\"TX15 Joystick  {4F541209-0000-0000-0000-504944564944}\"/>";
  // The game's default joystick buttons, written down separately from the engine's own table
  const string DefaultList = "spaceship_movement/v_strafe_up=9 spaceship_movement/v_strafe_down=10 spaceship_movement/v_afterburner=8 spaceship_movement/v_toggle_landing_system=12 spaceship_movement/v_autoland=12 spaceship_quantum/v_toggle_qdrive_engagement=1 spaceship_scanning/v_inc_scan_focus_level=3 spaceship_scanning/v_dec_scan_focus_level=4 spaceship_mining/v_toggle_mining_laser_fire=1 spaceship_mining/v_toggle_mining_laser_type=2 spaceship_mining/v_increase_mining_throttle=3 spaceship_mining/v_decrease_mining_throttle=4 spaceship_salvage/v_salvage_toggle_fire_focused=1 spaceship_weapons/v_weapon_preset_attack=1 spaceship_weapons/v_weapon_preset_next=1 spaceship_weapons/v_weapon_preset_prev=1 spaceship_missiles/v_weapon_toggle_launch_missile=1 spaceship_missiles/v_weapon_cycle_missile_fwd=2 spaceship_defensive/v_weapon_countermeasure_decoy_launch=3 spaceship_defensive/v_weapon_countermeasure_noise_launch=5 tractor_beam/tractor_beam_increase_distance=3 tractor_beam/tractor_beam_decrease_distance=4 mining/weapon_change_mining_throttle=3 vehicle_general/v_horn=8 vehicle_driver/v_brake=7 vehicle_driver/v_boost=8 spectator/spectate_next_target=1 spectator/spectate_prev_target=2 default/respawn=1 default/retry=1 default/ready=1 default/ui_select=1 default/ui_secondary_select=2 default/ui_hide_hint=2 default/flashui_return=2 default/flashui_backspace=3 default/flashui_kp_2=7 default/flashui_kp_3=4 default/flashui_kp_4=5 default/flashui_kp_7=6 player_choice/pc_interaction_mode=6 player_choice/pc_select=1 player_choice/pc_focus=7";
  static Dictionary<string, int> defaults;
  static string dir, home, file; static int folders; public static int Seed = 7, Runs = 500;

  static string A(string name, params string[] inputs) { var b = new StringBuilder("   <action name=\"" + name + "\">\r\n"); foreach (string i in inputs) b.Append("    <rebind input=\"" + i + "\"/>\r\n"); return b + "   </action>\r\n"; }
  static string M(string name, params string[] actions) { return "  <actionmap name=\"" + name + "\">\r\n" + string.Join("", actions) + "  </actionmap>\r\n"; }
  static string Doc(params string[] maps) { return "<ActionMaps>\r\n <ActionProfiles version=\"1\" optionsVersion=\"2\" rebindVersion=\"2\" profileName=\"default\">\r\n  " + Radio + "\r\n  <modifiers />\r\n" + string.Join("", maps) + " </ActionProfiles>\r\n</ActionMaps>\r\n"; }
  // Set up the way the radio expects it
  static readonly string Set = Doc(
    M("seat_general", A("v_operator_mode_cycle_forward", "js1_button6"), A("v_toggle_missile_mode", "js1_button5")), M("spaceship_general", A("v_flightready", "js1_button8")),
    M("spaceship_movement", A("v_afterburner", "js1_button2"), A("v_atc_request", "js1_button7"), A("v_autoland", "js1_ "), A("v_ifcs_vector_decoupling_toggle", "kb1_c", "js1_button4", "gp1_a"), A("v_roll", "js1_x"), A("v_space_brake", "js1_button3"),
      A("v_strafe_down", "js1_ "), A("v_strafe_up", "js1_ "), A("v_toggle_jump_request", "js1_button7"), A("v_toggle_landing_system", "js1_ ")),
    M("spaceship_targeting_advanced", A("v_target_cycle_hostile_fwd", "js1_button12"), A("v_target_under_reticle", "js1_button11")),
    M("spaceship_scanning", A("v_dec_scan_focus_level", "js1_ "), A("v_inc_scan_focus_level", "js1_ "), A("v_scanning_trigger_scan", "js1_button1")),
    M("spaceship_mining", A("v_decrease_mining_throttle", "js1_ "), A("v_increase_mining_throttle", "js1_ "), A("v_toggle_mining_laser_type", "js1_ ")),
    M("spaceship_weapons", A("v_weapon_preset_next", "js1_ "), A("v_weapon_preset_prev", "js1_ ")), M("spaceship_missiles", A("v_weapon_cycle_missile_fwd", "js1_ ")),
    M("spaceship_defensive", A("v_weapon_countermeasure_decoy_launch", "js1_button9"), A("v_weapon_countermeasure_noise_launch", "js1_button10")),
    M("vehicle_general", A("v_horn", "js1_ ")), M("vehicle_driver", A("v_boost", "js1_button2"), A("v_brake", "js1_button3")));
  static readonly string Fresh = Doc();

  static GameBinds Open(string text) { file = Path.Combine(dir, "f" + ++folders, "actionmaps.xml"); Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllBytes(file, Raw.GetBytes(text)); return new GameBinds(file, home); }
  static string Now { get { return Raw.GetString(File.ReadAllBytes(file)); } }
  static GameAction Act(string id) { var a = Actions.Find(id); Is(a != null, "catalog has " + id); return a; }
  static Dictionary<int, GameAction> Want(params object[] p) { var d = new Dictionary<int, GameAction>(); for (int i = 0; i < p.Length; i += 2) d[(int)p[i]] = p[i + 1] == null ? null : Act((string)p[i + 1]); return d; }
  static string Fails(Action a) { try { a(); } catch (GameError e) { return e.Message; } throw new Exception("FAILED: expected a refusal"); }
  static string OnText(GameBinds g, int n) { var l = g.ActionsOn(n); l.Sort(StringComparer.Ordinal); return string.Join(" ", l.ToArray()); }

  // ---- the simple model: a list of inputs per "map/action", read with Windows' own XML reader ----
  static Dictionary<string, List<string>> Read(string t) {
    var x = new XmlDocument(); x.Load(new MemoryStream(Raw.GetBytes(t))); var d = new Dictionary<string, List<string>>();
    foreach (XmlElement r in x.SelectNodes("//actionmap/action/rebind")) { var a = (XmlElement)r.ParentNode; string k = ((XmlElement)a.ParentNode).GetAttribute("name") + "/" + a.GetAttribute("name"); if (!d.ContainsKey(k)) d[k] = new List<string>(); d[k].Add(r.GetAttribute("input")); }
    return d;
  }
  static bool AnyStick(Dictionary<string, List<string>> d, string k) { return d.ContainsKey(k) && d[k].Exists(delegate(string s) { return Regex.IsMatch(s, "^js[0-9]_"); }); }
  // Everything that works on a button, menus included
  static SortedSet<string> Does(Dictionary<string, List<string>> d, int n) {
    var s = new SortedSet<string>(StringComparer.Ordinal); foreach (var k in d) if (k.Value.Contains("js1_button" + n)) s.Add(k.Key); foreach (var k in defaults) if (k.Value == n && !AnyStick(d, k.Key)) s.Add(k.Key); return s;
  }
  static bool Known(string pair) { return Actions.ByGame(pair.Split('/')[1]) != null; }
  static string AllBinds(string t, bool listed) { var d = Read(t); var b = new StringBuilder(); for (int n = 1; n <= 40; n++) foreach (string s in Does(d, n)) if (Known(s) == listed) b.Append(n + " " + s + "\n"); return b.ToString(); }
  static void Clear(Dictionary<string, List<string>> d, string k, string input, bool any) {
    if (!d.ContainsKey(k)) d[k] = new List<string>(); int at = d[k].FindIndex(delegate(string s) { return any ? s.StartsWith("js1_") : s == input; });
    d[k].RemoveAll(delegate(string s) { return any ? s.StartsWith("js1_") : s == input; }); if (at < 0) at = d[k].Count; bool more = d[k].Exists(delegate(string s) { return s.StartsWith("js1_"); });
    if (any) d[k].Insert(at, input); else if (!more && HasDefault(k)) d[k].Insert(at, "js1_ "); if (d[k].Count == 0) d.Remove(k);
  }
  static bool HasDefault(string k) { return defaults.ContainsKey(k) || Regex.IsMatch(k, "/(v_view_yaw|v_view_pitch|v_pitch|v_yaw|v_roll|v_strafe_left|v_strafe_right|v_move)$"); }
  static HashSet<string> Model(Dictionary<string, List<string>> d, Dictionary<int, GameAction> want) {
    var touched = new HashSet<string>(); var to = new Dictionary<string, int>(); var before = new Dictionary<int, SortedSet<string>>();
    foreach (var w in want) if (w.Value != null) foreach (var a in Actions.Job(w.Value)) foreach (string m in a.Maps) if (a == w.Value || !to.ContainsKey(m + "/" + a.Action)) to[m + "/" + a.Action] = w.Key;
    foreach (var w in want) before[w.Key] = Does(d, w.Key);
    foreach (var w in new SortedDictionary<int, GameAction>(want)) {
      int n = w.Key; if (w.Value != null) {      // already doing exactly this job: hands off
        var names = new HashSet<string>(); foreach (string s in before[n]) if (Known(s)) names.Add(s.Split('/')[1]); GameAction best = null; double top = 0;
        foreach (var a in Actions.All) { var job = new HashSet<string>(); foreach (var j in Actions.Job(a)) job.Add(j.Action); var and = new HashSet<string>(job); and.IntersectWith(names); if (and.Count == 0) continue; var or = new HashSet<string>(job); or.UnionWith(names); double sc = (double)and.Count / or.Count + (names.Contains(a.Action) ? 1e-6 : 0); if (sc > top) { top = sc; best = a; } }
        bool all = best == w.Value; foreach (var x in to) if (x.Value == n) { if (!before[n].Contains(x.Key)) all = false; foreach (var o in before) if (o.Key != n && o.Value.Contains(x.Key)) all = false; } if (all) continue;
        foreach (string s in new[] { "spaceship_movement/v_strafe_up", "spaceship_movement/v_strafe_down" }) if (defaults[s] == n && !AnyStick(d, s)) { Clear(d, s, "js1_ ", true); touched.Add(s); }
      }
      foreach (string s in before[n]) if (Known(s) && !to.ContainsKey(s)) { touched.Add(s); if (d.ContainsKey(s) && d[s].Contains("js1_button" + n)) Clear(d, s, "js1_button" + n, false); else Clear(d, s, "js1_ ", true); }
      foreach (var x in to) if (x.Value == n) { touched.Add(x.Key); Clear(d, x.Key, "js1_button" + n, true); }
    }
    return touched;
  }
  static string Show(Dictionary<string, List<string>> d) { var l = new List<string>(); foreach (var k in d) l.Add(k.Key + " = " + string.Join(" | ", k.Value.ToArray())); l.Sort(StringComparer.Ordinal); return string.Join("\n", l.ToArray()); }
  // The file without the actions that were asked for, and without sections that leaves empty
  static string Rest(string t, HashSet<string> touched) {
    t = Regex.Replace(t, "<!--[\\s\\S]*?-->", delegate(Match m) { return m.Value.Replace('<', '('); });
    return Regex.Replace(t, "(?:\r?\n[ \t]*)?<actionmap name=\"(\\w+)\"(?:/>|>([\\s\\S]*?)(\\s*)</actionmap>)", delegate(Match m) {
      string body = Regex.Replace(m.Groups[2].Value, "(?:\r?\n[ \t]*)?<action name=\"(\\w+)\"(?:/>|>[\\s\\S]*?</action>)", delegate(Match a) { return touched.Contains(m.Groups[1].Value + "/" + a.Groups[1].Value) ? "" : a.Value; });
      return body.Trim().Length == 0 ? "" : "\n<map " + m.Groups[1].Value + ">" + body + m.Groups[3].Value + "</map>"; });
  }

  static int Compare(string text, Dictionary<int, GameAction> want, string what) {
    var g = Open(text); var d = Read(text); var touched = Model(d, want); var plan = g.Preview(want); string b = g.Apply(want), after = Now;
    Is(Show(Read(after)) == Show(d), what + ": same as the model\n--- want\n" + Show(d) + "\n--- got\n" + Show(Read(after))); Is(Rest(after, touched) == Rest(text, touched), what + ": nothing else changed"); Is((b == null) == (after == text), what + ": backup only when written"); Is((plan.Count == 0) == (after == text), what + ": preview says so");
    if (text.Contains("\r\n") ? Regex.IsMatch(after, "(?<!\r)\n") : after.Contains("\r")) Is(false, what + ": line endings");
    Is(AllBinds(after, false).Replace("9 spaceship_movement/v_strafe_up\n", "").Replace("10 spaceship_movement/v_strafe_down\n", "") == AllBinds(text, false).Replace("9 spaceship_movement/v_strafe_up\n", "").Replace("10 spaceship_movement/v_strafe_down\n", ""), what + ": unlisted actions untouched");
    var again = new GameBinds(file, home); Is(again.Apply(want) == null && g.Apply(want) == null && again.Preview(want).Count == 0 && Now == after, what + ": twice is the same as once"); return b == null ? 0 : 1;
  }

  // sample: a real actionmaps.xml to try as well, or null. more: only extra random edits, so two halves can run side by side
  public static void Run(string folder, TextWriter log, string sample, bool more = false) {
    dir = Path.Combine(Path.GetFullPath(folder), "game"); if (Directory.Exists(dir)) Directory.Delete(dir, true); home = Path.Combine(dir, "home"); Directory.CreateDirectory(home); folders = 0;
    defaults = new Dictionary<string, int>(); foreach (string s in DefaultList.Split(' ')) defaults[s.Split('=')[0]] = int.Parse(s.Split('=')[1]);
    var running = GameBinds.GameRunning; var drives = GameBinds.Drives; var logs = GameBinds.LauncherLogs; GameBinds.GameRunning = delegate { return false; };
    try { if (more) { Random(log); log.WriteLine("GAME PASS"); return; } Edits(log); Jobs(Set, "standard file", log); if (sample != null) Jobs(Raw.GetString(File.ReadAllBytes(sample)), "real file", log); FreshPlayer(log); Trouble(log); Backups(log); Find(log); Random(log); log.WriteLine("GAME PASS"); }
    finally { GameBinds.GameRunning = running; GameBinds.Drives = drives; GameBinds.LauncherLogs = logs; GameBinds.BeforeWrite = delegate { }; }
  }

  static void Edits(TextWriter log) {
    // The exact text after an edit. Decoupling keeps its keyboard and gamepad entries.
    var g = Open(Set); g.Apply(Want(4, "v_ifcs_speed_limiter_toggle"));
    Is(Now == Set.Replace("    <rebind input=\"js1_button4\"/>\r\n", "").Replace("   <action name=\"v_toggle_landing_system\">\r\n    <rebind input=\"js1_ \"/>\r\n   </action>\r\n", "$&").Replace("$&", A("v_toggle_landing_system", "js1_ ") + A("v_ifcs_speed_limiter_toggle", "js1_button4")), "exact text of one edit");
    g = Open(Set); g.Apply(Want(6, null)); Is(Now == Set.Replace(A("v_operator_mode_cycle_forward", "js1_button6"), ""), "unbind without a default removes the entry");
    g = Open(Set); g.Apply(Want(9, null)); Is(Now == Set.Replace("js1_button9", "js1_ "), "unbind with a default leaves a blank");
    g = Open(Set); g.Apply(Want(8, null)); Is(Now == Set.Replace(M("spaceship_general", A("v_flightready", "js1_button8")), ""), "an emptied section goes");
    g = Open(Set); g.Apply(Want(4, "v_lights")); Is(Now == Set.Replace("    <rebind input=\"js1_button4\"/>\r\n", "").Replace(" </ActionProfiles>", M("lights_controller", A("v_lights", "js1_button4")) + " </ActionProfiles>"), "a missing section is made");
    g = Open(Set); g.Apply(Want(11, "v_target_cycle_hostile_fwd", 12, "v_target_under_reticle")); Is(Now == Set.Replace("button11", "x").Replace("button12", "button11").Replace("js1_x\"/>\r\n   </action>\r\n  </actionmap>", "js1_button12\"/>\r\n   </action>\r\n  </actionmap>"), "swap in one go changes two numbers");
    // Line endings, encodings and layouts
    string name = Encoding.GetEncoding(28591).GetString(Encoding.UTF8.GetBytes("Žluťoučký ジョイ")), odd = Set.Replace("<modifiers />", "<options type=\"joystick\" instance=\"2\" Product=\"" + name + "\"/>\r\n  <!-- <actionmap name=\"x\"> > -->\r\n  <modifiers />");
    string bom = "\u00EF\u00BB\u00BF"; int n = 0;
    foreach (string t in new[] { odd, odd.Replace("\r", ""), bom + odd, bom + odd.Replace("\r", ""), bom + "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" + odd, Regex.Replace(odd, "\r\n *", ""), odd.TrimEnd(), odd.Replace("\"", "'"), odd.Replace("  ", "\t") }) foreach (var w in new[] { Want(4, "v_lights", 5, null), Want(11, "v_afterburner", 2, "v_target_under_reticle"), Want(1, "v_eject") }) {
      var h = Open(t); string b = h.Apply(w); Is(b != null && Now.StartsWith(bom) == t.StartsWith(bom) && Now.Contains(name) && Now.Contains("-->") && new GameBinds(file, home).Apply(w) == null, "layout " + n); if (!t.Contains("'")) Compare(t, w, "layout " + n); n++; }
    // Extras on an entry, single-tag sections, other sticks, combinations
    string x = Doc(M("seat_general", "   <action name=\"v_eject\">\r\n    <rebind input=\"js1_button20\" multiTap=\"2\"/>\r\n    <rebind input=\"js2_button4\"/>\r\n   </action>\r\n", "   <action name=\"v_toggle_guns_mode\"/>\r\n"), "  <actionmap name=\"lights_controller\"/>\r\n", M("spaceship_movement", A("v_atc_request", "js1_button4+button5"), "   <action name=\"v_vtol_toggle\"/>\r\n")).Replace("    <rebind input=\"js1_button20\" multiTap", "    <rebind input=\"js1_button20\" multiTap");
    Compare(x, Want(4, "v_eject"), "double tap"); Is(Now.Contains("<rebind input=\"js1_button4\"/>\r\n    <rebind input=\"js2_button4\"/>") && Now.Contains("js1_button4+button5"), "double tap becomes a plain press, stick 2 and combinations stay"); Compare(x, Want(4, "v_lights", 5, "v_vtol_toggle"), "single tags");
    Is(Now.Contains("  <actionmap name=\"lights_controller\">\r\n   <action name=\"v_lights\">\r\n    <rebind input=\"js1_button4\"/>\r\n   </action>\r\n  </actionmap>\r\n"), "single tag opened up");
    // One action on two buttons at once: it ends up only where it was asked for
    string two = Doc(M("lights_controller", A("v_lights", "js1_button28", "js1_button29"))); Compare(two, Want(28, "v_lights"), "two buttons, one picked"); Is(Now == two, "already there"); Compare(two, Want(28, "v_lights", 29, "v_eject"), "two buttons, both picked"); Is(OnText(new GameBinds(file, home), 29) == "v_eject", "gone from the other");
    log.WriteLine("edits: exact text, " + n + " layouts and encodings");
  }

  static void Jobs(string text, string what, TextWriter log) {
    string fire = "v_weapon_preset_attack"; var g = Open(text); string all = AllBinds(text, true), menus = AllBinds(text, false);
    Is(g.RadioIsJs1 && g.JobOn(1).Id == fire && g.JobOn(2).Id == "v_afterburner" && g.JobOn(3).Id == "v_space_brake" && g.JobOn(7).Id == "v_atc_request" && g.JobOn(9).Id == "v_weapon_countermeasure_decoy_launch" && g.JobOn(31) == null, what + ": jobs recognised");
    Is(g.ActionsOn(1).Count == 6 && g.ActionsOn(1).Contains("v_toggle_qdrive_engagement") && !g.ActionsOn(1).Contains("ui_select"), what + ": defaults count, menus don't");
    for (int n = 1; n <= 12; n++) { var j = g.JobOn(n); Is(j != null && g.Preview(new Dictionary<int, GameAction> { { n, j } }).Count == 0, what + ": picking the job button " + n + " has"); }
    // Fire / QT away and back
    var p = g.Preview(Want(5, fire, 1, "v_toggle_missile_mode")); Is(p.Count == 2 && p[1] == "“" + Act(fire).Label + "” goes on game button 5 and leaves game button 1.", what + ": preview\n" + string.Join("\n", p.ToArray()));
    string b1 = g.Apply(Want(5, fire, 1, "v_toggle_missile_mode")); Is(OnText(g, 1) == "v_toggle_missile_mode" && g.ActionsOn(5).Count == 6 && g.JobOn(5).Id == fire, what + ": Fire / QT moved whole"); Is(AllBinds(Now, false) == menus, what + ": menus untouched");
    foreach (string s in Does(Read(Now), 1)) Is(!Known(s) || s.EndsWith("/v_toggle_missile_mode"), what + ": no default left on button 1");
    g.Apply(Want(1, fire, 5, "v_toggle_missile_mode")); Is(AllBinds(Now, true) == all && AllBinds(Now, false) == menus, what + ": Fire / QT back, every button does what it did"); g.Restore(b1); Is(Now == text, what + ": every byte back");
    // Boost takes ground boost along
    g.Apply(Want(4, "v_afterburner", 2, "v_ifcs_vector_decoupling_toggle")); Is(OnText(g, 4) == "v_afterburner v_boost" && OnText(g, 2) == "v_ifcs_vector_decoupling_toggle", what + ": Boost takes ground boost along");
    // Something else on button 1 leaves nothing of the old trigger there
    g = Open(text); p = g.Preview(Want(1, "v_eject")); Is(p.Count == 2 && p[1] == "“" + Act(fire).Label + "” comes off game button 1.", what + ": one sentence for the whole job"); g.Apply(Want(1, "v_eject")); Is(OnText(g, 1) == "v_eject" && AllBinds(Now, false) == menus, what + ": button 1 is only Eject"); Is(!Now.Contains("ui_select") || text.Contains("ui_select"), what + ": ui_select never written");
    // An action picked for itself wins over the same one inside another job; the same job twice is refused
    g = Open(text); g.Apply(Want(1, fire, 4, "v_scanning_trigger_scan")); Is(OnText(g, 4) == "v_scanning_trigger_scan" && g.ActionsOn(1).Count == 5 && g.JobOn(1).Id == fire && g.Apply(Want(1, fire, 4, "v_scanning_trigger_scan")) == null, what + ": Scan on its own button");
    string was = Now; Is(Fails(delegate { g.Apply(Want(1, fire, 2, fire)); }).Contains("one control") && Fails(delegate { g.Apply(Want(27, "v_eject")); }).Contains("27") && Fails(delegate { g.Preview(Want(27, null)); }).Contains("27") && Now == was, what + ": refused");
    log.WriteLine("jobs: " + what);
  }

  static void FreshPlayer(TextWriter log) {
    var g = Open(Fresh); Is(g.RadioIsJs1 && g.ActionsOn(1).Count == 7 && g.JobOn(1).Id == "v_weapon_preset_attack" && OnText(g, 9) == "" && g.JobOn(9) == null && OnText(g, 8) == "v_afterburner v_boost v_horn", "fresh player: the game's defaults");
    Is(g.ActionsOn(4).Count == 2 && !g.ActionsOn(4).Contains("tractor_beam_decrease_distance"), "fresh player: only listed");
    var p = g.Preview(Want(9, "v_weapon_countermeasure_decoy_launch")); Is(p.Count == 2 && p[0].EndsWith("goes on game button 9 and leaves game button 3.") && p[1].Contains("“Strafe up” comes off game button 9"), "fresh player: preview says strafe goes\n" + string.Join("\n", p.ToArray()));
    g.Apply(Want(9, "v_weapon_countermeasure_decoy_launch")); Is(Now == Fresh.Replace("  <modifiers />\r\n", "  <modifiers />\r\n" + M("spaceship_movement", A("v_strafe_up", "js1_ ")) + M("spaceship_defensive", A("v_weapon_countermeasure_decoy_launch", "js1_button9"))), "fresh player: exact text");
    g = Open(Fresh); Is(g.Apply(Want(9, null)) == null && Now == Fresh, "nothing listed on 9, so emptying it changes nothing"); g.Apply(Want(3, null)); Is(OnText(g, 3) == "" && Does(Read(Now), 3).Contains("tractor_beam/tractor_beam_increase_distance"), "fresh player: only listed defaults blanked");
    // Strafe the player bound by hand isn't a default and stays; the preview says what else is on the button
    string own = Doc(M("spaceship_movement", A("v_strafe_up", "js1_button9"))); g = Open(own); p = g.Preview(Want(9, "v_eject")); g.Apply(Want(9, "v_eject")); Is(p.Count == 2 && p[1].Contains("“strafe up” stays on game button 9 too") && Does(Read(Now), 9).Contains("spaceship_movement/v_strafe_up"), "own strafe stays");
    // Everything the radio needs, onto a fresh file at once
    var full = Want(2, "v_afterburner", 1, "v_weapon_preset_attack", 9, "v_weapon_countermeasure_decoy_launch", 10, "v_weapon_countermeasure_noise_launch", 11, "v_target_under_reticle", 12, "v_target_cycle_hostile_fwd", 3, "v_space_brake", 4, "v_ifcs_vector_decoupling_toggle", 5, "v_toggle_missile_mode", 6, "v_operator_mode_cycle_forward", 7, "v_atc_request", 8, "v_flightready", 26, "v_view_cycle_fwd", 28, "v_toggle_scan_mode", 29, "v_lights");
    foreach (string t in new[] { Fresh, Fresh.Replace("\r", ""), Regex.Replace(Fresh, "\r\n *", ""), Set }) { Compare(t, full, "whole radio"); g = new GameBinds(file, home); foreach (var w in full) Is(g.JobOn(w.Key) == w.Value, "whole radio: button " + w.Key); }
    int n = 0; foreach (var a in Actions.All) foreach (string t in new[] { Fresh, Set }) { Compare(t, new Dictionary<int, GameAction> { { 1 + n % 12, a } }, a.Id); n++; } log.WriteLine("fresh player, and each of " + Actions.All.Count + " catalog actions on both files");
  }

  static void Refused(string text, string why) { string home2 = Path.Combine(dir, "none"); string m = Fails(delegate { var g = Open(text); var h = new GameBinds(file, home2); h.Apply(Want(4, "v_lights")); }); Is(m.Contains(why) && Now == text && !Directory.Exists(home2), "refused, " + why + ": " + m); }
  static void Trouble(TextWriter log) {
    Refused("", "damaged"); Refused(Set.Substring(0, Set.Length / 2), "damaged"); Refused(Set.Replace("</ActionMaps>", ""), "damaged"); Refused(Set.Replace("<modifiers />", "<modifiers a=b/>"), "damaged"); Refused("<!DOCTYPE a [<!ENTITY b \"c\">]>" + Set, "damaged"); Refused(Set + "x", "damaged"); Refused(Set.Replace("js1_button4\"", "\u00FF\""), "damaged");
    int p = Set.IndexOf(" <ActionProfiles"), q = Set.IndexOf("</ActionMaps>"); Refused(Set.Insert(q, Set.Substring(p, q - p)), "more than one profile"); Refused("<ActionMaps/>", "form this app knows"); Refused(Set.Replace("ActionMaps", "Other"), "form this app knows");
    Refused(Set.Replace("spaceship_missiles", "spaceship_weapons"), "form this app knows"); Refused(Encoding.GetEncoding(28591).GetString(Encoding.Unicode.GetPreamble()) + Raw.GetString(Encoding.Unicode.GetBytes(Set)), "form this app knows");
    foreach (string bad in new[] { Set.Replace("instance=\"1\" Product=\"TX15", "instance=\"2\" Product=\"TX15"), Set.Replace("4F541209", "12345678"), Set.Replace(Radio, ""), Set.Replace(Radio, Radio + Radio.Replace("instance=\"1\"", "instance=\"2\"")) }) { Is(!Open(bad).RadioIsJs1, "not joystick 1"); Refused(bad, "isn’t joystick 1"); }
    // Game running: at the start, and starting while the app writes
    var w = Want(4, "v_lights"); var g = Open(Set); GameBinds.GameRunning = delegate { return true; }; string none = Path.Combine(dir, "none"); var early = new GameBinds(file, none); Is(early.ActionsOn(4).Count == 1 && early.Preview(w).Count == 2, "reading while the game runs is fine");
    Is(Fails(delegate { early.Apply(w); }).Contains("is running") && Now == Set && !Directory.Exists(none), "running"); int asked = 0; GameBinds.GameRunning = delegate { return ++asked > 1; }; Is(Fails(delegate { g.Apply(w); }).Contains("is running") && Now == Set && Clean(), "started half way"); GameBinds.GameRunning = delegate { return false; };
    // Changed since reading: before, and while the app writes
    File.WriteAllText(file, Set + " "); Is(Fails(delegate { g.Apply(w); }).Contains("changed since") && Now == Set + " ", "changed since reading");
    g = Open(Set); GameBinds.BeforeWrite = delegate(string s) { if (s == file + " (rename)") File.WriteAllText(file, Set + "  "); }; Is(Fails(delegate { g.Apply(w); }).Contains("changed since") && Now == Set + "  " && Clean(), "changed while writing: the newer file wins"); GameBinds.BeforeWrite = delegate { };
    g = Open(Set); File.SetAttributes(file, FileAttributes.ReadOnly); Is(Fails(delegate { g.Apply(w); }).Contains("read-only") && Now == Set, "read-only"); File.SetAttributes(file, FileAttributes.Normal);
    g = Open(Set); File.Delete(file); Is(Fails(delegate { g.Apply(w); }).Contains("couldn’t be read") && !File.Exists(file), "gone"); Is(Fails(delegate { new GameBinds(file, home); }).Contains("couldn’t be read"), "no file");
    g = Open(Set); using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) Is(Fails(delegate { g.Apply(w); }).Contains("couldn’t be written") && Clean(), "held open by another program"); Is(Now == Set, "still the old file");
    // Every moment a write can fail
    int cuts = 0; for (int cut = 1; ; cut++) {
      g = Open(Set); int n = 0; string msg = null; GameBinds.BeforeWrite = delegate { if (++n == cut) throw new IOException("disk"); }; try { g.Apply(w); } catch (GameError e) { msg = e.Message; } GameBinds.BeforeWrite = delegate { }; if (msg == null) break; cuts++;
      Is(Now == Set && Clean() && (msg.Contains("backup") || msg.Contains("nothing in Star Citizen changed") || msg.Contains("old file back")), "cut " + cut + ": " + msg); Is(g.Apply(w) != null && Now != Set, "works the next time"); }
    Is(cuts == 7, "all seven moments: " + cuts);
    // The new file arrives damaged: the old one comes back. If the game starts just then, it isn't written, and the message names the backup.
    g = Open(Set); bool hit = false; GameBinds.BeforeWrite = delegate(string s) { if (s == file + " (check)" && !hit) { hit = true; File.WriteAllText(file, "junk"); } }; Is(Fails(delegate { g.Apply(w); }).Contains("old file back") && Now == Set && Clean(), "damaged on the way");
    hit = false; GameBinds.GameRunning = delegate { return hit; }; string told = Fails(delegate { g.Apply(w); }); Is(told.Contains("copy of it is in") && Now == "junk" && Clean(), "not while the game runs"); GameBinds.GameRunning = delegate { return false; }; GameBinds.BeforeWrite = delegate { };
    var l = GameBinds.Backups(home); Is(told.Contains(l[l.Count - 1].Folder) && File.ReadAllText(Path.Combine(l[l.Count - 1].Folder, "actionmaps.xml")) == Set, "the named backup is right"); log.WriteLine("trouble: refusals, " + cuts + " failed writes");
  }
  static bool Clean() { return Directory.GetFiles(Path.GetDirectoryName(file)).Length == 1; }

  static void Backups(TextWriter log) {
    string keep = home; home = Path.Combine(dir, "home2"); Is(GameBinds.Backups(home).Count == 0, "no backups yet"); string live = Path.Combine(dir, @"LIVE\user\client\0"), ptu = Path.Combine(dir, @"PTU\user\client\0"); foreach (string d in new[] { live, ptu }) { Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "actionmaps.xml"), Set); }
    file = Path.Combine(live, "actionmaps.xml"); var g = new GameBinds(file, home); string a = g.Apply(Want(4, "v_lights")), one = Now, b = g.Apply(Want(5, "v_eject")), two = Now; var l = GameBinds.Backups(home); Is(l.Count == 2 && l[0].Folder == a && l[1].Folder == b && l[0].Title.StartsWith("Original, before your first change, LIVE, ") && l[1].Title.StartsWith("LIVE, "), "two backups");
    Is(Card.Backups(home).Count == 0, "kept apart from the radio's"); g.Restore(a); Is(Now == Set && OnText(g, 4) == "v_ifcs_vector_decoupling_toggle" && GameBinds.Backups(home).Count == 3, "restore"); g.Restore(a); Is(GameBinds.Backups(home).Count == 3, "restoring the same thing does nothing"); g.Restore(b); Is(Now == one, "restore the second"); g.Restore(GameBinds.Backups(home)[2].Folder); Is(Now == two, "undo a restore");
    var other = new GameBinds(Path.Combine(ptu, "actionmaps.xml"), home); Is(Fails(delegate { other.Restore(a); }).Contains("different Star Citizen version"), "not into another version"); Is(GameBinds.Backups(home).Count == 5 && other.Apply(Want(4, "v_lights")) != null && GameBinds.Backups(home)[5].Title.StartsWith("Original, before your first change, PTU"), "each version has its original");
    GameBinds.GameRunning = delegate { return true; }; Is(Fails(delegate { g.Restore(a); }).Contains("is running") && Now == two, "no restore while running"); GameBinds.GameRunning = delegate { return false; }; GameBinds.BeforeWrite = delegate(string s) { if (s == file + " (check)") { GameBinds.BeforeWrite = delegate { }; throw new IOException("disk"); } }; Is(Fails(delegate { g.Restore(a); }).Contains("old file back") && Now == two, "failed restore");
    File.WriteAllText(Path.Combine(a, "actionmaps.xml"), "<x>"); Is(Fails(delegate { g.Restore(a); }).Contains("damaged") && Fails(delegate { g.Restore(dir); }).Contains("couldn’t be read") && Now == two, "bad backups refused"); home = keep; log.WriteLine("backups");
  }

  static void Find(TextWriter log) {
    string c = Path.Combine(dir, "driveC"), d = Path.Combine(dir, "driveD"); string lg = Path.Combine(dir, "launcher logs"); GameBinds.LauncherLogs = delegate { return lg; }; GameBinds.Drives = delegate { return new List<string> { c, d }; }; Is(GameBinds.FindFiles().Count == 0, "none installed");
    var put = new[] { Path.Combine(c, @"Program Files\Roberts Space Industries\StarCitizen\PTU\user\client\0\Profiles\default\actionmaps.xml"), Path.Combine(d, @"Roberts Space Industries\StarCitizen\LIVE\user\client\0\Profiles\default\actionmaps.xml") };
    foreach (string f in put) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, ""); } var l = GameBinds.FindFiles(); Is(l.Count == 2 && l[0] == put[1] && l[1] == put[0], "found, LIVE first");
    // Installed somewhere unusual: the launcher's log says where, with doubled or single backslashes, any language, while the launcher has it open
    string odd = Path.Combine(dir, "Spiele für Jo", "x y", "StarCitizen"), old = Path.Combine(dir, "gone", "StarCitizen"), mine = Path.Combine(odd, @"LIVE\user\client\0\Profiles\default\actionmaps.xml"), next = Path.Combine(odd, @"NEW-CHANNEL\user\client\0\Profiles\default\actionmaps.xml");
    foreach (string f in new[] { mine, next }) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, ""); } Directory.CreateDirectory(lg); string at = Path.Combine(lg, "log.log");
    foreach (bool twice in new[] { true, false }) {
      Func<string, string> w = delegate(string s) { return twice ? s.Replace("\\", "\\\\") : s; };
      File.WriteAllText(at, "{ \"m\": \"Launching Star Citizen LIVE from (" + w(odd + "\\LIVE") + ")\" }\n" + new string('x', twice ? 5 << 20 : 10) + "\nDeleting " + w(odd + "\\LIVE\\a") + "\nLaunching from (" + w(old + "\\LIVE") + ")\nD:/StarCitizen C:\\StarCitizen\n");
      using (new FileStream(at, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) l = GameBinds.FindFiles();
      Is(l.Count == 4 && l[0] == mine && l[1] == put[1] && l[2] == put[0] && l[3] == next, "launcher's folder first, once\n" + string.Join("\n", l.ToArray())); }
    Directory.Delete(lg, true);
    foreach (string f in new[] { odd, Path.GetDirectoryName(odd), Path.Combine(odd, "LIVE"), Path.Combine(odd, @"LIVE\user\client") }) { l = GameBinds.FindUnder(f); Is(l.Count == 2 && l[0] == mine && l[1] == next, "picked " + f); }
    // the launcher's library folder has the same name as the game's
    string lib = Path.Combine(dir, "lib", "StarCitizen"), twin = Path.Combine(lib, "StarCitizen", "LIVE", GameBinds.Inside); Directory.CreateDirectory(Path.GetDirectoryName(twin)); System.IO.File.WriteAllText(twin, "x"); string lg2 = Path.Combine(dir, "logs2"); Directory.CreateDirectory(lg2);
    System.IO.File.WriteAllText(Path.Combine(lg2, "a.log"), "Launching " + Path.Combine(lib, "StarCitizen", "LIVE").Replace("\\", "\\\\") + "\\\\Bin64"); var before = GameBinds.LauncherLogs; GameBinds.LauncherLogs = delegate { return lg2; }; Is(GameBinds.FindFiles().Contains(twin), "same name twice"); GameBinds.LauncherLogs = before; Directory.Delete(Path.Combine(dir, "lib"), true); Directory.Delete(lg2, true);
    Is(GameBinds.FindUnder(Path.Combine(dir, "nothing here")).Count == 0 && GameBinds.FindUnder(lg).Count == 0, "wrong folder"); log.WriteLine("find");
  }

  static void Random(TextWriter log) {
    var r = new Random(Seed); var pairs = new List<string>(defaults.Keys); foreach (var a in Actions.All) foreach (string m in a.Maps) if (!pairs.Contains(m + "/" + a.Action)) pairs.Add(m + "/" + a.Action); pairs.Add("spaceship_movement/v_unlisted"); pairs.Add("spaceship_hud/v_other"); int wrote = 0;
    string[] others = { "kb1_a", "mo1_mouse1", "gp1_shoulderl+a", "js2_button3", "js1_x", "js1_ ", "js1_button3+button5", "kb1_ " };
    for (int i = 0; i < Runs; i++) {
      var maps = new SortedDictionary<string, List<string>>(StringComparer.Ordinal); var used = new HashSet<string>();
      for (int k = r.Next(0, 60); k > 0; k--) { string p = pairs[r.Next(pairs.Count)]; if (!used.Add(p)) continue; string[] s = p.Split('/'); if (!maps.ContainsKey(s[0])) maps[s[0]] = new List<string>();
        var inputs = new List<string>(); for (int j = r.Next(1, 4); j > 0; j--) { string v = r.Next(3) > 0 ? "js1_button" + r.Next(1, 14) : others[r.Next(others.Length)]; if (!inputs.Contains(v)) inputs.Add(v); } maps[s[0]].Add(A(s[1], inputs.ToArray())); }
      var list = new List<string>(); foreach (var m in maps) { if (r.Next(8) == 0) list.Add("  <!-- note " + r.Next() + " -->\r\n"); list.Add(M(m.Key, m.Value.ToArray())); }
      string t = Doc(list.ToArray()); int look = r.Next(4); if (look == 1) t = t.Replace("\r", ""); if (look == 2) t = Regex.Replace(t, "\r\n *", ""); if (r.Next(3) == 0) t = "\u00EF\u00BB\u00BF" + t;
      var want = new Dictionary<int, GameAction>(); var taken = new HashSet<string>();
      for (int k = r.Next(1, 5); k > 0; k--) { int n = r.Next(1, 14); if (want.ContainsKey(n)) continue; if (r.Next(5) == 0) { want[n] = null; continue; } var a = Actions.All[r.Next(Actions.All.Count)]; if (r.Next(3) == 0) a = Act(new[] { "v_weapon_preset_attack", "v_afterburner", "v_space_brake", "v_atc_request" }[r.Next(4)]); if (taken.Add(a.Id)) want[n] = a; }
      try { wrote += Compare(t, want, "random " + i); } catch (Exception) { File.WriteAllBytes(Path.Combine(dir, "failed.xml"), Raw.GetBytes(t)); foreach (var x in want) log.WriteLine(x.Key + " " + (x.Value == null ? "-" : x.Value.Id)); throw; }
      Directory.Delete(Path.GetDirectoryName(file), true); if (i % 50 == 0) Directory.Delete(home, true);
    }
    log.WriteLine("random: " + Runs + " files against the model, " + wrote + " of them changed");
  }
}
