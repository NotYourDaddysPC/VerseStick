using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using IOPath = System.IO.Path;

// The game side of the window: which job each control has, and sending to the radio and the game together.
// Everything here goes by game button number, so a swap (which moves the button) never disturbs it.
partial class App {
  class Step { public Layout Look; public Dictionary<int, string> Plan; }
  public static Func<List<string>> FindGames = GameBinds.FindFiles;                  // the tests replace this
  public static Func<string> PickFolder = delegate { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose your StarCitizen folder", ShowNewFolderButton = false }) return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null; };
  public readonly Dictionary<int, string> Plan = new Dictionary<int, string>();      // game button -> action id, "" for nothing; not in the game yet
  readonly Dictionary<int, string> told = new Dictionary<int, string>();             // the part of Plan the radio already has the names for
  bool owed;                                                                         // the game has its half, the radio does not
  List<string> gameFiles = new List<string>(); string gameFile, gameFolder, gameNote = ""; bool gameOff; GameBinds game; DateTime stamp; volatile bool playing, asking;
  ComboBox channel;
  public bool GameOn { get { return game != null; } }

  // ---- the game's file ----
  string GameSettings { get { return IOPath.Combine(home, "game-settings.txt"); } }
  void FindGame() {
    try { if (File.Exists(GameSettings)) foreach (string s in File.ReadAllLines(GameSettings)) if (s == "off") gameOff = true; else if (s.StartsWith("file ")) gameFile = s.Substring(5); else if (s.StartsWith("folder ")) gameFolder = s.Substring(7); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    try { gameFiles = FindGames(); } catch (IOException) { gameFiles = new List<string>(); } catch (UnauthorizedAccessException) { gameFiles = new List<string>(); }
    if (gameFolder != null) try { foreach (string f in GameBinds.FindUnder(gameFolder)) if (!gameFiles.Exists(delegate(string g) { return g.Equals(f, StringComparison.OrdinalIgnoreCase); })) gameFiles.Add(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
    if (!gameFiles.Contains(gameFile)) gameFile = gameFiles.Count > 0 ? gameFiles[0] : null;
    LoadGame();
  }
  void SaveGameSettings() { try { File.WriteAllText(GameSettings, (gameOff ? "off\r\n" : "") + (gameFile != null ? "file " + gameFile + "\r\n" : "") + (gameFolder != null ? "folder " + gameFolder + "\r\n" : "")); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
  static DateTime Stamp(string f) { try { return File.GetLastWriteTimeUtc(f); } catch (IOException) { return DateTime.MinValue; } catch (UnauthorizedAccessException) { return DateTime.MinValue; } }
  void LoadGame() {
    game = null; gameNote = ""; asking = false; if (gameOff) return;
    if (gameFile == null) { gameNote = "Star Citizen wasn’t found, so the app only changes the radio. Start the game once from the RSI Launcher and open this window again, or choose its folder."; return; }
    stamp = Stamp(gameFile); asking = true;
    try { var g = new GameBinds(gameFile, home); if (g.RadioIsJs1) { game = g; Tidy(); } else gameNote = "The radio isn’t joystick 1 in Star Citizen, so the app can’t change game buttons. It still changes the radio."; }
    catch (GameError e) { gameNote = e.Message; } catch (IOException) { gameNote = "Star Citizen’s key bindings can’t be opened right now."; } catch (UnauthorizedAccessException) { gameNote = "Windows won’t let the app read Star Citizen’s key bindings."; }
  }
  // Star Citizen rewrites the file when keys are changed in its own menu
  void FollowGame() {
    if (gameOff || gameFile == null || !Win.IsVisible || Busy || editing != "" || Get<Grid>("Overlay").Visibility == Visibility.Visible || Keyboard.FocusedElement is TextBox) return;
    object s; if (named.TryGetValue("SwapWith", out s) && ((ComboBox)s).IsDropDownOpen || Stamp(gameFile) == stamp) return; LoadGame(); Render();
  }
  static string Channel(string file) { var p = file.Split('\\', '/'); int i = Array.FindIndex(p, delegate(string s) { return s.Equals("user", StringComparison.OrdinalIgnoreCase); }); return i > 0 ? p[i - 1] : file; }

  // ---- what is on each button, with the plan counted in ----
  // Drops plans the game already has
  void Tidy() {
    foreach (int b in new List<int>(Plan.Keys)) { var j = game.JobOn(b); if (Plan[b] == "" ? game.ActionsOn(b).Count == 0 : j != null && j.Id == Plan[b]) Plan.Remove(b); }
  }
  static List<string> Does(GameAction a) { return Actions.Job(a).ConvertAll<string>(delegate(GameAction j) { return j.Action; }); }
  public List<string> On(int button) {
    string id; if (Plan.TryGetValue(button, out id)) return id == "" ? new List<string>() : Does(Actions.Find(id));
    var l = new List<string>(game.ActionsOn(button)); foreach (string p in Plan.Values) if (p != "") foreach (string a in Does(Actions.Find(p))) l.Remove(a); return l;
  }
  public GameAction Job(int button) {
    string id; if (Plan.TryGetValue(button, out id)) return id == "" ? null : Actions.Find(id);
    var j = game.JobOn(button); return j != null && On(button).Contains(j.Action) ? j : null;
  }
  static string List(List<string> l) { return l.Count < 2 ? string.Join("", l.ToArray()) : string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + " and " + l[l.Count - 1]; }
  static string Short(string action) { var a = Actions.ByGame(action); return a == null ? action : a.Name; }
  static bool Mappable(Tile t) { return t.Id.StartsWith("act") || t.Id.StartsWith("but") || t.Id.StartsWith("view"); }
  static string Spot(Tile t) { return t.Id.StartsWith("view") ? "Button " + t.Tag[0] + " with SD in the middle" : t.Id.StartsWith("pow") ? "Button " + t.Tag[0] + " in Power mode" : t.Id == "reset1" ? "Right trim right in Power mode" : Where(t); }
  Tile TileOn(int b) { return Cur.Tiles().Find(delegate(Tile t) { return t.Button == b; }); }
  string SpotOf(int b) { if (b >= 13 && b <= 18) return (b < 16 ? "SB " : "SD ") + new[] { "up", "middle", "down" }[(b - 13) % 3]; var t = TileOn(b); return t == null ? "" : Spot(t); }
  // The same in the middle of a sentence, and for every "game button 2" the engine writes. Names go by the layout that is being sent.
  string Named(int b) { string s = SpotOf(b); return s.StartsWith("Button") || s.StartsWith("Right") ? char.ToLower(s[0]) + s.Substring(1) : s.EndsWith("switch") ? "the " + s : s; }
  string Friendly(string text) {
    return Regex.Replace(text, @"game button (\d+(?: and \d+)*)", delegate(Match m) {
      var l = new List<string>(); foreach (Match n in Regex.Matches(m.Value, @"\d+")) { string s = Named(int.Parse(n.Value)); l.Add(s == "" ? "game button " + n.Value : s); } return string.Join(" and ", l.ToArray()); });
  }
  List<string> Effects(string on, Tile job, string from) { return game != null && On(job.Button).Count == 0 ? new List<string>() : Layout.Effects(on, job, from); }      // an empty control has none
  Dictionary<string, int> Taken() { var d = new Dictionary<string, int>(); for (int b = 1; b <= 32; b++) if (SpotOf(b) != "") foreach (string a in On(b)) if (!d.ContainsKey(a)) d[a] = b; return d; }

  // One undo step: the plan, the name, and whether the radio holds or taps. `empty` are the buttons that lose their job to this one.
  void Assign(string id, GameAction a, List<int> empty) {
    Change("", delegate {
      foreach (int b in empty) { Plan[b] = ""; TileOn(b).Name = "Empty"; }
      var t = Cur.Find(id); Plan[t.Button] = a == null ? "" : a.Id; t.Name = a == null ? "Empty" : a.Name; if (a != null && !id.StartsWith("view")) t.Hold = a.Hold;
      Tidy();
    });
  }

  // ---- the action row in the editor and its list ----
  void ActionRow(Action<UIElement> add, Tile tile, double left) {
    if (game == null) { if (gameNote != "" && gameFile != null) add(Block(gameNote, St("Warn"))); return; }
    var job = Job(tile.Button); var on = On(tile.Button); string now = job != null ? job.Label : on.Count == 0 ? "Nothing" : List(on.ConvertAll<string>(Short));
    var b = new Button { Style = St("Pick"), Content = new TextBlock { Text = now, TextWrapping = TextWrapping.Wrap }, ToolTip = "Pick what this does in Star Citizen" }; AutomationProperties.SetName(b, "Action: " + now); named["Action"] = b;
    string id = tile.Id; b.Click += delegate { EndEdit(); PickFor(id); }; var l = Block("Action", St("Lab")); l.VerticalAlignment = VerticalAlignment.Top; l.Margin = new Thickness(0, 7, 0, 0); add(Row(l, left, b, null));
    Action<string, string> note = delegate(string s, string style) { var n = Block(s, St(style)); n.Margin = new Thickness(left, 0, 0, 5); add(n); };
    if (job != null) { on.Remove(job.Action); if (on.Count > 0) note("Also does " + List(on.ConvertAll<string>(Short)) + ".", "Hint"); }
    if (Plan.ContainsKey(tile.Button)) note("New. Not in the game until you send it.", "Warn");
  }
  void Cover() { Get<Grid>("Overlay").Visibility = Visibility.Visible; Get<Grid>("Everything").IsEnabled = false; }
  double Room(double rest, double most) { return Math.Max(60, Math.Min(most, Get<Grid>("Overlay").ActualHeight - rest)); }
  Action fit;      // keeps the list inside the window while it is resized
  void PickDone() { CloseDialog(); object b; if (named.TryGetValue("Action", out b)) ((Button)b).Focus(); }
  void PickFor(string id) {
    Cover(); Get<Grid>("Overlay").UpdateLayout(); var tile = Cur.Find(id); bool view = id.StartsWith("view"); var on = On(tile.Button); var job = Job(tile.Button); var taken = Taken();
    var find = new TextBox { Margin = new Thickness(0, 10, 0, 8) }; AutomationProperties.SetName(find, "Search actions"); named["Search"] = find;
    var list = new ListBox { Style = St("List"), Height = Room(view ? 285 : 250, 440) }; AutomationProperties.SetName(list, "Actions"); named["List"] = list; fit = delegate { list.Height = Room(view ? 285 : 250, 440); };
    var none = Block("Nothing found. Try another word.", St("Hint")); Action<ListBoxItem> choose = delegate(ListBoxItem i) { if (i != null && i.Tag != null) Choose(id, (string)i.Tag == "" ? null : Actions.Find((string)i.Tag)); };
    var groups = new List<string>(); foreach (var a in Actions.All) if (!groups.Contains(a.Group)) groups.Add(a.Group);
    Action<string, string, string, string, bool> item = delegate(string key, string text, string extra, string where, bool sel) {
      var d = new DockPanel(); if (where != "") { var w = Block(where, St("Lab")); w.FontSize = 13; w.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(w, Dock.Right); d.Children.Add(w); }
      var p = new StackPanel(); p.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }); if (extra != "") { var e = Block(extra, St("Hint")); e.Margin = new Thickness(0, 1, 0, 0); p.Children.Add(e); } d.Children.Add(p);
      var i = new ListBoxItem { Content = d, Tag = key }; AutomationProperties.SetName(i, text + (extra == "" ? "" : ". " + extra) + (where == "" ? "" : ", " + where)); i.MouseLeftButtonUp += delegate { choose(i); }; named["pick:" + key] = i; list.Items.Add(i); if (sel) list.SelectedItem = i;
    };
    Action fill = delegate {
      list.Items.Clear(); var words = Plainly(find.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
      foreach (string k in new List<string>(named.Keys)) if (k.StartsWith("pick:")) named.Remove(k);
      if (words.Length == 0 || words.Length == 1 && "nothing".StartsWith(words[0])) item("", "Nothing", "", on.Count == 0 ? "Now" : "", on.Count == 0);
      foreach (string g in groups) {
        bool head = false;
        foreach (var a in Actions.All) {
          string with = a.With == null ? "" : "Comes with " + List(Actions.Job(a).GetRange(1, a.With.Length).ConvertAll<string>(delegate(GameAction j) { return j.Name; }));
          string text = " " + Plainly(a.Label + " " + a.Name + " " + a.Group + " " + with); if (a.Group != g || view && a.Hold || !Array.TrueForAll(words, delegate(string w) { return text.Contains(" " + w); })) continue;
          if (!head) { head = true; list.Items.Add(new ListBoxItem { Content = new TextBlock { Text = g, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Art.Named("blue"), Margin = new Thickness(0, 6, 0, 0) }, IsEnabled = false }); }
          int b; bool now = job == a; item(a.Id, a.Label, with, now ? "Now" : on.Contains(a.Action) ? "Part of this" : taken.TryGetValue(a.Action, out b) ? SpotOf(b) : "", now);
        }
      }
      bool any = list.Items.Count > 0; none.Visibility = any ? Visibility.Collapsed : Visibility.Visible; list.Visibility = any ? Visibility.Visible : Visibility.Hidden;
      if (words.Length > 0) list.SelectedItem = First(list); if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
    };
    find.TextChanged += delegate { fill(); };
    find.PreviewKeyDown += delegate(object o, KeyEventArgs e) {
      if (e.Key == Key.Down && list.Items.Count > 0) { var i = (ListBoxItem)list.SelectedItem ?? First(list); if (i != null) { i.IsSelected = true; i.Focus(); } e.Handled = true; }
      else if (e.Key == Key.Enter) { if (find.Text.Trim() != "") choose((ListBoxItem)list.SelectedItem); e.Handled = true; } };
    list.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter || e.Key == Key.Space) { choose((ListBoxItem)list.SelectedItem); e.Handled = true; } };
    Page("Action for " + Spot(tile), "", view ? "Type to search. This button only sends a short tap, so actions you have to hold aren’t listed." : "Type to search.", find, none, list); fill();
    Buttons("Cancel", new Action(PickDone)); find.Dispatcher.BeginInvoke(new Action(delegate { find.Focus(); }), DispatcherPriority.Background);
  }
  static string Plainly(string s) { return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", " "); }      // a search matches the start of words, so "all" does not find "automatically"
  static ListBoxItem First(ListBox l) { foreach (ListBoxItem i in l.Items) if (i.IsEnabled) return i; return null; }
  void Choose(string id, GameAction a) {
    var tile = Cur.Find(id); if (a == null ? On(tile.Button).Count == 0 : Job(tile.Button) == a) { PickDone(); return; }      // it already does this: change nothing
    if (a != null && a.Action == "v_eject") {
      Page("Eject", "One press and you’re out", "This ejects you the moment you use this control. The game doesn’t ask first. Only put it where you can’t hit it by accident."); Buttons("Yes, put Eject here", new Action(delegate { Settle(id, a); }), "Pick something else", new Action(delegate { PickFor(id); })); return;
    }
    Settle(id, a);
  }
  // An action can only be on one button, so look at who has it (or a part of it) now
  void Settle(string id, GameAction a) {
    var tile = Cur.Find(id); var empty = new List<int>(); if (a == null) { Assign(id, a, empty); PickDone(); return; }
    var needs = Does(a); var from = new List<int>(); foreach (var t in Taken()) if (needs.Contains(t.Key) && t.Value != tile.Button && !from.Contains(t.Value)) from.Add(t.Value);
    if (from.Count == 0) { Assign(id, a, empty); PickDone(); return; }
    string text = ""; Action back = delegate { PickFor(id); };
    foreach (int b in from) {
      string spot = Named(b), first = char.ToUpper(spot[0]) + spot.Substring(1); var job = Job(b); var lost = On(b).FindAll(needs.Contains);
      if (!Mappable(TileOn(b) ?? new Tile("", "", "", "", b))) { Page(a.Name, List(lost.ConvertAll<string>(Short)) + " is already on " + spot, "That control always keeps its job, so this can’t move. Pick another action."); Buttons("Cancel", new Action(PickDone), "Back to the list", back); return; }
      if (job != null && !needs.Contains(job.Action)) {      // only a companion leaves; the main job stays
        if (Plan.ContainsKey(b)) { Page(a.Name, "This is part of " + job.Name + " on " + spot, job.Name + " is new there and not in the game yet. Send that first, then you can move this part."); Buttons("Cancel", new Action(PickDone), "Back to the list", back); return; }
        text += first + " keeps " + job.Name + ", but without " + List(lost.ConvertAll<string>(Short)) + ". ";
      } else { empty.Add(b); text += first + " is left with nothing. "; }
    }
    var other = TileOn(from[0]); bool swap = from.Count == 1 && Job(from[0]) == a && !id.StartsWith("view") && !other.Id.StartsWith("view");
    Page(a.Name, from.Count == 1 ? (empty.Count == 1 ? "This is already on " : "This is part of " + Job(from[0]).Name + " on ") + Named(from[0]) : "Parts of this are on other controls", "It can only be in one place. If you move it here: " + text + (swap ? "If you swap them, each control gets the other’s job." : ""));
    Action move = delegate { Assign(id, a, empty); PickDone(); };
    if (swap) Buttons("Cancel", new Action(PickDone), "Swap them", new Action(delegate { Change("", delegate { Cur.Swap(id, other.Id); }); PickDone(); }), "Move it here", move); else Buttons("Cancel", new Action(PickDone), "Move it here", move);
  }

  // ---- keeping the unfinished half when the app closes ----
  string PendingHome { get { return IOPath.Combine(home, "pending"); } }
  string PendingFile { get { return IOPath.Combine(PendingHome, "plan.txt"); } }
  bool unsaved;
  void LoadPending() {
    if (!File.Exists(PendingFile) || !File.Exists(IOPath.Combine(PendingHome, @"on-radio\ok"))) return;
    try {
      var l = Layout.Read(Card.LoadCopy(PendingHome));
      foreach (string s in File.ReadAllLines(PendingFile)) { var w = s.Split('\t'); int b; if (w.Length == 3 && int.TryParse(w[1], out b) && (w[2] == "" || Actions.Find(w[2]) != null)) (w[0] == "told" ? told : Plan)[b] = w[2]; else if (s == "owed") owed = true; }
      Cur = l;
    } catch (Unsupported) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
  }
  void SavePending() {
    unsaved = false;
    try {
      if (Plan.Count == 0 && !(owed && Cur.Changes(Sent) > 0)) { owed = false; told.Clear(); if (File.Exists(PendingFile)) File.Delete(PendingFile); return; }
      Card.SaveCopy(PendingHome, Cur.Write(onRadio, Sent)); var b = new StringBuilder(owed ? "owed\r\n" : "");
      foreach (var p in Plan) b.Append("plan\t" + p.Key + "\t" + p.Value + "\r\n"); foreach (var p in told) b.Append("told\t" + p.Key + "\t" + p.Value + "\r\n"); File.WriteAllText(PendingFile, b.ToString());
    } catch (IOException) { unsaved = true; } catch (UnauthorizedAccessException) { unsaved = true; } catch (Unsupported) { }
  }
  bool Told { get { if (Plan.Count == 0) return false; foreach (var p in Plan) { string v; if (!told.TryGetValue(p.Key, out v) || v != p.Value) return false; } return true; } }      // the radio has its half of this plan
  // New files are on the radio, or were read from it
  void Landed(string kind, Layout got) {
    var keep = new Dictionary<int, string>(); foreach (var p in Plan) { string v; if (kind == "send" || kind == "read" && told.TryGetValue(p.Key, out v) && v == p.Value) keep[p.Key] = p.Value; }
    if (kind != "send" && (Cur.Changes(got) != 0 || keep.Count != Plan.Count)) undo.Add(Now());
    Plan.Clear(); foreach (var p in keep) Plan[p.Key] = p.Value; if (kind == "send") { told.Clear(); foreach (var p in keep) told[p.Key] = p.Value; }
    owed = false;
  }

  // ---- the bottom bar ----
  bool TwoParts { get { return game != null && (Plan.Count > 0 || owed && Cur.Changes(Sent) > 0); } }
  void Foot(int n) {
    var go = Get<Button>("Send"); if (!TwoParts) { go.Content = "Send to radio"; return; }
    go.Content = owed && Plan.Count == 0 || n == 0 && Told ? "Finish sending" : "Send changes"; go.IsEnabled = true;
    Get<TextBlock>("Dirty").Text = "Radio: " + (n > 0 ? n + " unsent" : Told ? "done" : "no changes") + ", game: " + (Plan.Count > 0 ? Plan.Count + " unsent" : "done");
  }

  // ---- sending to both. Each half goes as soon as it can, in either order ----
  bool both, armed, gameSeen; string radioErr, gameErr, drawn; List<string> plain = new List<string>();
  Dictionary<int, GameAction> Wanted() { var d = new Dictionary<int, GameAction>(); foreach (var p in Plan) d[p.Key] = p.Value == "" ? null : Actions.Find(p.Value); return d; }
  void Reread() {
    gameErr = ""; plain = new List<string>(); if (Plan.Count == 0) return;
    LoadGame(); if (game == null) { gameErr = gameNote; return; }
    if (Plan.Count > 0) try { plain = game.Preview(Wanted()); } catch (GameError e) { gameErr = e.Message; }
  }
  string Plain { get { return string.Join("\n", plain.ToArray()); } }
  void SendBoth() { both = gameSeen = true; armed = false; radioErr = ""; drawn = null; Reread(); waiting = Both; Both(); }
  void Arm() { string had = Plain; radioErr = ""; if (gameErr != "") Reread(); gameSeen = Plain == had; armed = true; drawn = null; Both(); }
  void Both() {
    if (Busy) return; string d = Drive; bool left = Cur.Changes(Sent) > 0;
    if (armed) {
      if (left && d != null && d.IndexOf('|') < 0) { RadioHalf(d); return; }
      if (Plan.Count > 0 && gameErr == "" && gameSeen && !playing) GameHalf();
      if (!left && (Plan.Count == 0 || gameErr != "" || !gameSeen)) armed = false;
    } else if (Plan.Count > 0 && Stamp(gameFile) != stamp) { Reread(); drawn = null; }
    string key = armed + "|" + d + "|" + playing + "|" + Plan.Count + "|" + left + "|" + radioErr + "|" + gameErr + "|" + gameSeen; if (key != drawn) { drawn = key; DrawBoth(); }
  }
  void RadioHalf(string drive) {
    Busy = true; DrawBoth();
    Work("send", drive, null, delegate { }, delegate(string error, bool conflict, bool repaired, string saved) {
      if (conflict) { both = armed = false; waiting = null; Conflict("Send changes", Plan.Count > 0 ? "Nothing was changed." : "Nothing on the radio was changed. The game already has its half."); return; }
      if (error != null) { radioErr = error; armed = false; }
      drawn = null; Render(); Both();
    });
  }
  void GameHalf() {
    string had = Plain; Reread(); if (gameErr != "" || Plan.Count == 0) return;
    if (Plain != had) { gameSeen = false; return; }      // never write something the list did not show
    bool was = owed; owed = Cur.Changes(Sent) > 0; SavePending();
    try {
      var want = Wanted(); game.Apply(want); var now = new GameBinds(gameFile, home);
      foreach (var w in want) { var on = now.ActionsOn(w.Key); if (w.Value == null ? on.Count > 0 : !Does(w.Value).TrueForAll(on.Contains)) throw new GameError("The game’s file doesn’t show every change. Use Restore backup to go back."); }
      Plan.Clear(); told.Clear(); undo.Clear();      // older steps no longer match the game; Restore backup goes back instead
    } catch (GameError e) { gameErr = e.Message; } catch (IOException) { gameErr = "The game’s file couldn’t be saved. Try again."; } catch (UnauthorizedAccessException) { gameErr = "Windows won’t let the app change the game’s file."; }
    if (gameErr != "") owed = was; string err = gameErr; LoadGame(); gameErr = err; SavePending(); Render();
  }
  FrameworkElement Part(string name, string color, string state, string text, List<string> lines) {
    var p = new StackPanel(); var h = new DockPanel(); h.Children.Add(new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = Art.Named(color), Margin = new Thickness(0, 2, 9, 0), VerticalAlignment = VerticalAlignment.Center });
    h.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Width = 96 }); h.Children.Add(new TextBlock { Text = state, Foreground = Art.Named(color), TextWrapping = TextWrapping.Wrap }); p.Children.Add(h);
    if (text != "") p.Children.Add(Block(text, St("Hint")));
    if (lines != null && lines.Count > 0) {
      var l = new StackPanel(); foreach (string s in lines) { var t = Block("•  " + s, St("Hint")); t.Foreground = Win.Foreground; t.Margin = new Thickness(0, 3, 0, 0); l.Children.Add(t); }
      p.Children.Add(new ScrollViewer { Content = l, MaxHeight = Room(420, 220), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = lines.Count > 4, Margin = new Thickness(0, 6, 0, 0) });
    }
    named["part:" + name] = state + "\n" + text + (lines == null ? "" : "\n" + string.Join("\n", lines.ToArray()));
    return new Border { Style = St("Card"), Margin = new Thickness(0, 12, 0, 0), Child = p };
  }
  void DrawBoth() {
    string d = Drive; bool radio = Cur.Changes(Sent) == 0, done = Plan.Count == 0, two = d != null && d.IndexOf('|') >= 0, one = radio ? Told : done; FrameworkElement a, b;
    if (Busy) a = Part("Radio", "blue", "Sending", "Don’t unplug the radio.", null);
    else if (radio) a = done || Told ? Part("Radio", "green", "Done", "Eject the drive in Windows, then restart the radio and choose USB Joystick. Do that before you start Star Citizen.", null) : Part("Radio", "grey", "Nothing to change", "", null);
    else if (radioErr != "") a = Part("Radio", "coral", "Not finished", radioErr, null);
    else if (d == null) a = Part("Radio", "amber", "Waiting for USB Storage", "Land and get out of the pilot seat before you unplug it. Then plug it back in and choose USB Storage on the radio.", null);
    else if (two) a = Part("Radio", "amber", "Two radios are connected", "Unplug the one you don’t want to change.", null);
    else a = Part("Radio", "blue", "Ready on drive " + d.Substring(0, 2), "Only the Star Citizen files change. The app backs them up first.", null);
    if (done) b = Part("Star Citizen", "green", "Done", "", null);
    else if (gameErr != "") b = Part("Star Citizen", "coral", "Not finished", Friendly(gameErr), null);
    else b = Part("Star Citizen", playing ? "amber" : "blue", playing ? "Waiting for Star Citizen to close" : "Ready", !gameSeen ? "The game’s buttons changed since you last looked. Check this new list, then press Send." : "The app backs up your key bindings first. Then:", plain.ConvertAll<string>(Friendly));
    bool all = radio && done, wait = armed && gameErr == "" && gameSeen;
    Page("Send changes", all ? "All done" : one ? "One half is done" : "", all ? "" : one ? "Until both are done, names on the radio may not match what the buttons do." : "Your changes go to two places. Either one can go first.", a, b);
    if (Busy) return; if (wait && !all) Dlg.Children.Add(Block("The rest goes by itself while this window is open. You can also finish later, even after closing the app.", St("Hint")));
    if (all) Buttons("Close", new Action(CloseDialog)); else if (wait) Buttons("Finish later", new Action(CloseDialog)); else Buttons("Cancel", new Action(CloseDialog), radioErr != "" || gameErr != "" ? "Try again" : "Send", new Action(Arm));
  }

  // ---- putting an older game file back ----
  bool GameBackups { get { return !gameOff && gameFile != null && GameBinds.Backups(home).Count > 0; } }
  void AskRestore() {
    bool g = GameBackups, r = Card.Backups(home).Count > 0; if (!g) { Ask("restore"); return; } if (!r) { AskGameBack(); return; }
    Page("Restore a backup", "What do you want to put back?", "The radio and the game have their own backups. If you changed both, restore both."); Buttons("Cancel", new Action(CloseDialog), "Star Citizen", new Action(AskGameBack), "Radio", new Action(delegate { Ask("restore"); }));
  }
  void AskGameBack() {
    const string title = "Restore Star Citizen’s buttons";
    if (playing) { Page(title, "Close Star Citizen first", "This continues by itself once it’s closed."); Buttons("Cancel", new Action(CloseDialog)); waiting = delegate { if (!playing) { waiting = null; AskGameBack(); } }; return; }
    waiting = delegate { if (playing) { waiting = null; AskGameBack(); } };
    var all = GameBinds.Backups(home); all.Sort(delegate(Card.Backup x, Card.Backup y) { return string.CompareOrdinal(y.Folder, x.Folder); });
    var pick = new ComboBox { Margin = new Thickness(0, 12, 0, 0) }; foreach (var b in all) pick.Items.Add(b.Title); pick.SelectedIndex = 0; AutomationProperties.SetName(pick, "Backup"); named["GameBackup"] = pick;
    Page(title, "", "This puts back all your key bindings from that moment, so keys you changed in the game since then go back too." + (Plan.Count > 0 ? " Game changes you haven’t sent are dropped." : ""), pick);
    Buttons("Cancel", new Action(CloseDialog), "Restore", new Action(delegate {
      waiting = null; string err = "";
      try { new GameBinds(gameFile, home).Restore(all[pick.SelectedIndex].Folder); Plan.Clear(); told.Clear(); undo.Clear(); } catch (GameError e) { err = e.Message; } catch (IOException) { err = "The game’s file couldn’t be saved. Try again."; } catch (UnauthorizedAccessException) { err = "Windows won’t let the app change the game’s file."; }
      LoadGame(); SavePending(); Render();
      if (err != "") { Page(title, "Not finished", Friendly(err)); Buttons("Close", new Action(CloseDialog), "Try again", new Action(AskGameBack)); }
      else { Page(title, "Star Citizen’s buttons are restored", "If names on the radio no longer match, restore the radio’s backup from the same time too."); Buttons("Close", new Action(CloseDialog)); }
    }));
  }

  // ---- the settings card ----
  void WireGame() {
    Get<Button>("GamePick").Click += delegate { ChooseGame(); };
    Get<Grid>("Overlay").SizeChanged += delegate { if (fit != null) fit(); };
    var on = Get<CheckBox>("GameToo"); on.Click += delegate { gameOff = on.IsChecked != true; SaveGameSettings(); FindGame(); Render(); };
    channel = new ComboBox(); AutomationProperties.SetName(channel, "Game version"); Get<StackPanel>("GameFileBox").Children.Add(Row(Block("Version", St("Lab")), 96, channel, null));
    channel.SelectionChanged += delegate { if (updating || channel.SelectedIndex < 0) return; gameFile = gameFiles[channel.SelectedIndex]; SaveGameSettings(); LoadGame(); undo.Clear(); Render(); };
  }
  void ChooseGame() {
    string f = PickFolder(); if (string.IsNullOrEmpty(f)) return; List<string> l; try { l = GameBinds.FindUnder(f); } catch (IOException) { l = new List<string>(); } catch (UnauthorizedAccessException) { l = new List<string>(); }
    if (l.Count == 0) { FindGame(); Render(); var n = Get<TextBlock>("GameFileNote"); n.Style = St("Warn"); n.Text = "There are no Star Citizen key bindings in that folder. Choose the folder called StarCitizen. If the game is new, start it once first."; return; }
    gameFolder = f; string inside = f.TrimEnd('\\') + "\\"; gameFile = l.Find(delegate(string s) { return s.StartsWith(inside, StringComparison.OrdinalIgnoreCase); }) ?? l[0]; SaveGameSettings(); FindGame(); undo.Clear(); Render();
  }
  void RenderGame() {
    Get<Button>("GamePick").Visibility = !gameOff && (gameFile == null || gameFolder != null && Plan.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
    Get<CheckBox>("GameToo").IsChecked = !gameOff; Get<StackPanel>("GameFileBox").Visibility = !gameOff && gameFiles.Count > 1 ? Visibility.Visible : Visibility.Collapsed; channel.IsEnabled = Plan.Count == 0;
    var names = gameFiles.ConvertAll<string>(Channel); for (int i = 0; i < names.Count; i++) if (gameFiles.FindAll(delegate(string s) { return Channel(s) == Channel(gameFiles[i]); }).Count > 1) names[i] = gameFiles[i].Replace("\\" + GameBinds.Inside, ""); bool same = names.Count == channel.Items.Count; for (int i = 0; same && i < names.Count; i++) same = (string)channel.Items[i] == names[i];
    if (!same) { channel.Items.Clear(); foreach (string s in names) channel.Items.Add(s); } channel.SelectedIndex = gameFiles.IndexOf(gameFile);
    var n = Get<TextBlock>("GameFileNote"); string wait = Plan.Count == 0 ? "" : gameOff ? " Changes you haven’t sent to the game wait until you turn this on." : gameFiles.Count > 1 ? " Send or undo your game changes before you pick another version." : "";
    n.Style = St(gameNote != "" ? "Warn" : "Hint"); n.Text = (gameOff ? "Off. The app only changes the radio." : gameNote != "" ? gameNote : "Pick an action for a control, and the app changes it on the radio and in Star Citizen. The game has to be closed for its half.") + wait;
  }
}
