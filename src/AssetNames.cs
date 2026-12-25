using System; using System.Collections.Generic; using System.IO; using System.Text;
// Adds names to a cooked UE 4.24 .uasset header and shifts every offset. The .uexp does not change.
public static class AssetNames {
  static uint[] dep = new uint[256], crc = new uint[256];
  static AssetNames() { for (uint i = 0; i < 256; i++) { uint c = i << 24; for (int k = 0; k < 8; k++) c = (c & 0x80000000) != 0 ? (c << 1) ^ 0x04C11DB7 : c << 1; dep[i] = c; uint d = i; for (int k = 0; k < 8; k++) d = (d & 1) != 0 ? (d >> 1) ^ 0xEDB88320 : d >> 1; crc[i] = d; } }
  public static uint Hash(string s) { uint a = 0; foreach (char ch in s) { uint c = (ch >= 'a' && ch <= 'z') ? (uint)(ch - 32) : ch; a = ((a >> 8) & 0xFFFFFF) ^ dep[(a ^ c) & 0xFF]; }
    uint b = 0xFFFFFFFF; foreach (char ch in s) { uint c = ch; for (int k = 0; k < 4; k++) { b = (b >> 8) ^ crc[(b ^ c) & 0xFF]; c >>= 8; } } b = ~b; return (a & 0xFFFF) | (b << 16); }
  static int I(byte[] b, int o) { return BitConverter.ToInt32(b, o); }
  static void Add(byte[] b, int o, int d, bool zeroOk) { int v = I(b, o); if (v == 0 && zeroOk) return; if (v == 0) throw new Exception("zero offset @" + o.ToString("X")); BitConverter.GetBytes(v + d).CopyTo(b, o); }
  static void Add64(byte[] b, int o, int d) { BitConverter.GetBytes(BitConverter.ToInt64(b, o) + d).CopyTo(b, o); }
  public static List<string> Names(byte[] a, out int end, out int badHash) { int n = I(a, 0x29), p = I(a, 0x2D); badHash = 0; var r = new List<string>(); for (int i = 0; i < n; i++) { int l = I(a, p); p += 4; string s; if (l < 0) { s = Encoding.Unicode.GetString(a, p, -2 * l - 2); p += -2 * l; } else { s = Encoding.UTF8.GetString(a, p, l - 1); p += l; } if (Hash(s) != (uint)I(a, p)) badHash++; p += 4; r.Add(s); } end = p; return r; }
  public static void Check(byte[] a, long uexpLen) { if ((uint)I(a, 0) != 0x9E2A83C1 || I(a, 0x18) != a.Length || I(a, 0x2D) != 0xC1 || I(a, 0x6D) != 1 || I(a, 0x71) != I(a, 0x39) || I(a, 0x75) != I(a, 0x29) || BitConverter.ToInt64(a, 0xA9) != a.Length + uexpLen - 4) throw new Exception("unexpected header layout"); if ((I(a, 0x49) - I(a, 0x3D)) != 104 * I(a, 0x39)) throw new Exception("export stride"); }
  public static byte[] AddNames(byte[] src, long uexpLen, string[] add) { Check(src, uexpLen); int end, bad; var have = Names(src, out end, out bad); if (end != I(src, 0x45)) throw new Exception("imports do not follow names");
    var m = new MemoryStream(); var w = new BinaryWriter(m); int cnt = 0; foreach (var s in add) { if (have.Contains(s)) continue; w.Write(s.Length + 1); w.Write(Encoding.ASCII.GetBytes(s)); w.Write((byte)0); w.Write(Hash(s)); cnt++; }
    byte[] x = m.ToArray(); int d = x.Length; var r = new byte[src.Length + d]; Array.Copy(src, 0, r, 0, end); x.CopyTo(r, end); Array.Copy(src, end, r, end + d, src.Length - end);
    int n = I(src, 0x29) + cnt; BitConverter.GetBytes(n).CopyTo(r, 0x29); BitConverter.GetBytes(n).CopyTo(r, 0x75);
    Add(r, 0x18, d, false); Add(r, 0x3D, d, false); Add(r, 0x45, d, false); Add(r, 0x49, d, false); foreach (int o in new[] { 0x51, 0x55, 0x59, 0xB1 }) Add(r, o, d, true); Add(r, 0xA5, d, false); Add64(r, 0xA9, d); Add(r, 0xBD, d, false);
    int eo = I(r, 0x3D), ec = I(r, 0x39); for (int i = 0; i < ec; i++) Add64(r, eo + 104 * i + 36, d); Check(r, uexpLen); return r; }
}
