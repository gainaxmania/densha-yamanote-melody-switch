using System; using System.IO; using System.IO.Compression; using System.Text; using System.Collections.Generic; using System.Security.Cryptography;
public class Ent { public string Name; public long Off, CS, US; public uint Method; public List<long[]> Blocks = new List<long[]>(); public byte Enc; public byte[] Sha; }
public class Pak {
  public string Path, Mount, Info; public List<Ent> E = new List<Ent>();
  static string FS(BinaryReader r) { int n = r.ReadInt32(); if (n >= 0) return Encoding.UTF8.GetString(r.ReadBytes(n)).TrimEnd('\0'); return Encoding.Unicode.GetString(r.ReadBytes(-2 * n)).TrimEnd('\0'); }
  public Pak(string path) {
    Path = path;
    using (var f = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
      int tl = (int)Math.Min(400, f.Length); f.Seek(-tl, SeekOrigin.End); var t = new BinaryReader(f).ReadBytes(tl);
      int m = -1; for (int i = 0; i + 4 <= tl; i++) if (BitConverter.ToUInt32(t, i) == 0x5A6F12E1) m = i;
      int ver = BitConverter.ToInt32(t, m + 4); long off = BitConverter.ToInt64(t, m + 8), size = BitConverter.ToInt64(t, m + 16);
      byte enc = t[m - 1]; string guid = BitConverter.ToString(t, m - 17, 16);
      f.Seek(off, SeekOrigin.Begin); var ib = new BinaryReader(f).ReadBytes((int)size);
      bool ok = BitConverter.ToString(SHA1.Create().ComputeHash(ib)) == BitConverter.ToString(t, m + 24, 20);
      string comp = Encoding.ASCII.GetString(t, m + 44, tl - m - 44).Replace("\0", " ").Trim();
      Info = "ver=" + ver + " encIndex=" + enc + " guid0=" + (guid.Replace("0", "").Replace("-", "") == "") + " footerTail=" + (tl - m) + " comp=[" + comp + "] indexSha=" + ok;
      if (enc != 0) return;
      var r = new BinaryReader(new MemoryStream(ib)); Mount = FS(r); int n = r.ReadInt32();
      for (int i = 0; i < n; i++) {
        var e = new Ent(); e.Name = FS(r); e.Off = r.ReadInt64(); e.CS = r.ReadInt64(); e.US = r.ReadInt64(); e.Method = r.ReadUInt32(); e.Sha = r.ReadBytes(20);
        if (e.Method != 0) { int k = r.ReadInt32(); for (int j = 0; j < k; j++) e.Blocks.Add(new long[] { r.ReadInt64(), r.ReadInt64() }); }
        e.Enc = r.ReadByte(); r.ReadUInt32(); E.Add(e);
      }
    }
  }
  public string Full(Ent e) { return (Mount + e.Name).Replace("../../../", ""); }
  public byte[] Get(Ent e) {
    using (var f = File.Open(Path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
      var r = new BinaryReader(f);
      if (e.Method == 0) { f.Seek(e.Off + 53, SeekOrigin.Begin); return r.ReadBytes((int)e.US); }
      var o = new MemoryStream();
      foreach (var b in e.Blocks) { f.Seek(e.Off + b[0] + 2, SeekOrigin.Begin); var c = r.ReadBytes((int)(b[1] - b[0] - 2)); using (var d = new DeflateStream(new MemoryStream(c), CompressionMode.Decompress)) d.CopyTo(o); }
      return o.ToArray();
    }
  }
}
