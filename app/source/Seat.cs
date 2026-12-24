// Asks Star Citizen's official telemetry service (Options > Comms > Game Telemetry) whether you are in the
// pilot seat. It is a small gRPC reader on 127.0.0.1:2942. It only listens; it never sends game actions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

class Seat {
  public enum State { NoPassphrase, NoService, Refused, Waiting, OnFoot, Pilot }
  public volatile State Now = State.NoPassphrase;
  readonly string file; readonly int port;
  NetworkStream net; readonly byte[] head = new byte[9];
  public Seat(string passphraseFile, int port) { file = passphraseFile; this.port = port; }

  public void Start() { var t = new Thread(Loop); t.IsBackground = true; t.Start(); }
  void Loop() {
    for (;;) {
      try {
        string pass = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
        if (pass == "") Now = State.NoPassphrase; else Now = Listen(pass);
      } catch (Exception) { Now = State.NoService; }      // game closed, service off, or no frame for 5 seconds
      Thread.Sleep(2000);
    }
  }

  State Listen(string pass) {
    using (var tcp = new TcpClient()) {
      tcp.Connect("127.0.0.1", port); tcp.NoDelay = true; tcp.ReceiveTimeout = 5000; net = tcp.GetStream();
      var hello = new List<byte>(Encoding.ASCII.GetBytes("PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n"));
      hello.AddRange(Frame(4, 0, 0, new byte[] { 0, 1, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 4, 0, 0x40, 0, 0 }));   // no header table, no push, 4 MB window
      hello.AddRange(Frame(8, 0, 0, Int32(0x3f0000)));
      var h = new List<byte>();
      Header(h, 0, ":method", "POST"); Header(h, 0, ":scheme", "http"); Header(h, 0, ":path", "/sc.game.telemetry.v1.GameTelemetryService/TelemetryStream");
      Header(h, 0, ":authority", "127.0.0.1:" + port); Header(h, 0, "content-type", "application/grpc"); Header(h, 0, "te", "trailers");
      Header(h, 0x10, "authorization", "Bearer " + pass);
      hello.AddRange(Frame(1, 4, 1, h.ToArray()));
      hello.AddRange(Frame(0, 1, 1, new byte[5]));        // the request message is empty
      Send(hello.ToArray());

      var data = new List<byte>(); bool any = false; int used = 0;
      for (;;) {
        Read(head, 9);
        int n = head[0] << 16 | head[1] << 8 | head[2], type = head[3], flags = head[4], stream = (head[5] & 0x7f) << 24 | head[6] << 16 | head[7] << 8 | head[8];
        if (n > 1 << 20) throw new IOException();
        var p = new byte[n]; Read(p, n);
        if (type == 4 && (flags & 1) == 0) Send(Frame(4, 1, 0, new byte[0]));
        else if (type == 6 && (flags & 1) == 0) Send(Frame(6, 1, 0, p));
        else if (type == 3 && stream == 1 || type == 7) return any ? State.NoService : State.Refused;
        else if (type == 1 && stream == 1 && (flags & 1) != 0) return any ? State.NoService : State.Refused;
        else if (type == 0 && stream == 1) {
          int from = 0, len = n;
          if ((flags & 8) != 0) { from = 1; len = n - 1 - p[0]; }
          for (int i = 0; i < len; i++) data.Add(p[from + i]);
          used += n;
          if (used > 1 << 20) { Send(Frame(8, 0, 0, Int32(used))); Send(Frame(8, 0, 1, Int32(used))); used = 0; }
          while (data.Count >= 5) {
            int size = data[1] << 24 | data[2] << 16 | data[3] << 8 | data[4];
            if (data[0] != 0 || size < 0 || size > 1 << 22) throw new IOException();
            if (data.Count < 5 + size) break;
            any = true; Now = Decode(data.GetRange(5, size).ToArray()); data.RemoveRange(0, 5 + size);
          }
          if ((flags & 1) != 0) return State.NoService;
        }
      }
    }
  }

  // TelemetryStreamResponse.actor (6) > state (2) > crew_role (2): 1 = pilot or driver
  public static State Decode(byte[] m) {
    byte[] actor = Field(m, 6); if (actor == null) return State.Waiting;      // menus and loading screens
    byte[] state = Field(actor, 2); long role = 0;
    if (state != null) Walk(state, delegate(int f, long v, byte[] b) { if (f == 2 && b == null) role = v; });
    return role == 1 ? State.Pilot : State.OnFoot;
  }
  static byte[] Field(byte[] m, int want) { byte[] r = null; Walk(m, delegate(int f, long v, byte[] b) { if (f == want && b != null) r = b; }); return r; }
  delegate void Found(int field, long value, byte[] bytes);
  static void Walk(byte[] m, Found found) {
    int i = 0;
    while (i < m.Length) {
      long tag = Varint(m, ref i); int kind = (int)(tag & 7), f = (int)(tag >> 3);
      if (kind == 0) found(f, Varint(m, ref i), null);
      else if (kind == 1) i += 8;
      else if (kind == 5) i += 4;
      else if (kind == 2) { long n = Varint(m, ref i); if (n < 0 || n > m.Length - i) throw new IOException(); var b = new byte[n]; Array.Copy(m, i, b, 0, n); i += (int)n; found(f, 0, b); }
      else throw new IOException();
    }
  }
  static long Varint(byte[] m, ref int i) {
    long v = 0; for (int s = 0; s < 64; s += 7) { if (i >= m.Length) throw new IOException(); byte b = m[i++]; v |= (long)(b & 0x7f) << s; if (b < 128) return v; }
    throw new IOException();
  }

  static byte[] Int32(int v) { return new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }; }
  static byte[] Frame(int type, int flags, int stream, byte[] p) {
    var f = new byte[9 + p.Length]; f[0] = (byte)(p.Length >> 16); f[1] = (byte)(p.Length >> 8); f[2] = (byte)p.Length; f[3] = (byte)type; f[4] = (byte)flags;
    Int32(stream).CopyTo(f, 5); p.CopyTo(f, 9); return f;
  }
  static void Header(List<byte> h, byte kind, string name, string value) {      // plain, uncompressed header
    h.Add(kind); foreach (string s in new[] { name, value }) {
      if (s.Length < 127) h.Add((byte)s.Length);
      else { h.Add(127); int r = s.Length - 127; while (r >= 128) { h.Add((byte)(r | 128)); r >>= 7; } h.Add((byte)r); }
      h.AddRange(Encoding.ASCII.GetBytes(s));
    }
  }
  void Send(byte[] b) { net.Write(b, 0, b.Length); }
  void Read(byte[] b, int n) { for (int o = 0; o < n;) { int k = net.Read(b, o, n - o); if (k <= 0) throw new IOException(); o += k; } }
}
