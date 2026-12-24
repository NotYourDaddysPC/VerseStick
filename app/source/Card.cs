using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

class CardError : Exception { public CardError(string m) : base(m) { } }

// The radio's SD card while it is in USB Storage mode. Only ever touches the Star Citizen files.
class Card {
  public const string Widget = @"WIDGETS\SCFlight\main.lua", LayoutFile = @"WIDGETS\SCFlight\layout.lua", LightFile = @"SCRIPTS\RGBLED\dimblu.lua";
  // Compiled copies the radio makes; it would keep using an old one if its clock is ahead of the PC's
  static readonly string[] Compiled = { @"WIDGETS\SCFlight\main.luac", @"WIDGETS\SCFlight\layout.luac", @"SCRIPTS\RGBLED\dimblu.luac" };
  static readonly Encoding Raw = Encoding.GetEncoding(28591);      // keeps every byte as it is
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string a, string b, int flags);

  public static Action<string> BeforeWrite = delegate { };          // the tests use this to pull the plug
  public readonly string Root, ModelFile; public readonly RadioFiles Files; public readonly bool HasNewWidget;
  readonly string home;                                             // the app's data folder on this PC

  // Drive letters that look like an EdgeTX radio
  public static List<string> Radios() {
    var l = new List<string>();
    foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType != DriveType.Network && d.IsReady && LooksLikeRadio(d.Name)) l.Add(d.Name); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    return l;
  }
  public static bool LooksLikeRadio(string root) { return File.Exists(Path.Combine(root, @"RADIO\radio.yml")) && Directory.Exists(Path.Combine(root, "MODELS")) && Directory.Exists(Path.Combine(root, "WIDGETS")); }

  public Card(string root, string home) {
    Root = root; this.home = home;
    var models = new List<string>();
    foreach (string f in Directory.GetFiles(Path.Combine(root, "MODELS"), "*.yml")) if (IsOurs(ReadRaw(f))) models.Add(f);
    if (models.Count == 0 || !File.Exists(At(Widget)) || !File.Exists(At(LightFile))) throw new CardError("This radio doesn’t have the Star Citizen setup on it yet.");
    if (models.Count > 1) throw new CardError("This radio has more than one model called Star Citizen. Rename or delete the extra one on the radio first.");
    ModelFile = @"MODELS\" + Path.GetFileName(models[0]);
    string w = Plain(ReadRaw(At(Widget)));
    HasNewWidget = w == Plain(Assets.Widget);
    if (!HasNewWidget && w != Plain(Assets.OldWidget) && w != Plain(Assets.Widget1) && w != Plain(Assets.Widget2)) throw new CardError("The Star Citizen screen on this radio was changed by hand or by another version, so the app won’t overwrite it.");
    Files = new RadioFiles { Model = ReadRaw(At(ModelFile)), Light = ReadRaw(At(LightFile)), Layout = File.Exists(At(LayoutFile)) ? ReadRaw(At(LayoutFile)) : null };
  }
  public static bool IsOurs(string model) { var m = Regex.Match(model, "(?m)^header:.*\n(?: +.*\n)*?   name: \"([^\"\n]*)\""); return m.Success && m.Groups[1].Value == "Star Citizen"; }
  static string Plain(string s) { return s.Replace("\r", ""); }
  string At(string rel) { return Path.Combine(Root, rel); }
  static string ReadRaw(string f) { return Raw.GetString(File.ReadAllBytes(f)); }

  // ---- backups on this PC: a folder with the files as they were, and a list of them ----
  public class Backup { public string Folder, Title; }
  static string BackupHome(string home) { return Path.Combine(home, "backups"); }
  public static List<Backup> Backups(string home) {
    var l = new List<Backup>(); if (!Directory.Exists(BackupHome(home))) return l;
    foreach (string d in Directory.GetDirectories(BackupHome(home))) { string i = Path.Combine(d, "files.txt"); if (File.Exists(i)) l.Add(new Backup { Folder = d, Title = File.ReadAllLines(i)[0] }); }
    l.Sort(delegate(Backup a, Backup b) { return string.CompareOrdinal(a.Folder, b.Folder); }); return l;
  }
  public string MakeBackup() {
    bool first = Backups(home).Count == 0; DateTime now = DateTime.Now; string name = now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture), dir = Path.Combine(BackupHome(home), name);
    for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(BackupHome(home), name + " (" + i + ")");
    Directory.CreateDirectory(dir);
    var list = new List<string> { (first ? "Original, before your first send, " : "") + now.ToString("MMM d, h:mm:ss tt", CultureInfo.InvariantCulture) };
    foreach (string f in new[] { ModelFile, Widget, LayoutFile, LightFile }) {
      if (!File.Exists(At(f))) { list.Add("-" + f); continue; }
      byte[] b = File.ReadAllBytes(At(f)); string to = Path.Combine(dir, f); Directory.CreateDirectory(Path.GetDirectoryName(to)); Write(to, b);
      if (!Same(File.ReadAllBytes(to), b)) throw new CardError("The backup could not be checked, so nothing on the radio was changed.");
      list.Add("+" + f);
    }
    Write(Path.Combine(dir, "files.txt"), Encoding.UTF8.GetBytes(string.Join("\r\n", list.ToArray())));      // last, so a half-made backup is never used
    return dir;
  }

  // ---- writing ----
  static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
  // The new file is written beside the old one and only then takes its place, so there is never half a file
  static void Write(string path, byte[] data) {
    BeforeWrite(path); string tmp = path + ".new";
    using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { f.Write(data, 0, data.Length); f.Flush(true); }
    BeforeWrite(path + " (rename)");
    if (!MoveFileEx(tmp, path, 1 | 8)) throw new IOException("rename " + Marshal.GetLastWin32Error());
  }
  static void Put(string root, Dictionary<string, byte[]> files, Action<int> step) {
    foreach (string c in Compiled) File.Delete(Path.Combine(root, c));
    foreach (var f in files) { string p = Path.Combine(root, f.Key); if (f.Value == null) { BeforeWrite(p); File.Delete(p); } else if (!File.Exists(p) || !Same(File.ReadAllBytes(p), f.Value)) Write(p, f.Value); }
    step(2);
    foreach (var f in files) { string p = Path.Combine(root, f.Key); if (f.Value == null ? File.Exists(p) : !File.Exists(p) || !Same(File.ReadAllBytes(p), f.Value)) throw new CardError("A file on the radio doesn’t match what was sent."); }
  }
  static Dictionary<string, byte[]> Load(string backup) {
    var d = new Dictionary<string, byte[]>(); string[] list = File.ReadAllLines(Path.Combine(backup, "files.txt"));
    for (int i = 1; i < list.Length; i++) { string f = list[i].Substring(1); d[f] = list[i][0] == '-' ? null : File.ReadAllBytes(Path.Combine(backup, f)); }
    return d;
  }
  // A send that was cut short left a note in its backup, with what each file was going to be. It only belongs to this radio
  // if every file here is still the old one, the new one or a broken one; anything else is another radio, or was changed since.
  public static string CutShort(string root, string home) {
    if (!Directory.Exists(Path.Combine(root, @"WIDGETS\SCFlight"))) return null;
    var all = Backups(home); all.Reverse();
    foreach (var b in all) {
      string note = Path.Combine(b.Folder, NoteName); if (!File.Exists(note)) continue;
      var next = new Dictionary<string, string>(); foreach (string s in File.ReadAllLines(note)) { int t = s.IndexOf('\t'); if (t > 0) next[s.Substring(0, t)] = s.Substring(t + 1); }
      bool ours = true;
      foreach (var f in Load(b.Folder)) {
        string p = Path.Combine(root, f.Key), n; bool model = f.Key.StartsWith(@"MODELS\");
        if (!File.Exists(p)) { if (model && HasModel(root)) ours = false; continue; }
        byte[] now = File.ReadAllBytes(p); if (now.Length == 0 || Array.IndexOf(now, (byte)0) >= 0 || f.Value != null && Same(now, f.Value) || next.TryGetValue(f.Key, out n) && n == Print(now)) continue;
        ours = false;
      }
      if (ours) return b.Folder;
    }
    return null;
  }
  const string NoteName = "unfinished.txt";
  static bool HasModel(string root) { string d = Path.Combine(root, "MODELS"); if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.yml")) if (IsOurs(ReadRaw(f))) return true; return false; }
  static string Print(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return b == null ? "-" : BitConverter.ToString(h.ComputeHash(b)); }
  // Puts the old files back before anything else
  public static bool Repair(string root, string home) {
    string b = CutShort(root, home); if (b == null) return false;
    var files = Load(b); Put(root, files, delegate { });
    foreach (string f in files.Keys) File.Delete(Path.Combine(root, f) + ".new");
    File.Delete(Path.Combine(b, NoteName)); return true;
  }
  void Change(Dictionary<string, byte[]> files, Action<int> step) {
    step(0); string b = MakeBackup();
    step(1); string note = Path.Combine(b, NoteName); var next = new List<string>(); foreach (var f in files) next.Add(f.Key + "\t" + Print(f.Value)); File.WriteAllLines(note, next.ToArray());
    try { Put(Root, files, step); File.Delete(note); }
    catch (Exception e) {
      if (!(e is IOException || e is UnauthorizedAccessException || e is CardError)) throw;
      bool back = false; try { back = Repair(Root, home); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (CardError) { }
      throw new CardError(back ? "Something went wrong while copying, so the app put your old files back. Nothing on the radio changed." : "The radio was unplugged or stopped answering. Some files on it may be incomplete, so don’t fly with it yet. Plug it back in as USB Storage and try again: the app puts the old files back first.");
    }
  }
  public RadioFiles Send(Layout want, Action<int> step) {
    var n = want.Write(Files, Layout.Read(Files)); if (n.Layout == null) n.Layout = want.ToLua();
    var d = new Dictionary<string, byte[]>(); d[LayoutFile] = Raw.GetBytes(n.Layout);
    if (!HasNewWidget) d[Widget] = Raw.GetBytes(Assets.Widget);
    d[LightFile] = Raw.GetBytes(n.Light); d[ModelFile] = Raw.GetBytes(n.Model);
    Change(d, step); return n;
  }
  public RadioFiles Restore(string backup, Action<int> step) {
    var d = Load(backup); foreach (string f in d.Keys) if (f.StartsWith(@"MODELS\") && f != ModelFile) throw new CardError("The Star Citizen model has a different file name now, so this backup can’t be put back automatically.");
    Change(d, step); return new Card(Root, home).Files;
  }

  // ---- the PC's copy of what is on the radio; the HUD shows this ----
  public static RadioFiles LoadCopy(string home) {
    string d = Path.Combine(home, "on-radio");
    try { if (File.Exists(Path.Combine(d, "ok"))) return new RadioFiles { Model = ReadRaw(Path.Combine(d, "model.yml")), Light = ReadRaw(Path.Combine(d, "light.lua")), Layout = File.Exists(Path.Combine(d, "layout.lua")) ? ReadRaw(Path.Combine(d, "layout.lua")) : null }; }
    catch (IOException) { } catch (UnauthorizedAccessException) { }
    return new RadioFiles { Model = Assets.Model, Light = Assets.Light };
  }
  public static void SaveCopy(string home, RadioFiles f) {
    string d = Path.Combine(home, "on-radio"); Directory.CreateDirectory(d); File.Delete(Path.Combine(d, "ok"));
    File.WriteAllBytes(Path.Combine(d, "model.yml"), Raw.GetBytes(f.Model)); File.WriteAllBytes(Path.Combine(d, "light.lua"), Raw.GetBytes(f.Light));
    if (f.Layout == null) File.Delete(Path.Combine(d, "layout.lua")); else File.WriteAllBytes(Path.Combine(d, "layout.lua"), Raw.GetBytes(f.Layout));
    File.WriteAllText(Path.Combine(d, "ok"), "");
  }
}

// Files built into the app
static class Assets {
  public static readonly string Widget = Text("widget"), OldWidget = Text("oldwidget"), Widget1 = Text("widget1"), Widget2 = Text("widget2"), Model = Text("model"), Light = Text("light"), OldLight = Text("oldlight");
  public static Stream Open(string n) { return typeof(Assets).Assembly.GetManifestResourceStream(n); }
  static string Text(string n) { using (var r = new StreamReader(Open(n), Encoding.GetEncoding(28591))) return r.ReadToEnd(); }
}
