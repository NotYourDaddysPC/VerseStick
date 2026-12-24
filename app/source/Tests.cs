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
    put(@"RADIO\radio.yml", "x"); put(@"MODELS\model90.yml", Assets.Model); put(@"MODELS\model1.yml", Assets.Model.Replace("\"Star Citizen\"", "\"AIR65\"")); put(Card.Widget, Assets.OldWidget); put(Card.LightFile, Assets.Light); put(@"WIDGETS\SCFlight\main.luac", "old"); return root;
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
    for (int i = 0; i < 300; i++) { var n = cur.Copy(); for (int k = rnd.Next(1, 4); k > 0; k--) n.Swap(ids[rnd.Next(12)], ids[rnd.Next(12)]); n.But[rnd.Next(6)].Color = new List<string>(Palette.Button.Keys)[rnd.Next(11)]; n.Expo[rnd.Next(3)] = rnd.Next(17) * 5; n.Glow = new List<string>(Palette.Led.Keys)[rnd.Next(7)]; n.Bright = rnd.Next(1, 41); files = n.Write(files, cur); cur = Layout.Read(files); Is(cur.Changes(n) == 0, "random edit " + i); }

    // Send, restore and every way of being cut short
    string card = MakeCard(Path.Combine(dir, "card")), home = Path.Combine(dir, "home"); if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(home); string original = State(card);
    Is(Card.LooksLikeRadio(card), "card recognised"); var c = new Card(card, home); Is(!c.HasNewWidget, "old screen recognised"); var sent = c.Send(e, delegate { }); Card.SaveCopy(home, sent); Is(Card.LoadCopy(home).Same(sent), "PC copy"); c = new Card(card, home); Is(c.HasNewWidget && c.Files.Same(sent) && Layout.Read(c.Files).Changes(e) == 0, "card has the edits"); Is(!File.Exists(Path.Combine(card, @"WIDGETS\SCFlight\main.luac")), "old compiled screen removed");
    Is(File.ReadAllText(Path.Combine(card, @"MODELS\model1.yml")).Contains("AIR65"), "other model untouched"); string after = State(card); Is(Card.Backups(home).Count == 1 && Card.Backups(home)[0].Title.StartsWith("Original"), "original kept");
    c.Restore(Card.Backups(home)[0].Folder, delegate { }); Is(State(card) == original, "restore gives back every byte"); Is(Card.Backups(home).Count == 2, "restore made a backup"); c = new Card(card, home); c.Restore(Card.Backups(home)[1].Folder, delegate { }); Is(State(card) == after, "and forward again");
    foreach (bool gone in new[] { false, true }) { int cuts = 0; for (int cut = 1; ; cut++) {
      MakeCard(card); int n = 0; bool dead = false; Card.BeforeWrite = delegate(string p) { if (!p.StartsWith(card)) return; if (dead && gone || ++n == cut) { dead = true; throw new IOException("unplugged"); } };
      string msg = null; try { new Card(card, home).Send(e, delegate { }); } catch (CardError x) { msg = x.Message; } Card.BeforeWrite = delegate { };
      if (msg == null) { Is(State(card) == after, "a full send"); break; } cuts++;
      if (gone) { Is(msg.Contains("don’t fly") && File.Exists(Path.Combine(home, "unfinished.txt")), "told not to fly"); Is(Card.Repair(card, home), "repaired on return"); } else Is(msg.Contains("put your old files back"), "put back at once");
      Is(State(card) == original, "cut at " + cut + " gives back every byte"); Is(!File.Exists(Path.Combine(home, "unfinished.txt")), "note cleared"); new Card(card, home).Send(e, delegate { }); Is(State(card) == after, "retry works"); }
      log.WriteLine((gone ? "unplugged" : "write failed") + " at each of " + cuts + " moments: old files always came back"); Is(cuts >= 8, "enough moments"); }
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
  static void Until(Func<bool> ok, string what) { int t0 = Environment.TickCount; while (!ok()) { Is(Environment.TickCount - t0 < 15000, "waiting for " + what); Pump(50); } }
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
    app.Win.WindowStartupLocation = WindowStartupLocation.Manual; app.Win.ShowActivated = false; app.Win.Left = -9000; app.Win.Top = 0; app.Win.Width = 1120; app.Win.Height = 920; app.Win.Show(); app.Render(); Pump(200); Snap("w1-controls");
    var name = (TextBox)app.Find("Name"); name.Text = "Zoom"; Is(app.Cur.Act[0].Name == "Zoom" && app.UndoCount == 1, "typing renames"); name.Text = "Zooms"; Is(app.UndoCount == 1, "one undo per edit"); name.Text = "Boost"; Is(app.UndoCount == 0 && app.Cur.Changes(app.Sent) == 0, "typing it back leaves no undo");
    name.Text = "a\"b"; Is(app.Cur.Act[0].Name == "Boost" && name.Text == "Boost", "quotes refused"); name.Text = "WWWWWWWWW"; Is(app.Cur.Act[0].Name == "Boost", "too wide refused"); name.Text = ""; Is(app.Cur.Act[0].Name == "Boost", "never empty");
    app.EndEdit(); Click("color:pink"); Is(app.Cur.Act[0].Color == "pink", "color"); ((ComboBox)app.Find("SwapWith")).SelectedIndex = 6; string note = ((TextBlock)app.Find("SwapNote")).Text; Is(note.Contains("Brake on SE stays on") && note.Contains("Boost won’t work while SB or SD is in the middle"), "swap warnings"); Snap("w2-swap");
    Click("Swap"); Is(app.Cur.Act[0].Button == 3 && app.Cur.But[0].Name == "Boost" && app.Cur.But[0].Hold, "swap"); app.UndoOne(); Is(app.Cur.Act[0].Name == "Boost" && app.Cur.Act[0].Color == "pink", "undo swap"); app.UndoOne(); Is(app.Cur.Changes(app.Sent) == 0 && app.UndoCount == 0, "undo color");
    var sl = (Slider)app.Find("Bright"); sl.Value = 20; sl.Value = 30; Is(app.Cur.Bright == 30 && app.UndoCount == 1, "one undo per slide"); app.UndoOne(); Is(app.Cur.Bright == 7, "undo slide");
    app.SetLayer(1); Is(app.Selected == "act1", "keeps SE"); app.Selected = "pow1"; app.Render(); ((TextBox)app.Find("Group")).Text = "Guns"; Is(app.Cur.Pow[0].Tag == "1 Guns" && app.Cur.Pow[1].Tag == "2 Guns", "group renames both"); Snap("w3-power"); app.UndoOne(); app.SetLayer(2); Is(app.Selected == "but1", "back to button 1"); app.Selected = "sb"; app.Render(); Snap("w4-switch"); app.SetLayer(0);
    // SD middle: buttons 1 to 3 become the camera views, whatever SB is
    app.Selected = "but2"; app.Render(); Tick("Views1"); Is(app.Selected == "view2" && ((CheckBox)app.Find("Views2")).IsChecked == true, "button 2 becomes view 2"); Snap("w12-views"); ((TextBox)app.Find("Name")).Text = "Tail"; Is(app.Cur.View[1].Name == "Tail" && app.UndoCount == 1, "view renamed"); app.EndEdit(); ((TextBox)app.Find("Group")).Text = "Cam"; Is(app.Cur.View[0].Tag == "1 Cam" && app.Cur.View[2].Tag == "3 Cam", "group renames all three"); app.EndEdit(); Click("color:lime"); Is(app.Cur.View[1].Color == "lime", "view color"); Is(Texts().Contains("Game button 28, one tap per press") && Texts().Contains("not swapped"), "view text");
    app.SetLayer(1); Is(app.Selected == "view2", "SB doesn't matter to the views"); Snap("w13-views-power"); Tick("Views1"); Is(app.Selected == "pow2", "back to power"); Tick("Views1"); app.Selected = "pow5"; app.Render(); app.SetLayer(0); Is(app.Selected == "but5", "buttons 4 to 6 follow SB");
    app.Selected = "sd"; app.SetViews(true); string sdt = Texts(); Is(sdt.Contains("The middle doesn’t move the gear. It turns buttons 1 to 3 into camera views") && !sdt.Contains("26") && ((ComboBox)app.Find("ColorFor")).SelectedIndex == 1, "SD explained"); Snap("w14-sd"); Tick("Views1"); for (int i = 0; i < 3; i++) app.UndoOne(); Is(app.UndoCount == 0 && app.Cur.Changes(app.Sent) == 0, "undo the views");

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

  [STAThread] public static int Run(string part, string dir) {
    var log = new StreamWriter(Path.Combine(dir, part + "-result.txt")) { AutoFlush = true }; Hud.Offstage = true;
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
      if (part == "files") Files(dir, log); if (part == "window") Window(dir, log);
      if (part == "hud") {

      // The HUD window itself, kept off every monitor
      var live = new Radio(); live.Start(); var w = new Hud(live, new Layout(), new HudSettings(Path.Combine(dir, "none.txt")), new Seat("", 1)); w.Show(); Pump(3000);
      var cpu = System.Diagnostics.Process.GetCurrentProcess(); TimeSpan c0 = cpu.TotalProcessorTime; Pump(5000); cpu.Refresh(); int ex = Native.GetWindowLong(new WindowInteropHelper(w).Handle, -20);
      log.WriteLine("HUD clickThrough=" + ((ex & 0x20) != 0) + " noFocus=" + ((ex & 0x08000000) != 0) + " topmost=" + ((ex & 8) != 0) + " radio=" + live.Connected + " cpuOfOneCore=" + ((cpu.TotalProcessorTime - c0).TotalSeconds / 5 * 100).ToString("0.0") + "% keys=[" + w.KeyNote + "]"); w.Close(); }
      log.WriteLine("ALL DONE"); return 0;
    } catch (Exception e) { log.WriteLine(e.ToString()); return 1; } finally { log.Close(); }
  }
}
