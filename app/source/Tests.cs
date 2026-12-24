using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Run with:  "Radio HUD.exe" --test logic|files|window|hud <folder for pictures and copies>   It never touches a real radio.
static class Tests {
  static void Is(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); }
  static byte[] Report(double[] ax, params int[] on) {
    var r = new byte[Radio.ReportSize]; uint b = 0;
    for (int i = 0; i < 8; i++) { int v = (int)Math.Round(1024 + (i == 1 ? -ax[i] : ax[i]) * 1024); r[1 + i * 2] = (byte)v; r[2 + i * 2] = (byte)(v >> 8); }
    foreach (int n in on) b |= 1u << (n - 1);
    BitConverter.GetBytes(b).CopyTo(r, 17); r[21] = 78; return r;
  }
  // Follows a stand-in game server and logs every change; the HUD stays off every monitor
  public static int SeatRun(string dir, int port) {
    var log = new StreamWriter(Path.Combine(dir, "seat-result.txt")) { AutoFlush = true }; Hud.Offstage = true;
    var seat = new Seat(Path.Combine(dir, "seat-pass.txt"), port); seat.Start();
    var w = new Hud(new Radio(), new Layout(), new HudSettings(Path.Combine(dir, "seat-settings.txt")), seat);
    string was = ""; int t0 = Environment.TickCount; var t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(50);
    t.Tick += delegate { string s = seat.Now + (w.IsVisible ? " shown" : " hidden"); int ms = Environment.TickCount - t0;
      if (s != was) log.WriteLine((ms / 1000.0).ToString("0.0") + " " + (was = s)); if (ms > 26000) w.Close(); };
    t.Start(); new Application().Run(w); log.WriteLine("END"); log.Close(); return 0;
  }
  static readonly Encoding Raw = Encoding.GetEncoding(28591);
  static string MakeCard(string root) {
    if (Directory.Exists(root)) Directory.Delete(root, true);
    foreach (string d in new[] { "RADIO", "MODELS", @"WIDGETS\SCFlight", @"SCRIPTS\RGBLED" }) Directory.CreateDirectory(Path.Combine(root, d));
    Action<string, string> put = delegate(string f, string s) { File.WriteAllBytes(Path.Combine(root, f), Raw.GetBytes(s)); };
    put(@"RADIO\radio.yml", "x"); put(@"MODELS\model90.yml", Assets.Model); put(@"MODELS\model1.yml", Assets.Model.Replace("\"Star Citizen\"", "\"Other\"")); put(Card.Widget, Assets.OldWidget); put(Card.LightFile, Assets.Light); put(@"WIDGETS\SCFlight\main.luac", "old"); return root;
  }
  static string State(string root) {      // every file and its content
    var f = new List<string>(Directory.GetFiles(root, "*", SearchOption.AllDirectories)); f.Sort(StringComparer.Ordinal); var b = new StringBuilder();
    foreach (string p in f) if (!p.EndsWith(".luac")) b.Append(p.Substring(root.Length) + "\0" + Raw.GetString(File.ReadAllBytes(p)) + "\0"); return b.ToString();
  }
  static Layout Edited() {
    var l = new Layout(); l.Swap("act1", "but1"); l.Swap("act2", "but3"); l.Find("act3").Name = "Zip"; l.Find("but2").Color = "violet"; l.Pow[0].Tag = "1 Guns"; l.Pow[1].Tag = "2 Guns"; l.Switches[1].Pos[0] = "Fly"; l.Switches[1].Color[0] = "lime"; l.Switches[0].Label = "Thr";
    l.Show[1] = false; l.Expo[0] = 40; l.Expo[2] = 0; l.Glow = "red"; l.Bright = 20; return l;
  }
  static void Files(string dir, StreamWriter log) {
    // Layout and model file
    var std = new RadioFiles { Model = Assets.Model, Light = Assets.Light }; var d = Layout.Read(std); Is(d.Changes(new Layout()) == 0, "built-in names match the real model file");
    Is(new Layout().Write(std, d).Same(std), "no change writes nothing"); Is(new Yaml(std.Model).Text == std.Model, "model file survives reading");
    var e = Edited(); var w = e.Write(std, d); Is(Layout.Read(w).Changes(e) == 0, "edits read back"); string[] a = std.Model.Split('\n'), b = w.Model.Split('\n'); Is(a.Length == b.Length, "same line count"); int diff = 0; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) { diff++; Is(b[i].EndsWith("\r") == a[i].EndsWith("\r"), "line ends kept"); }
    log.WriteLine("model lines changed by the big edit: " + diff + " of " + a.Length); File.WriteAllBytes(Path.Combine(dir, "edited-model.yml"), Raw.GetBytes(w.Model)); File.WriteAllBytes(Path.Combine(dir, "edited-layout.lua"), Raw.GetBytes(w.Layout)); File.WriteAllBytes(Path.Combine(dir, "edited-light.lua"), Raw.GetBytes(w.Light));
    var back = new Layout(); back = back.Copy(); var r2 = back.Write(w, Layout.Read(w)); Is(r2.Model == std.Model && r2.Light == std.Light, "undoing every edit gives the original files, except button lights kept to their standard color");
    // Gimbal lights that follow SB, starting from the older light file and from the new one
    foreach (string light in new[] { Assets.OldLight, Assets.Light, Assets.OldLight.Replace("0, 5, 18", "0, 14, 51") }) {
      var f0 = new RadioFiles { Model = std.Model, Light = light }; var l0 = Layout.Read(f0); Is(!l0.GlowModes, "steady at first"); var l1 = l0.Copy(); l1.GlowModes = true; l1.Switches[1].Color = new[] { "red", "pink", "violet" }; l1.Bright = 10; var f1 = l1.Write(f0, l0);
      Is(l1.Changes(l0) >= 2 && f1.Light.Contains("local BY_MODE = true") && f1.Light.Contains("local MODES = { { 25, 0, 0 }, { 25, 0, 12 }, { 12, 0, 25 } }") && Layout.Read(f1).Changes(l1) == 0, "lights follow SB\n" + f1.Light);
      var l2 = l1.Copy(); l2.Switches[1].Color[1] = "lime"; var f2 = l2.Write(f1, l1); Is(f2.Light.Contains("{ 0, 25, 0 }") && !f2.Light.Contains("{ 25, 0, 12 }"), "a new SB color changes the lights too");
      var l3 = l2.Copy(); l3.GlowModes = false; l3.Glow = "teal"; var f3 = l3.Write(f2, l2); Is(f3.Light.Contains("BY_MODE = false") && !Layout.Read(f3).GlowModes && Layout.Read(f3).Glow == "teal", "steady again"); File.WriteAllBytes(Path.Combine(dir, "sb-light.lua"), Raw.GetBytes(f1.Light)); }
    var same = Layout.Read(new RadioFiles { Model = std.Model, Light = Assets.OldLight }); var named2 = same.Copy(); named2.Act[0].Name = "Zoom"; Is(named2.Write(new RadioFiles { Model = std.Model, Light = Assets.OldLight }, same).Light == Assets.OldLight, "an older light file stays as it is until it has to change");
    try { var odd = new RadioFiles { Model = std.Model, Light = Assets.OldLight + "-- mine" }; var o0 = Layout.Read(odd); var o1 = o0.Copy(); o1.GlowModes = true; o1.Write(odd, o0); Is(false, "hand-made light file"); } catch (Unsupported) { }
    foreach (string bad in new[] { "btn_num: 40", "param: 3" }) { string m = std.Model.Replace("btn_num: 8\r", bad.StartsWith("b") ? bad + "\r" : "btn_num: 8\r"); if (bad.StartsWith("p")) { int at = m.IndexOf("btn_num: 8\r"); at = m.LastIndexOf("param:", at); m = m.Substring(0, at) + bad + m.Substring(m.IndexOf('\r', at)); } bool no = false; try { Layout.Read(new RadioFiles { Model = m, Light = std.Light }); } catch (Unsupported) { no = true; } Is(no, "unknown buttons are refused: " + bad); }
    // Camera views: defaults without their rows, edits only touch layout.lua, and the USB channel may be the old or the new kind
    Is(d.View[0].Key == "1 View|In / out|blue|26|False" && d.View[1].Key == "2 View|Saved 1|violet|28|False" && d.View[2].Key == "3 View|Saved 2|teal|29|False" && d.Switches[3].Pos[1] == "Views" && d.Switches[3].Color[1] == "blue", "standard views");
    Is(!d.Swappable().Exists(delegate(Tile t) { return t.Id.StartsWith("view"); }), "views can't be swapped");
    var ve = d.Copy(); ve.View[1].Name = "Tail"; ve.View[1].Tag = "2 Cam"; ve.View[2].Color = "lime"; Is(d.View[1].Name == "Saved 1" && ve.Changes(d) == 2, "a copy is separate"); var vw = ve.Write(std, d);
    Is(vw.Model == std.Model && vw.Light == std.Light && vw.Layout.Contains("{ \"view2\", \"2 Cam\", \"Tail\", \"violet\" },\n") && vw.Layout.Contains("{ \"view3\", \"3 View\", \"Saved 2\", \"lime\" },\n") && Layout.Read(vw).Changes(ve) == 0, "view edits");
    string older = System.Text.RegularExpressions.Regex.Replace(new Layout().ToLua(), "  \\{ \"view.*\n", "").Replace("\"Views\", \"blue\"", "\"-\", \"grey\""); Is(!older.Contains("view"), "older file"); var od = Layout.Read(new RadioFiles { Model = std.Model, Light = std.Light, Layout = older }); Is(od.Changes(d) == 1 && od.Switches[3].Pos[1] == "-", "older layout.lua keeps its own words and gets the standard views");
    foreach (string kind in new[] { "0,0", "1,4" }) { var y25 = new Yaml(std.Model); y25.Set("usbJoystickCh/25/param", kind[0] - '0'); y25.Set("usbJoystickCh/25/btn_num", 24); y25.Set("usbJoystickCh/25/switch_npos", kind[2] - '0'); y25.Set("usbJoystickCh/21/param", kind[0] == '0' ? 1 : 0); Is(Layout.Read(new RadioFiles { Model = y25.Text, Light = std.Light }).Changes(d) == 0, "channels 21 and 25 as " + kind); }
    var but1 = d.Find("but1"); Is(Layout.Effects("but4", but1, "but1").Count == 0 && Layout.Effects("but1", d.Find("but4"), "but4")[0] == "Mode won’t work while SD is in the middle." && Layout.Effects("act6", but1, "but1").Count == 0 && Layout.Effects("but5", d.Act[4], "act5")[0].Contains("while SB is"), "what SB and SD take away");
    var rnd = new Random(5); string[] ids = d.Swappable().ConvertAll(delegate(Tile t) { return t.Id; }).ToArray(); var cur = d; var files = std;
    foreach (string g in Palette.Led.Keys) foreach (bool gm in new[] { false, true }) { var n = cur.Copy(); n.Glow = g; n.Bright = 0; n.GlowModes = gm; Is(Layout.Read(n.Write(files, cur)).Changes(n) == 0, "lights off " + g); }
    foreach (uint k in new uint[] { 0x25, 0x26, 0x21, 0x24 }) Is(!Native.Types(k, false, null) && !Native.Types(k, true, null), "arrow keys type nothing");
    for (int i = 0; i < 300; i++) { var n = cur.Copy(); for (int k = rnd.Next(1, 4); k > 0; k--) n.Swap(ids[rnd.Next(12)], ids[rnd.Next(12)]); n.But[rnd.Next(6)].Color = new List<string>(Palette.Button.Keys)[rnd.Next(11)]; n.Expo[rnd.Next(3)] = rnd.Next(17) * 5; n.Glow = new List<string>(Palette.Led.Keys)[rnd.Next(7)]; n.Bright = rnd.Next(1, 41); files = n.Write(files, cur); cur = Layout.Read(files); Is(cur.Changes(n) == 0, "random edit " + i); }

    // Send, restore and every way of being cut short
    string card = MakeCard(Path.Combine(dir, "card")), home = Path.Combine(dir, "home"); if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(home); string original = State(card);
    Is(Card.LooksLikeRadio(card), "card recognised"); var c = new Card(card, home); Is(!c.HasNewWidget, "old screen recognised"); var sent = c.Send(e, delegate { }); Card.SaveCopy(home, sent); Is(Card.LoadCopy(home).Same(sent), "PC copy"); c = new Card(card, home); Is(c.HasNewWidget && c.Files.Same(sent) && Layout.Read(c.Files).Changes(e) == 0, "card has the edits"); Is(!File.Exists(Path.Combine(card, @"WIDGETS\SCFlight\main.luac")), "old compiled screen removed");
    Is(File.ReadAllText(Path.Combine(card, @"MODELS\model1.yml")).Contains("Other"), "other model untouched"); string after = State(card); Is(Card.Backups(home).Count == 1 && Card.Backups(home)[0].Title.StartsWith("Original"), "original kept");
    c.Restore(Card.Backups(home)[0].Folder, delegate { }); Is(State(card) == original, "restore gives back every byte"); Is(Card.Backups(home).Count == 2, "restore made a backup"); c = new Card(card, home); c.Restore(Card.Backups(home)[1].Folder, delegate { }); Is(State(card) == after, "and forward again");
    foreach (bool gone in new[] { false, true }) { int cuts = 0; for (int cut = 1; ; cut++) {
      MakeCard(card); int n = 0; bool dead = false; Card.BeforeWrite = delegate(string p) { if (!p.StartsWith(card)) return; if (dead && gone || ++n == cut) { dead = true; throw new IOException("unplugged"); } };
      string msg = null; try { new Card(card, home).Send(e, delegate { }); } catch (CardError x) { msg = x.Message; } Card.BeforeWrite = delegate { };
      if (msg == null) { Is(State(card) == after, "a full send"); break; } cuts++;
      if (gone) { Is(msg.Contains("don’t fly") && Card.CutShort(card, home) != null, "told not to fly"); Is(Card.Repair(card, home), "repaired on return"); } else Is(msg.Contains("put your old files back"), "put back at once");
      Is(State(card) == original, "cut at " + cut + " gives back every byte"); Is(Directory.GetFiles(home, "unfinished.txt", SearchOption.AllDirectories).Length == 0, "note cleared"); new Card(card, home).Send(e, delegate { }); Is(State(card) == after, "retry works"); }
      log.WriteLine((gone ? "unplugged" : "write failed") + " at each of " + cuts + " moments: old files always came back"); Is(cuts >= 8, "enough moments"); }
    // Cut off on one radio, then another radio is plugged in: that one must not be touched, and the first is still put right later
    MakeCard(card); int left = 4; bool off = false; Card.BeforeWrite = delegate(string p) { if (p.StartsWith(card) && (off || --left == 0)) { off = true; throw new IOException("unplugged"); } };
    try { new Card(card, home).Send(e, delegate { }); Is(false, "should be cut"); } catch (CardError) { } Card.BeforeWrite = delegate { }; string half = State(card); Is(half != original, "half sent");
    string other = MakeCard(Path.Combine(dir, "card2")), m90 = Path.Combine(other, @"MODELS\model90.yml"); File.Copy(m90, Path.Combine(other, @"MODELS\model91.yml")); File.WriteAllText(m90, Assets.Model.Replace("\"Star Citizen\"", "\"MY HELI\"")); string theirs = State(other);
    Is(!Card.Repair(other, home) && State(other) == theirs, "another radio is left alone"); File.Delete(m90); theirs = State(other); Is(!Card.Repair(other, home) && State(other) == theirs, "also without that model file"); new Card(other, home).Send(e, delegate { }); Is(State(card) == half, "first radio untouched meanwhile");
    Is(Card.Repair(card, home) && State(card) == original && Card.CutShort(card, home) == null, "first radio is still put right"); Directory.Delete(other, true);
    // The first version of this app put its own screen on the radio; backups made then must still work
    foreach (string earlier in new[] { Assets.Widget1, Assets.Widget2 }) {
    MakeCard(card); File.WriteAllBytes(Path.Combine(card, Card.Widget), Raw.GetBytes(earlier)); c = new Card(card, home); Is(!c.HasNewWidget, "first version recognised"); Card.SaveCopy(home, c.Send(e, delegate { })); Is(new Card(card, home).HasNewWidget, "first version updated");
    int last = -1; var all = Card.Backups(home); for (int i = 0; i < all.Count; i++) if (File.Exists(Path.Combine(all[i].Folder, Card.Widget)) && File.ReadAllText(Path.Combine(all[i].Folder, Card.Widget)) == File.ReadAllText(Path.Combine(card, Card.Widget)) == false && Raw.GetString(File.ReadAllBytes(Path.Combine(all[i].Folder, Card.Widget))) == earlier) last = i;
    Is(last >= 0, "backup of the first version"); new Card(card, home).Restore(all[last].Folder, delegate { }); c = new Card(card, home); Is(!c.HasNewWidget, "restored first version still opens"); c.Send(e, delegate { }); Is(new Card(card, home).HasNewWidget, "and can be sent to again");
    }
    MakeCard(card); File.AppendAllText(Path.Combine(card, Card.Widget), "-- mine"); Refused(card, home, "changed by hand"); MakeCard(card); File.Copy(Path.Combine(card, @"MODELS\model90.yml"), Path.Combine(card, @"MODELS\model7.yml")); Refused(card, home, "more than one"); MakeCard(card); File.Delete(Path.Combine(card, @"MODELS\model90.yml")); Refused(card, home, "doesn’t have");
    log.WriteLine("FILES PASS");
  }
  static void Refused(string card, string home, string why) { string s = State(card), m = ""; try { new Card(card, home); } catch (CardError x) { m = x.Message; } Is(m.Contains(why) && State(card) == s, "refused: " + why); }

  static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
  static void Until(Func<bool> ok, string what) { int t0 = Environment.TickCount; while (!ok()) { Is(Environment.TickCount - t0 < 45000, "waiting for " + what); Pump(50); } }
  static App app; static string pics;
  static void Click(string n) { var b = (ButtonBase)app.Find(n); Is(b != null && b.IsEnabled, "can click " + n); b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump(20); }
  static void Tick(string n) { var c = (CheckBox)app.Find(n); c.IsChecked = c.IsChecked != true; Click(n); }
  static string Texts() { var b = new StringBuilder(); Gather((StackPanel)app.Find("Inspector"), b); return b.ToString(); }
  static void Gather(Panel p, StringBuilder b) { foreach (object o in p.Children) { var t = o as TextBlock; if (t != null) b.Append(t.Text + "\n"); if (o is Panel) Gather((Panel)o, b); } }
  static void Snap(string n) { Pump(60); var root = (FrameworkElement)app.Win.Content; Picture.Save(root, 1104, 880, Path.Combine(pics, n + ".png")); root.InvalidateMeasure(); }
  static void Window(string dir, StreamWriter log) {
    pics = dir; string card = MakeCard(Path.Combine(dir, "ui-card")), home = Path.Combine(dir, "ui-home"); if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(home); string original = State(card); bool plugged = false;
    File.WriteAllText(Path.Combine(home, "hud-settings.txt"), "0 1 536 0"); var set = new HudSettings(Path.Combine(home, "hud-settings.txt")); Is(set.Lift == 536 && set.Size == 100 && set.Corner == 0, "old settings file understood");
    var radio = new Radio(); app = new App(radio, new Seat("", 1), set, home) { FindRadios = delegate { var l = new List<string>(); if (plugged) l.Add(card); return l; } };
    app.Win.WindowStartupLocation = WindowStartupLocation.Manual; app.Win.ShowActivated = false; app.Win.ShowInTaskbar = false; app.Win.Left = -9000; app.Win.Top = 0; app.Win.Width = 1120; app.Win.Height = 920; app.Win.Show(); app.Render(); Pump(200); Snap("w1-controls");
    var name = (TextBox)app.Find("Name"); name.Text = "Zoom"; Is(app.Cur.Act[0].Name == "Zoom" && app.UndoCount == 1, "typing renames"); name.Text = "Zooms"; Is(app.UndoCount == 1, "one undo per edit"); name.Text = "Boost"; Is(app.UndoCount == 0 && app.Cur.Changes(app.Sent) == 0, "typing it back leaves no undo");
    name.Text = "a\"b"; Is(app.Cur.Act[0].Name == "Boost" && name.Text == "Boost", "quotes refused"); name.Text = "WWWWWWWWW"; Is(app.Cur.Act[0].Name == "Boost", "too wide refused"); name.Text = ""; Is(app.Cur.Act[0].Name == "Boost", "never empty");
    app.EndEdit(); Click("color:pink"); Is(app.Cur.Act[0].Color == "pink", "color"); ((ComboBox)app.Find("SwapWith")).SelectedIndex = 6; string note = ((TextBlock)app.Find("SwapNote")).Text; Is(note.Contains("Brake on SE stays on") && note.Contains("Boost won’t work while SB or SD is in the middle"), "swap warnings"); Snap("w2-swap");
    Click("Swap"); Is(app.Cur.Act[0].Button == 3 && app.Cur.But[0].Name == "Boost" && app.Cur.But[0].Hold, "swap"); app.UndoOne(); Is(app.Cur.Act[0].Name == "Boost" && app.Cur.Act[0].Color == "pink", "undo swap"); app.UndoOne(); Is(app.Cur.Changes(app.Sent) == 0 && app.UndoCount == 0, "undo color");
    var sl = (Slider)app.Find("Bright"); sl.Value = 20; sl.Value = 30; Is(app.Cur.Bright == 30 && app.UndoCount == 1, "one undo per slide"); app.UndoOne(); Is(app.Cur.Bright == 7, "undo slide");
    app.SetLayer(1); Is(app.Selected == "act1", "keeps SE"); app.Selected = "pow1"; app.Render(); ((TextBox)app.Find("Group")).Text = "Guns"; Is(app.Cur.Pow[0].Tag == "1 Guns" && app.Cur.Pow[1].Tag == "2 Guns", "group renames both"); Snap("w3-power"); app.UndoOne(); app.SetLayer(2); Is(app.Selected == "but1", "back to button 1"); app.Selected = "sb"; app.Render(); Snap("w4-switch"); app.SetLayer(0);
    // SD middle: buttons 1 to 3 become the camera views, whatever SB is
    app.Selected = "but2"; app.Render(); Tick("Views1"); Is(app.Selected == "view2" && ((CheckBox)app.Find("Views2")).IsChecked == true, "button 2 becomes view 2"); Snap("w12-views"); ((TextBox)app.Find("Name")).Text = "Tail"; Is(app.Cur.View[1].Name == "Tail" && app.UndoCount == 1, "view renamed"); app.EndEdit(); ((TextBox)app.Find("Group")).Text = "Cam"; Is(app.Cur.View[0].Tag == "1 Cam" && app.Cur.View[2].Tag == "3 Cam", "group renames all three"); app.EndEdit(); Click("color:lime"); Is(app.Cur.View[1].Color == "lime", "view color"); Is(Texts().Contains("Game button 28, one tap per press") && Texts().Contains("not swapped"), "view text");
    app.SetLayer(1); Is(app.Selected == "view2", "SB doesn't matter to the views"); Snap("w13-views-power"); Tick("Views1"); Is(app.Selected == "pow2", "back to power"); Tick("Views1"); app.Selected = "pow5"; app.Render(); app.SetLayer(0); Is(app.Selected == "but5", "buttons 4 to 6 follow SB");
    app.SetLayer(0); int steps = app.UndoCount; Tick("GlowSB"); Is(app.Cur.GlowModes && app.UndoCount == steps + 1 && ((TextBlock)app.Find("GlowNote")).Text.Contains("each use their own screen color") && ((WrapPanel)app.Find("GlowColors")).Visibility == Visibility.Collapsed, "lights follow SB");
    Is(App.TooEarly(false, true, true, false) && App.TooEarly(true, false, true, true) && !App.TooEarly(true, false, false, true) && !App.TooEarly(false, true, true, true) && !App.TooEarly(false, true, false, false) && !App.TooEarly(false, false, true, false), "game started before the radio"); app.SetLayer(2); Snap("w18-lights"); app.UndoOne(); Is(!app.Cur.GlowModes && app.UndoCount == steps, "undo lights"); app.SetLayer(0);
    app.Selected = "sd"; app.SetViews(true); string sdt = Texts(); Is(sdt.Contains("The middle doesn’t move the gear. It turns buttons 1 to 3 into three extra buttons") && !sdt.Contains("26") && ((ComboBox)app.Find("ColorFor")).SelectedIndex == 1, "SD explained"); Snap("w14-sd"); Tick("Views1"); for (int i = 0; i < 3; i++) app.UndoOne(); Is(app.UndoCount == 0 && app.Cur.Changes(app.Sent) == 0, "undo the views");

    // Send while the radio is a joystick, then plug it in, then pull it out half way
    app.Selected = "act1"; app.Render(); ((ComboBox)app.Find("SwapWith")).SelectedIndex = 6; Click("Swap"); var box = (StackPanel)app.Find("Sections"); var ck = (CheckBox)box.Children[1]; ck.IsChecked = false; ck.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Is(!app.Cur.Show[1], "section off"); Is(app.Hud.View.Shown.Act[0].Name == "Boost", "HUD waits for the send");
    Click("Send"); Is(app.DialogText.Contains("USB Storage first"), "asks for storage"); Snap("w5-ask"); plugged = true; Until(delegate { return app.Find("dlg:Send") != null; }, "radio"); Snap("w6-found");
    int writes = 0; Card.BeforeWrite = delegate(string p) { if (p.StartsWith(card) && ++writes >= 4) throw new IOException("unplugged"); }; Click("dlg:Send"); Until(delegate { return !app.Busy; }, "failure"); Card.BeforeWrite = delegate { }; Is(app.DialogText.Contains("don’t fly"), "failure explained"); Is(app.Sent.Act[0].Name == "Boost" && app.Cur.Act[0].Name == "Brake", "edits kept"); Snap("w7-failed");
    Click("dlg:Try again"); Click("dlg:Send"); Until(delegate { return !app.Busy; }, "send"); Is(app.DialogText.Contains("every file matches") && app.DialogText.Contains("cut short"), "sent after repair"); Snap("w8-done"); Click("dlg:Close"); Is(app.Cur.Changes(app.Sent) == 0 && app.Hud.View.Shown.Act[0].Name == "Brake" && !app.Hud.View.Shown.Show[1], "HUD mirrors the radio"); Is(Layout.Read(new Card(card, home).Files).Changes(app.Sent) == 0, "card matches");
    // Someone changed the radio elsewhere
    string mp = Path.Combine(card, @"MODELS\model90.yml"); string mt = Raw.GetString(File.ReadAllBytes(mp)); var y = new Yaml(mt); y.SetLine(y.Expo(1), 60); File.WriteAllBytes(mp, Raw.GetBytes(y.Text)); Click("color:teal"); Click("Send"); Until(delegate { return app.Drive != null; }, "drive"); Click("dlg:Send"); Until(delegate { return !app.Busy; }, "conflict"); Is(app.DialogText.Contains("different settings") && app.Sent.Expo[1] == 25, "conflict spotted"); Click("dlg:Read from radio"); Click("dlg:Read"); Until(delegate { return !app.Busy; }, "read"); Is(app.Cur.Expo[1] == 60, "read"); Click("dlg:Close"); app.UndoOne(); Is(app.Cur.Act[0].Color == "teal", "undo a read"); app.UndoOne();
    Click("Restore"); var bk = (ComboBox)app.Find("Backup"); Is(((string)bk.Items[bk.Items.Count - 1]).StartsWith("Original"), "original listed last"); bk.SelectedIndex = bk.Items.Count - 1; Snap("w9-restore"); Click("dlg:Restore"); Until(delegate { return !app.Busy; }, "restore"); Is(app.DialogText.Contains("Restored"), "restored"); Click("dlg:Close"); Is(State(card) == original, "original files back"); Is(app.Cur.Changes(new Layout()) == 0, "editor back to standard");

    // HUD settings, at every corner and size
    Click("Toggle"); Snap("w10-hud"); Tick("Views2"); Snap("w15-hud-views"); Tick("Views2"); var all = Hud.Screens()[0].Bounds;
    foreach (double tall in new[] { 320.0, 61, 230 }) foreach (int size in new[] { 75, 100, 150 }) for (int co = 0; co < 4; co++) foreach (int far in new[] { -9999, 0, 9999 }) { var m = new Rect(-1920, 200, 1920, 1080); var q = Hud.Fit(new HudSettings("none.txt") { Corner = co, Size = size, Lift = far, Slide = far }, m, tall); Is(q.X >= m.Left - .01 && q.Y >= m.Top - .01 && q.X + q.W <= m.Right + .01 && q.Y + q.H <= m.Bottom + .01, "on the screen " + co + " " + size + " " + far); }
    app.Drag(9999, -9999); var at = app.Hud.Now(); Is(at.X == at.Screen.Left && at.Y == at.Screen.Top, "drag stops at the edge"); Click("ResetLook"); Is(set.IsDefaultLook, "reset look"); ((RadioButton)app.Find("WhenAlways")).IsChecked = true; Is(new HudSettings(Path.Combine(home, "hud-settings.txt")).Always, "saved"); Is(!((StackPanel)app.Find("PassBox")).IsVisible, "passphrase box hidden"); ((RadioButton)app.Find("WhenSeat")).IsChecked = true; Click("Toggle");
    foreach (Seat.State s in Enum.GetValues(typeof(Seat.State))) { Is(Hud.Want(s, null, false, true), "always"); Is(Hud.Want(s, null, false, false) == (s == Seat.State.Pilot || s == Seat.State.NoPassphrase || s == Seat.State.Refused), "seat only"); Is(!Hud.Want(s, false, true, true) && Hud.Want(s, true, false, false), "by hand"); }
    app.Win.Width = 780; app.Win.Height = 600; Pump(100); Snap("w11-again"); Picture.Save((FrameworkElement)app.Win.Content, 764, 561, Path.Combine(pics, "w16-small.png")); app.Stop(); app.Win.Hide(); app.Hud.Close(); log.WriteLine("WINDOW PASS");
  }

  // ---- actions: the same edit on the radio and in the game ----
  static string MakeGame(string root) {
    string f = Path.Combine(root, @"user\client\0\Profiles\default\actionmaps.xml"); Directory.CreateDirectory(Path.GetDirectoryName(f)); var b = new StringBuilder("<ActionMaps>\n <ActionProfiles version=\"1\" optionsVersion=\"2\" rebindVersion=\"2\" profileName=\"default\">\n  <options type=\"joystick\" instance=\"1\" Product=\"TX15 Joystick  {4F541209-0000-0000-0000-504944564944}\"/>\n  <modifiers />\n");
    foreach (string map in ("seat_general:v_operator_mode_cycle_forward=6,v_toggle_missile_mode=5;spaceship_general:v_flightready=8;spaceship_view:v_view_cycle_fwd=26;spaceship_movement:v_afterburner=2,v_atc_request=7,v_autoland= ,v_deploy_landing_system=18,v_ifcs_vector_decoupling_toggle=4,v_master_mode_set_nav=15,v_master_mode_set_scm=13,v_retract_landing_system=16,v_space_brake=3,v_strafe_down= ,v_strafe_up= ,v_toggle_jump_request=7,v_toggle_landing_system= ;"
      + "spaceship_quantum:v_toggle_qdrive_engagement=1;spaceship_targeting_advanced:v_target_cycle_hostile_fwd=12,v_target_under_reticle=11;spaceship_scanning:v_scanning_trigger_scan=1,v_inc_scan_focus_level= ,v_dec_scan_focus_level= ;spaceship_mining:v_toggle_mining_laser_fire=1,v_toggle_mining_laser_type= ,v_increase_mining_throttle= ,v_decrease_mining_throttle= ;spaceship_salvage:v_salvage_toggle_fire_focused=1;spaceship_weapons:v_weapon_preset_attack=1,v_weapon_preset_next= ,v_weapon_preset_prev= ;"
      + "spaceship_missiles:v_weapon_toggle_launch_missile=1,v_weapon_cycle_missile_fwd= ;spaceship_defensive:v_weapon_countermeasure_decoy_launch=9,v_weapon_countermeasure_noise_launch=10;spaceship_power:v_engineering_assignment_reset=25;tractor_beam:tractor_beam_decrease_distance= ,tractor_beam_increase_distance= ;vehicle_general:v_horn= ,v_view_cycle_fwd=26;vehicle_driver:v_boost=2,v_brake=3;view_director_mode:view_load_view_1=28,view_load_view_2=29").Split(';')) {
      string[] m = map.Split(':'); b.Append("  <actionmap name=\"" + m[0] + "\">\n"); foreach (string a in m[1].Split(',')) { string[] v = a.Split('='); b.Append("   <action name=\"" + v[0] + "\">\n    <rebind input=\"js1_" + (v[1] == " " ? " " : "button" + v[1]) + "\"/>\n   </action>\n"); } b.Append("  </actionmap>\n"); }
    File.WriteAllText(f, b.Append(" </ActionProfiles>\n</ActionMaps>\n").ToString()); return f;
  }
  static void Small(string n) { double w = app.Win.Width, h = app.Win.Height; app.Win.Width = 780; app.Win.Height = 600; Pump(80); var root = (FrameworkElement)app.Win.Content; Picture.Save(root, 764, 561, Path.Combine(pics, n + ".png")); app.Win.Width = w; app.Win.Height = h; root.InvalidateMeasure(); Pump(40); }
  static void Open(string tile) { app.Selected = tile; app.Render(); Click("Action"); }
  static void PickItem(string id) { var i = (ListBoxItem)app.Find("pick:" + id); Is(i != null, "listed: " + id); i.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); Pump(20); }
  static void Press(object on, System.Windows.Input.Key k) {      // as the keyboard would, without needing the window in front
    var e = (UIElement)on; foreach (var r in new[] { System.Windows.Input.Keyboard.PreviewKeyDownEvent, System.Windows.Input.Keyboard.KeyDownEvent }) { var a = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(app.Win), 0, k) { RoutedEvent = r }; e.RaiseEvent(a); if (a.Handled) break; } Pump(20);
  }
  static string Part(string n) { return (string)app.Find("part:" + n); }
  static string Dirty { get { return ((TextBlock)app.Find("Dirty")).Text; } }
  static string SendText { get { return (string)((Button)app.Find("Send")).Content; } }
  static bool Covered { get { return ((Grid)app.Find("Overlay")).Visibility == Visibility.Visible; } }
  static void Mapping(string dir, StreamWriter log) {
    pics = dir; string card = MakeCard(Path.Combine(dir, "map-card")), home = Path.Combine(dir, "map-home"), sc = Path.Combine(dir, "map-game"); foreach (string d in new[] { home, sc }) if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(home);
    string file = MakeGame(Path.Combine(sc, "LIVE")), ptu = MakeGame(Path.Combine(sc, "PTU")), first = File.ReadAllText(file); bool plugged = false, running = false; var files = new List<string> { file, ptu };
    App.FindGames = delegate { return new List<string>(files); }; GameBinds.GameRunning = delegate { return running; };
    Action start = delegate {
      app = new App(new Radio(), new Seat("", 1), new HudSettings(Path.Combine(home, "hud-settings.txt")), home) { FindRadios = delegate { var l = new List<string>(); if (plugged) l.Add(card); return l; } };
      app.Win.WindowStartupLocation = WindowStartupLocation.Manual; app.Win.ShowActivated = false; app.Win.ShowInTaskbar = false; app.Win.Left = -9000; app.Win.Top = 0; app.Win.Width = 1120; app.Win.Height = 920; app.Win.Show(); app.Render(); Pump(150); };
    Action quit = delegate { app.Stop(); app.Win.Hide(); app.Hud.Close(); Pump(20); };
    Func<int, string> inGame = delegate(int b) { var j = new GameBinds(file, home).JobOn(b); return j == null ? "" : j.Id; };
    foreach (var a in Actions.All) { Is(a.Name.Trim() != "" && a.Name.Length <= 9 && Layout.Printable(a.Name) && Art.WidthOf(a.Name, 12.5) <= 67, "fits on a tile: " + a.Name); foreach (var j in Actions.Job(a)) Is(j != null, "companions exist: " + a.Id); }
    start(); Is(app.GameOn && app.Plan.Count == 0 && Dirty == "No unsent changes" && SendText == "Send to radio" && !Directory.Exists(Path.Combine(home, "pending")), "quiet at the start"); Is(Texts().Contains("Also does Car boost."), "companions shown"); Snap("m1-action");

    // The list: search, what is where, and tap only for the views
    Open("act1"); Is(((ListBox)app.Find("List")).Items.Count > Actions.All.Count, "all actions and their groups"); Snap("m2-list"); Small("m3-list-small"); var find = (TextBox)app.Find("Search"); find.Text = "landing gear"; Is(app.Find("pick:v_toggle_landing_system") != null && app.Find("pick:v_afterburner") == null, "search"); Snap("m4-search");
    find.Text = "zzz"; Is(((ListBox)app.Find("List")).Items.Count == 0, "no match"); find.Text = ""; Click("dlg:Cancel"); Is(!Covered && app.UndoCount == 0, "cancel changes nothing");
    Open("view1"); Is(app.Find("pick:v_afterburner") == null && app.Find("pick:v_lights") != null, "views only tap"); PickItem("v_lights"); Is(app.Cur.View[0].Name == "Lights" && !app.Cur.View[0].Hold && app.Plan[26] == "v_lights", "a view gets an action"); app.UndoOne(); Is(app.Plan.Count == 0 && app.Cur.Changes(app.Sent) == 0, "undo a pick");

    // The job it already has changes nothing, even where the radio holds and the catalog taps
    foreach (string same in new[] { "act2 v_weapon_preset_attack", "act4 v_weapon_countermeasure_noise_launch", "but5 v_atc_request", "but6 v_flightready" }) { Open(same.Split(' ')[0]); PickItem(same.Split(' ')[1]); Is(!Covered && app.UndoCount == 0 && app.Plan.Count == 0 && app.Cur.Changes(app.Sent) == 0, "same job: " + same); }
    // A free action, and nothing
    Open("act1"); PickItem("v_toggle_all_doors"); Is(app.Cur.Act[0].Name == "Doors" && !app.Cur.Act[0].Hold && app.Plan[2] == "v_toggle_all_doors" && app.Plan.Count == 1 && app.UndoCount == 1, "name, hold and plan in one step"); Is(SendText == "Send changes" && Dirty == "Radio: 1 unsent, game: 1 unsent", "both unsent: " + Dirty); Snap("m5-new"); Small("m6-new-small");
    Open("act1"); PickItem("v_afterburner"); Is(app.Plan.Count == 0 && app.Cur.Act[0].Name == "Boost" && app.Cur.Act[0].Hold && app.Cur.Changes(app.Sent) == 0, "picking the old job back needs no game change"); app.UndoOne(); app.UndoOne(); Is(app.UndoCount == 0, "undone");
    // By keyboard: down and Enter in the search box, arrows in the list past the headings, Escape
    Open("act1"); Until(delegate { return System.Windows.Input.Keyboard.FocusedElement == app.Find("Search"); }, "search box ready"); Press(app.Find("Search"), System.Windows.Input.Key.Enter); Is(Covered, "Enter without a search picks nothing"); var find2 = (TextBox)app.Find("Search"); find2.Text = "gear"; var list2 = (ListBox)app.Find("List"); Func<string> at = delegate { var i = (ListBoxItem)list2.SelectedItem; return i == null ? null : (string)i.Tag; };
    string top = at(); Is(top != null && top != "", "first match picked out"); Press(find2, System.Windows.Input.Key.Down); Is(at() == top && System.Windows.Input.Keyboard.FocusedElement == list2.SelectedItem, "down goes into the list"); Press(list2.SelectedItem, System.Windows.Input.Key.Down); string next = at(); Is(next != top && next != null, "down again: " + next); Press(list2.SelectedItem, System.Windows.Input.Key.Up); Is(at() == top, "up"); Press(list2.SelectedItem, System.Windows.Input.Key.Escape); Is(!Covered && app.UndoCount == 0, "Escape changes nothing");
    Open("act1"); list2 = (ListBox)app.Find("List"); var seen = new List<string>(); list2.SelectedItem = app.Find("pick:"); ((ListBoxItem)list2.SelectedItem).Focus(); for (int i = 0; i < 25; i++) { Press(list2.SelectedItem, System.Windows.Input.Key.Down); Is(at() != null && !seen.Contains(at()), "arrows skip the headings"); seen.Add(at()); } Is(new HashSet<string>(seen.ConvertAll<string>(delegate(string s) { return Actions.Find(s).Group; })).Count >= 2, "and reach the next group"); Press(list2.SelectedItem, System.Windows.Input.Key.Escape);
    Open("act1"); ((TextBox)app.Find("Search")).Text = "all doors"; Press(app.Find("Search"), System.Windows.Input.Key.Enter); Is(!Covered && app.Plan[2] == "v_toggle_all_doors", "Enter picks the first match"); app.UndoOne();
    Open("act1"); ((TextBox)app.Find("Search")).Text = "all doors"; Press(app.Find("Search"), System.Windows.Input.Key.Down); Press(((ListBox)app.Find("List")).SelectedItem, System.Windows.Input.Key.Enter); Is(!Covered && app.Plan[2] == "v_toggle_all_doors", "Enter in the list picks it"); app.UndoOne(); Is(app.UndoCount == 0, "undone again");
    Open("act1"); PickItem(""); Is(app.Cur.Act[0].Name == "Empty" && app.Plan[2] == "" && !Texts().Contains("SE locks in"), "nothing"); app.UndoOne();
    // Already somewhere else: swap, move, or only a part of it
    Open("act2"); PickItem("v_space_brake"); Is(app.DialogText.Contains("already on button 1") && app.DialogText.Contains("left with nothing"), "says where it is"); Snap("m7-taken"); Click("dlg:Swap them"); Is(app.Cur.Act[1].Name == "Brake" && app.Cur.Act[1].Button == 3 && app.Cur.But[0].Button == 1 && app.Plan.Count == 0, "a swap needs no game change"); app.UndoOne();
    Open("act2"); PickItem("v_space_brake"); Click("dlg:Move it here"); Is(app.Cur.Act[1].Name == "Brake" && app.Cur.But[0].Name == "Empty" && app.Plan[1] == "v_space_brake" && app.Plan[3] == "" && app.UndoCount == 1, "a move"); app.UndoOne(); Is(app.Plan.Count == 0 && app.Cur.Changes(app.Sent) == 0, "undo a move");
    Open("but4"); PickItem("v_scanning_trigger_scan"); Is(app.DialogText.Contains("The SF switch keeps Fire / QT, but without Scan"), "only a part moves"); Click("dlg:Move it here"); Is(app.Cur.Act[1].Name == "Fire / QT" && app.Plan.Count == 1 && !app.On(1).Contains("v_scanning_trigger_scan") && app.Job(1).Id == "v_weapon_preset_attack", "the rest stays"); app.UndoOne();
    Open("act1"); PickItem("v_weapon_preset_attack"); Click("dlg:Move it here"); Open("but4"); PickItem("v_scanning_trigger_scan"); Is(app.DialogText.Contains("Send that first"), "no part of an unsent job"); Click("dlg:Cancel"); app.UndoOne();
    Open("act1"); PickItem("v_master_mode_set_scm"); Is(app.DialogText.Contains("already on SB up") && app.Find("dlg:Back to the list") != null, "SB keeps its job"); Click("dlg:Cancel");
    Open("act1"); PickItem("v_eject"); Is(app.DialogText.Contains("One press") && app.Plan.Count == 0, "eject asks"); Snap("m8-eject"); Click("dlg:Pick something else"); Click("dlg:Cancel"); Is(app.UndoCount == 0, "no eject"); Open("act1"); PickItem("v_eject"); Click("dlg:Yes, put Eject here"); Is(app.Plan[2] == "v_eject", "eject after a yes"); app.UndoOne();
    // Pick, then swap: the action stays with its game button
    Open("act1"); PickItem("v_lights"); ((ComboBox)app.Find("SwapWith")).SelectedIndex = 6; Click("Swap"); Is(app.Cur.But[0].Name == "Lights" && app.Cur.But[0].Button == 2 && app.Plan.Count == 1 && app.Plan[2] == "v_lights" && app.Job(3).Id == "v_space_brake", "pick then swap"); Open("act1"); PickItem("v_starmap"); Is(app.Plan[3] == "v_starmap" && app.Cur.Act[0].Name == "Map", "swap then pick");

    // Close the app before anything is sent, then send with Star Citizen open: the radio goes first
    quit(); running = true; start(); Is(app.Plan.Count == 2 && app.Cur.But[0].Name == "Lights" && app.Cur.Act[0].Name == "Map" && File.ReadAllText(file) == first, "plans survive a restart"); Pump(1300);
    Click("Send"); Until(delegate { return Part("Star Citizen").Contains("Waiting for Star Citizen to close"); }, "game seen"); Is(Part("Radio").StartsWith("Waiting for USB Storage"), "both wait"); foreach (string s in new GameBinds(file, home).Preview(new Dictionary<int, GameAction> { { 2, Actions.Find("v_lights") }, { 3, Actions.Find("v_starmap") } })) { string t = s.Replace("game button 2", "button 1").Replace("game button 3", "the SE switch"); Is(Part("Star Citizen").Contains(t), "shows: " + t); } Is(!Part("Star Citizen").Contains("game button"), "names, not numbers"); Snap("m9-both-wait"); Small("m10-both-wait-small");
    Pump(1200); Is(app.Cur.Changes(app.Sent) > 0, "nothing goes before Send"); Click("dlg:Send"); plugged = true; Until(delegate { return Part("Radio").StartsWith("Done"); }, "radio half"); Is(Part("Star Citizen").StartsWith("Waiting") && app.DialogText.Contains("One half is done") && !app.DialogText.Contains("All done") && File.ReadAllText(file) == first, "half is not done"); Snap("m11-radio-done");
    Click("dlg:Finish later"); Is(Dirty == "Radio: done, game: 2 unsent" && SendText == "Finish sending", "bar: " + Dirty); Snap("m12-finish-bar"); Is(Layout.Read(new Card(card, home).Files).Act[0].Name == "Map", "names on the radio");
    quit(); plugged = false; start(); Is(app.Plan.Count == 2 && app.Cur.Changes(app.Sent) == 0 && Dirty == "Radio: done, game: 2 unsent", "the game half survives a restart"); Pump(1300); Click("Send"); Is(Part("Radio").StartsWith("Done") && app.DialogText.Contains("One half is done"), "radio stays done");
    // The list changes while it waits: never write what was not shown
    Click("dlg:Send"); string other = first.Replace("js1_button4\"", "js1_button3\""); File.WriteAllText(file, other); running = false; Until(delegate { return app.Find("dlg:Send") != null && Part("Star Citizen").Contains("changed since"); }, "new list"); Is(File.ReadAllText(file) == other, "not written"); File.WriteAllText(file, first); Until(delegate { return !Part("Star Citizen").Contains("Decouple"); }, "list follows the file");
    Click("dlg:Send"); Until(delegate { return app.DialogText.Contains("All done"); }, "game half"); Is(inGame(2) == "v_lights" && inGame(3) == "v_starmap" && app.Plan.Count == 0 && !File.Exists(Path.Combine(home, @"pending\plan.txt")), "in the game"); Snap("m13-all-done"); Click("dlg:Close"); Is(Dirty == "No unsent changes" && SendText == "Send to radio" && app.UndoCount == 0, "clean");

    // The other order: the game first, then a restart, then the radio
    Open("but6"); PickItem("v_view_look_behind"); Is(app.Cur.But[5].Name == "Behind", "picked"); Click("Send"); Click("dlg:Send"); Is(Part("Star Citizen").StartsWith("Done") && Part("Radio").StartsWith("Waiting") && app.DialogText.Contains("One half is done"), "game half first"); Snap("m14-game-done"); Click("dlg:Finish later"); Is(Dirty == "Radio: 1 unsent, game: done" && SendText == "Finish sending", "bar: " + Dirty);
    quit(); start(); Is(app.Cur.But[5].Name == "Behind" && Dirty == "Radio: 1 unsent, game: done", "the radio half survives a restart"); Click("Send"); Is(Part("Star Citizen").StartsWith("Done"), "still done"); Click("dlg:Send"); plugged = true; Until(delegate { return app.DialogText.Contains("All done"); }, "radio half"); Click("dlg:Close"); Is(!File.Exists(Path.Combine(home, @"pending\plan.txt")) && Layout.Read(new Card(card, home).Files).But[5].Name == "Behind", "both done");
    // The radio is pulled out: the game is left alone until the radio is sorted out
    Open("act3"); PickItem("v_toggle_docking_request"); string before = File.ReadAllText(file); int n = 0; Card.BeforeWrite = delegate(string p) { if (p.StartsWith(card) && ++n >= 4) throw new IOException("unplugged"); }; Click("Send"); Until(delegate { return app.Drive != null; }, "drive"); Click("dlg:Send"); Until(delegate { return !app.Busy; }, "failure"); Card.BeforeWrite = delegate { }; Is(Part("Radio").StartsWith("Not finished") && Part("Star Citizen").StartsWith("Ready") && File.ReadAllText(file) == before, "stops after a failure"); Snap("m15-failed"); Click("dlg:Try again"); Until(delegate { return app.DialogText.Contains("All done"); }, "both at once"); Is(inGame(9) == "v_toggle_docking_request", "in the game"); Click("dlg:Close");
    // The radio was changed elsewhere: neither half goes, and reading it drops the unsent plan with one undo
    string mp = Path.Combine(card, @"MODELS\model90.yml"); var y = new Yaml(Raw.GetString(File.ReadAllBytes(mp))); y.SetLine(y.Expo(1), 60); File.WriteAllBytes(mp, Raw.GetBytes(y.Text)); before = File.ReadAllText(file); Open("act5"); PickItem("v_horn"); Click("Send"); Until(delegate { return app.Drive != null; }, "drive"); Click("dlg:Send"); Until(delegate { return !app.Busy; }, "conflict"); Is(app.DialogText.Contains("different settings") && app.DialogText.Contains("Nothing was changed") && File.ReadAllText(file) == before, "conflict stops both");
    Click("dlg:Read from radio"); Click("dlg:Read"); Until(delegate { return !app.Busy; }, "read"); Click("dlg:Close"); Is(app.Plan.Count == 0 && app.Cur.Expo[1] == 60, "read drops the plan"); app.UndoOne(); Is(app.Plan.Count == 1 && app.Cur.Act[4].Name == "Horn", "and undo brings it back"); app.UndoOne();

    // Backups of both
    Click("Restore"); Is(app.Find("dlg:Star Citizen") != null && app.DialogText.Contains("own backups"), "asks which"); Snap("m16-restore"); running = true; Pump(1300); Click("dlg:Star Citizen"); Is(app.DialogText.Contains("Close Star Citizen first"), "not while it runs"); running = false; Until(delegate { return app.Find("dlg:Restore") != null && app.DialogText.Contains("puts back"); }, "closed");
    var bk = (ComboBox)app.Find("GameBackup"); bk.SelectedIndex = bk.Items.Count - 1; Click("dlg:Restore"); Is(app.DialogText.Contains("are restored") && File.ReadAllText(file) == first, "the first game file is back"); Click("dlg:Close"); Click("Restore"); Click("dlg:Radio"); bk = (ComboBox)app.Find("Backup"); bk.SelectedIndex = bk.Items.Count - 1; Click("dlg:Restore"); Until(delegate { return !app.Busy; }, "radio restore"); Click("dlg:Close"); Is(app.Cur.Changes(new Layout()) == 0, "the first radio files are back");

    // Settings: version, off, no file, and a radio that is not joystick 1
    Click("Toggle"); Is(((TextBlock)app.Find("Title")).Text == "Settings", "page name"); Snap("m17-settings"); var version = (ComboBox)((DockPanel)((StackPanel)app.Find("GameFileBox")).Children[0]).Children[1]; Is(version.Items.Count == 2 && (string)version.SelectedItem == "LIVE" && version.IsEnabled, "LIVE first");
    File.WriteAllText(ptu, first.Replace("js1_button8\"", "js1_button30\"")); version.SelectedIndex = 1; Pump(30); Is(app.On(8).Count == 0 && File.ReadAllText(Path.Combine(home, "game-settings.txt")).Contains(ptu), "PTU has its own bindings"); quit(); start(); Is(app.On(8).Count == 0, "PTU is remembered"); Open("act1"); PickItem("v_lights"); version = (ComboBox)((DockPanel)((StackPanel)app.Find("GameFileBox")).Children[0]).Children[1]; Is((string)version.SelectedItem == "PTU" && !version.IsEnabled, "no switching with a game change waiting");
    plugged = false; string live = File.ReadAllText(file); Until(delegate { return app.Drive == null; }, "radio gone"); Click("Send"); Click("dlg:Send"); Is(Part("Star Citizen").StartsWith("Done") && File.ReadAllText(file) == live && new GameBinds(ptu, home).JobOn(2).Id == "v_lights", "only PTU is written"); plugged = true; Until(delegate { return app.DialogText.Contains("All done"); }, "radio half"); Click("dlg:Close"); version.SelectedIndex = 0; Pump(30); Is(app.Job(2).Id == "v_afterburner" && app.Job(8).Id == "v_flightready", "back to LIVE"); app.Selected = "act1"; app.Render(); ((TextBox)app.Find("Name")).Text = "Boost"; app.EndEdit(); Click("Send"); Until(delegate { return app.Find("dlg:Send") != null && app.DialogText.Contains("Radio found"); }, "radio only"); Click("dlg:Send"); Until(delegate { return !app.Busy; }, "sent"); Click("dlg:Close"); Open("act1"); PickItem("v_lights"); Tick("GameToo"); app.Selected = "act1"; app.Render(); Is(!app.GameOn && SendText == "Send to radio" && Dirty == "1 unsent change" && !Texts().Contains("Action"), "off: the radio only"); Click("Send"); Until(delegate { return app.DialogText.Contains("Radio found"); }, "the old window"); Click("dlg:Cancel"); quit(); start(); Is(!app.GameOn && !Texts().Contains("Action"), "stays off"); Tick("GameToo"); Is(app.GameOn && app.Plan[2] == "v_lights", "back on, plan kept"); app.Selected = "act1"; app.Render(); Open("act1"); PickItem("v_afterburner"); quit();
    File.WriteAllText(file, first.Replace("instance=\"1\"", "instance=\"2\"")); start(); app.Selected = "act1"; app.Render(); Is(!app.GameOn && Texts().Contains("isn’t joystick 1"), "not joystick 1"); quit(); File.WriteAllText(file, "<oops"); start(); Is(!app.GameOn && ((Button)app.Find("Restore")).IsEnabled, "broken file"); quit(); files.Clear(); start(); Is(!app.GameOn && !Texts().Contains("Action") && !Texts().Contains("key bindings"), "no game: as before"); Snap("m18-no-game");
    // Not found by itself: the player picks the folder, and the app remembers it
    Click("Toggle"); Is(((TextBlock)app.Find("GameFileNote")).Text.Contains("Start the game once from the RSI Launcher") && ((Button)app.Find("GamePick")).Visibility == Visibility.Visible, "offers a folder"); Snap("m19-choose");
    File.WriteAllText(file, first); string scHome = Directory.GetParent(file.Substring(0, file.IndexOf(@"\user\client"))).FullName, away = Path.Combine(Path.GetDirectoryName(scHome), "StarCitizen"); if (scHome != away) { Directory.Move(scHome, away); }
    var picker = App.PickFolder; App.PickFolder = delegate { return null; }; Click("GamePick"); Is(!app.GameOn, "cancelled"); App.PickFolder = delegate { return Path.GetTempPath(); }; Click("GamePick"); Is(!app.GameOn && ((TextBlock)app.Find("GameFileNote")).Text.Contains("no Star Citizen key bindings"), "wrong folder");
    App.PickFolder = delegate { return away; }; Click("GamePick"); Is(app.GameOn, "picked"); Snap("m20-chosen"); quit(); start(); Is(app.GameOn, "remembered"); App.PickFolder = picker; if (scHome != away) Directory.Move(away, scHome); quit();
    log.WriteLine("MAPPING PASS");
  }

  [STAThread] public static int Run(string part, string dir) {
    var log = new StreamWriter(Path.Combine(dir, part + "-result.txt")) { AutoFlush = true }; Hud.Offstage = true;
    App.FindGames = delegate { return new List<string>(); }; GameBinds.GameRunning = delegate { return false; };      // never the real game
    try {
      new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
      if (part == "logic") {
      var rest = new double[] { 0, 0, 0, 0, 0, 0, -1, -1 };
      var r = new Radio(); var v = new HudView(r, new Layout()); v.Save(Path.Combine(dir, "0-none.png"));
      r.Feed(new byte[20], 18); Is(r.WrongModel, "other model spotted"); v.Save(Path.Combine(dir, "1-wrong.png"));
      r.Feed(Report(rest), 22); Is(!r.WrongModel && r.Mode == -1 && r.Gear == -1 && r.Battery == 78, "rest");
      for (int b = 1; b <= 29; b++) Is(!r.Lit(b), "nothing lit at rest");
      foreach (int m in new[] { 1, 2, 0 }) { r.Feed(Report(rest, 13 + m), 22); Is(r.Mode == m, "SB"); r.Feed(Report(rest), 22); Is(r.Mode == m, "SB kept after its pulse"); }
      foreach (int g in new[] { 2, 1, 0 }) { r.Feed(Report(rest, 16 + g), 22); r.Feed(Report(rest), 22); Is(r.Gear == g, "SD"); }
      Thread.Sleep(350);
      for (int b = 1; b <= 29; b++) if ((b < 13 || b > 18) && b != 27) {
        r.Feed(Report(rest, b), 22); for (int o = 1; o <= 29; o++) Is(r.Lit(o) == (o == b), "button " + b);
        r.Feed(Report(rest), 22); Is(r.Lit(b), "glow"); Thread.Sleep(330); Is(!r.Lit(b), "glow ends"); }
      // The newer model holds 16, 17 or 18 down, so SD is known from the first report and a tap of anything else never changes it
      for (int g = 0; g < 3; g++) { r.Lost(); r.Feed(Report(rest, 16 + g), 22); Is(r.Gear == g && r.Mode == -1, "SD known at once"); foreach (int b in new[] { 2, 13, 14, 15, 22, 25, 27 }) { r.Feed(Report(rest, 16 + g, b), 22); Is(r.Gear == g, "SD stays with button " + b); } }
      foreach (int b in new[] { 26, 28, 29 }) { r.Feed(Report(rest, 17, b), 22); Is(r.Gear == 1, "view while 17 is held"); r.Feed(Report(rest, 16, b), 22); Is(r.Gear == 0, "SD up wins"); r.Feed(Report(rest, 17), 22); Is(r.Gear == 1, "and back"); }
      r.Lost(); r.Feed(Report(rest), 22); Is(r.Gear == -1, "the older model still says Flip once"); r.Feed(Report(rest, 13), 22); Thread.Sleep(330);
      // SD in the middle: 26, 28 and 29 prove it, 27 says nothing, and none of them says anything about SB
      var all = new Layout();
      foreach (int m in new[] { 0, 1, 2 }) { for (int i = 0; i < 3; i++) { r.Feed(Report(rest, 13 + m), 22); r.Feed(Report(rest, 16), 22); r.Feed(Report(rest, 27), 22); Is(r.Gear == 0 && r.Mode == m, "27 is ignored");
        Thread.Sleep(330); r.Feed(Report(rest, all.View[i].Button), 22); r.Feed(Report(rest), 22); Is(r.Gear == 1 && r.Mode == m, "a view means SD middle"); foreach (var t in all.Tiles()) Is(r.Lit(t.Button) == (t == all.View[i]), "only view " + (i + 1) + " lights"); } }
      r.Feed(Report(rest, 18, 26), 22); Is(r.Gear == 2, "moving SD wins over a view tap that is still ending"); r.Lost(); r.Feed(Report(rest, 25), 22); Is(r.Mode == 1 && r.Gear == -1, "Reset means SB middle only");
      foreach (int m in new[] { 0, 1, 2 }) foreach (int g in new[] { -1, 0, 1, 2 }) foreach (bool asRadio in new[] { true, false }) {
        var art = new Art { Hits = new List<Art.Hit>() }; var dv = new DrawingVisual(); using (var dc = dv.RenderOpen()) art.Draw(dc, all, new Pose { Mode = m, Gear = g }, asRadio, 59);
        for (int i = 1; i <= 6; i++) { string want = (g == 1 && i <= 3 ? "view" : m == 1 ? "pow" : "but") + i; Is(art.Hits.Exists(delegate(Art.Hit h) { return h.Id == want; }), "SB " + m + " SD " + g + " shows " + want); }
        Is(art.Hits.FindAll(delegate(Art.Hit h) { return h.Id.StartsWith("view") || h.Id.StartsWith("pow") || h.Id.StartsWith("but"); }).Count == 6 && art.Hits.Exists(delegate(Art.Hit h) { return h.Id == (m == 1 ? "reset1" : "act6"); }), "six buttons and the right trim"); }
      var vv = new HudView(r, all); r.Lost(); r.Feed(Report(rest, 13, 17), 22); Thread.Sleep(330); r.Feed(Report(new[] { .2, .1, .24, .1, 0, 0, .3, -.3 }, 28), 22); vv.Save(Path.Combine(dir, "9-hud-views.png"));
      r.Feed(Report(rest, 14), 22); Thread.Sleep(330); r.Feed(Report(new[] { .2, .1, .24, .1, 0, 0, .3, -.3 }, 26, 22), 22); vv.Save(Path.Combine(dir, "10-hud-views-power.png"));
      for (int m = 0; m < 2; m++) Picture.Save(new Editor { Shown = all, Layer = m, Views = true }, 480, 320, Path.Combine(dir, m == 0 ? "11-radio-views.png" : "12-radio-views-power.png"));
      Thread.Sleep(330);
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
      r.Lost(); Is(!r.Connected && r.Mode == -1, "unplugged"); log.WriteLine("LOGIC PASS");
      foreach (bool radioLook in new[] { true, false }) { var ed = new Editor { Shown = Edited() }; if (radioLook) Picture.Save(ed, 480, 320, Path.Combine(dir, "7-radio.png")); else { var hv = new HudView(new Radio(), Edited()) { Sample = new Pose() }; hv.Save(Path.Combine(dir, "8-hud-edited.png")); } }
      }
      if (part.StartsWith("game")) { GameTests.Runs = part == "game" ? 0 : 250; if (part == "game3") GameTests.Seed = 8; string real = Path.Combine(dir, "sample.xml"); GameTests.Run(Path.Combine(dir, part), log, File.Exists(real) ? real : null, part != "game"); } if (part == "files") Files(dir, log); if (part == "window") { Window(dir, log); Mapping(dir, log); }
      if (part == "hud") {

      // The HUD window itself, kept off every monitor
      var live = new Radio(); live.Start(); var w = new Hud(live, new Layout(), new HudSettings(Path.Combine(dir, "none.txt")), new Seat("", 1)); w.Show(); Pump(3000);
      var cpu = System.Diagnostics.Process.GetCurrentProcess(); TimeSpan c0 = cpu.TotalProcessorTime; Pump(5000); cpu.Refresh(); int ex = Native.GetWindowLong(new WindowInteropHelper(w).Handle, -20);
      log.WriteLine("HUD clickThrough=" + ((ex & 0x20) != 0) + " noFocus=" + ((ex & 0x08000000) != 0) + " topmost=" + ((ex & 8) != 0) + " radio=" + live.Connected + " cpuOfOneCore=" + ((cpu.TotalProcessorTime - c0).TotalSeconds / 5 * 100).ToString("0.0") + "% keys=[" + w.KeyNote + "]"); w.Close(); }
      log.WriteLine("ALL DONE"); return 0;
    } catch (Exception e) { log.WriteLine(e.ToString()); return 1; } finally { log.Close(); }
  }
}
