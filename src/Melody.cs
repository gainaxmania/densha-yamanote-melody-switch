using System; using System.Collections.Generic; using System.IO; using System.Text;
// Adds melody cues to the game's std_se.acb. Needs AcbBuilder.cs.
public static class MelodyAcb {
  static int[] Hca(byte[] h) { for (int i = 0; i < 4; i++) if ((h[i] & 0x7f) != "HCA\0"[i]) throw new Exception("not HCA"); int fr = h[16] << 24 | h[17] << 16 | h[18] << 8 | h[19]; return new[] { h[12], h[13] << 16 | h[14] << 8 | h[15], fr * 1024 - (h[20] << 8 | h[21]) - (h[22] << 8 | h[23]) }; }
  static byte[] W(int v) { return new[] { (byte)(v >> 8), (byte)v }; }
  static Dictionary<string, object> R(params object[] v) { var r = new Dictionary<string, object>(); for (int i = 0; i < v.Length; i += 2) r[(string)v[i]] = v[i + 1]; return r; }
  static List<byte[]> Streams(byte[] a) { int n = BitConverter.ToInt32(a, 8), al = BitConverter.ToUInt16(a, 12), o = 16 + n * 2; var l = new List<byte[]>(); for (int i = 0; i < n; i++) { long s = ((long)BitConverter.ToUInt32(a, o + i * 4) + al - 1) / al * al, e = BitConverter.ToUInt32(a, o + i * 4 + 4); var b = new byte[e - s]; Array.Copy(a, s, b, 0, b.Length); l.Add(b); } return l; }
  static byte[] Awb(byte[] like, List<byte[]> st) { int c; var e = new byte[20]; Array.Copy(like, e, 16); Array.Clear(e, 8, 4); return AcbBuilder.RebuildAfs2(e, st, out c); }
  static bool Eq(byte[] x, byte[] y) { if (x.Length != y.Length) return false; for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false; return true; }
  public static void Build(string game, string hcaDir, string output) {
    var root = AcbBuilder.UtfTable.Parse(File.ReadAllBytes(game), 0); var g = root.Rows[0]; var t = new Dictionary<string, AcbBuilder.UtfTable>();
    foreach (var n in new[] { "CueTable", "CueNameTable", "WaveformTable", "SynthTable", "TrackTable", "TrackEventTable", "SequenceTable" }) t[n] = AcbBuilder.UtfTable.Parse((byte[])g[n], 0);
    foreach (var c in t["CueTable"].Rows) if (Convert.ToInt64(c["CueId"]) > 10200) throw new Exception("std_se.acb is already patched; use the original file from the game dump");
    var awb = (byte[])g["AwbFile"]; var st = Streams(awb); int old = st.Count; if (!Eq(Awb(awb, st), awb)) throw new Exception("this std_se.acb has an unexpected layout");
    t["WaveformTable"].GetCol("EncodeType").Storage = 0x50; // stored per row, as in the build tested on the console
    ushort none = 65535; var no = new byte[0]; var files = new List<string>(Directory.GetFiles(hcaDir, "*.hca")); files.Sort(StringComparer.Ordinal);
    foreach (var f in files) { int id = int.Parse(Path.GetFileNameWithoutExtension(f)); var h = File.ReadAllBytes(f); var i = Hca(h); if (i[0] != 1 || i[1] != 44100) throw new Exception("format of " + f);
      int cue = t["CueTable"].Rows.Count, seq = t["SequenceTable"].Rows.Count, trk = t["TrackTable"].Rows.Count, ev = t["TrackEventTable"].Rows.Count, syn = t["SynthTable"].Rows.Count, wf = t["WaveformTable"].Rows.Count;
      // LoopFlag 1 = play once. Command indexes 13-15 are those of the game's own platform sounds.
      t["WaveformTable"].Rows.Add(R("MemoryAwbId", (ushort)st.Count, "EncodeType", (byte)2, "Streaming", (byte)0, "NumChannels", (byte)1, "LoopFlag", (byte)1, "SamplingRate", (ushort)i[1], "NumSamples", (uint)i[2], "ExtensionData", none, "StreamAwbPortNo", none, "StreamAwbId", none)); st.Add(h);
      t["SynthTable"].Rows.Add(R("Type", (byte)0, "VoiceLimitGroupName", "", "CommandIndex", (ushort)14, "ReferenceItems", new byte[] { 0, 1, W(wf)[0], W(wf)[1] }, "LocalAisacs", no, "GlobalAisacStartIndex", none, "GlobalAisacNumRefs", (ushort)0, "ControlWorkArea1", (ushort)syn, "ControlWorkArea2", (ushort)syn, "TrackValues", no, "ParameterPallet", none, "ActionTrackStartIndex", none, "NumActionTracks", (ushort)0));
      t["TrackEventTable"].Rows.Add(R("Command", new byte[] { 7, 0xD0, 4, 0, 2, W(syn)[0], W(syn)[1], 0, 0, 0 }));
      t["TrackTable"].Rows.Add(R("EventIndex", (ushort)ev, "CommandIndex", (ushort)15, "LocalAisacs", no, "GlobalAisacStartIndex", none, "GlobalAisacNumRefs", (ushort)0, "ParameterPallet", none, "TargetType", (byte)0, "TargetName", "", "TargetId", 4294967295u, "TargetAcbName", "", "Scope", (byte)0, "TargetTrackNo", none));
      t["SequenceTable"].Rows.Add(R("PlaybackRatio", (ushort)100, "NumTracks", (ushort)1, "TrackIndex", W(trk), "CommandIndex", (ushort)13, "LocalAisacs", no, "GlobalAisacStartIndex", none, "GlobalAisacNumRefs", (ushort)0, "ParameterPallet", none, "ActionTrackStartIndex", none, "NumActionTracks", (ushort)0, "TrackValues", no, "Type", (byte)0, "ControlWorkArea1", (ushort)seq, "ControlWorkArea2", (ushort)seq));
      t["CueTable"].Rows.Add(R("CueId", (uint)id, "ReferenceType", (byte)3, "ReferenceIndex", (ushort)seq, "UserData", "", "Worksize", (ushort)0, "AisacControlMap", no, "Length", (uint)Math.Round(i[2] * 1000.0 / i[1]), "NumAisacControlMaps", (byte)0, "HeaderVisibility", (byte)1));
      t["CueNameTable"].Rows.Add(R("CueName", "yamate" + (id - 10200).ToString("D2"), "CueIndex", (ushort)cue)); }
    t["CueNameTable"].Rows.Sort((a, b) => StringComparer.Ordinal.Compare((string)a["CueName"], (string)b["CueName"]));
    foreach (var n in t.Keys) g[n] = t[n].Serialize(1, 4); g["AwbFile"] = Awb(awb, st); var o = root.Serialize(32, 32); if (root.GetCol("Size") != null && Convert.ToUInt32(g["Size"]) != 0) { g["Size"] = (uint)o.Length; o = root.Serialize(32, 32); } File.WriteAllBytes(output, o);
    var back = Streams((byte[])AcbBuilder.UtfTable.Parse(File.ReadAllBytes(output), 0).Rows[0]["AwbFile"]); if (back.Count != st.Count) throw new Exception("written file differs"); for (int i = 0; i < st.Count; i++) if (!Eq(back[i], st[i])) throw new Exception("written stream " + i + " differs");
    Console.WriteLine("std_se.acb: {0} game sounds kept, {1} melodies added", old, files.Count); }
  // Rebuilds an edited asset from the original: "C offset length" copies original bytes, "I hex" inserts new ones.
  public static void Delta(string original, string delta, string output) { var a = File.ReadAllBytes(original); using (var o = File.Create(output)) foreach (var l in File.ReadAllLines(delta)) { var p = l.Split(' '); if (p[0] == "C") o.Write(a, int.Parse(p[1]), int.Parse(p[2])); else if (p[0] == "I") for (int i = 0; i < p[1].Length; i += 2) o.WriteByte(Convert.ToByte(p[1].Substring(i, 2), 16)); } }
}