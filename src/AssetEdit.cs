using System; using System.Collections.Generic; using System.IO; using System.Text;
// Edits blueprint functions of a cooked UE 4.24 asset (.uasset + .uexp). Needs AssetNames.cs.
// New code goes to the end of a function and is entered through a jump that replaces an instruction of the same in-memory size,
// so every existing jump target stays valid. Newly referenced objects are added to the export's preload dependencies.
public class AssetEdit {
  public byte[] A, X; public List<string> Names;
  static int I(byte[] b, int o) { return BitConverter.ToInt32(b, o); } static void W(byte[] b, int o, int v) { BitConverter.GetBytes(v).CopyTo(b, o); }
  static long L(byte[] b, int o) { return BitConverter.ToInt64(b, o); } static void W64(byte[] b, int o, long v) { BitConverter.GetBytes(v).CopyTo(b, o); }
  public AssetEdit(string uasset, string[] names) { X = File.ReadAllBytes(Path.ChangeExtension(uasset, ".uexp")); A = AssetNames.AddNames(File.ReadAllBytes(uasset), X.Length, names); int e, h; Names = AssetNames.Names(A, out e, out h); if (h != 0) throw new Exception("name hash");
    if (I(A, 0xBD) + 4 * I(A, 0xB9) != A.Length) throw new Exception("preload dependencies are not last"); if (Imp0 + 28 * ImpN != Exp0) throw new Exception("exports do not follow imports"); }
  int ExpN { get { return I(A, 0x39); } } int Exp0 { get { return I(A, 0x3D); } } int ImpN { get { return I(A, 0x41); } } int Imp0 { get { return I(A, 0x45); } }
  string Nm(int o) { int n = I(A, o + 4); return Names[I(A, o)] + (n > 0 ? "_" + (n - 1) : ""); }
  public int Name(string s) { int i = Names.IndexOf(s); if (i < 0) throw new Exception("name " + s); return i; }
  public string ObjName(int i) { return i < 0 ? Nm(Imp0 + 28 * (-i - 1) + 20) : Nm(Exp0 + 104 * (i - 1) + 16); }
  public int Outer(int i) { return i < 0 ? I(A, Imp0 + 28 * (-i - 1) + 16) : I(A, Exp0 + 104 * (i - 1) + 12); }
  // finds an object by name, optionally by the name of its outer; must be unique
  public int Find(string name, string outer) { var r = new List<int>(); for (int i = 1; i <= ExpN; i++) if (ObjName(i) == name && (outer == null || (Outer(i) != 0 && ObjName(Outer(i)) == outer))) r.Add(i); for (int i = 1; i <= ImpN; i++) if (ObjName(-i) == name && (outer == null || (Outer(-i) != 0 && ObjName(Outer(-i)) == outer))) r.Add(-i); if (r.Count != 1) throw new Exception(name + " in " + outer + ": " + r.Count + " matches"); return r[0]; }
  int FindFunc(string name) { int r = 0; for (int i = 1; i <= ExpN; i++) { int c = I(A, Exp0 + 104 * (i - 1)); if (ObjName(i) == name && c < 0 && ObjName(c) == "Function") { if (r != 0) throw new Exception("two functions " + name); r = i; } } if (r == 0) throw new Exception("no function " + name); return r; }
  void Shift(int at, int d) { // offsets stored in the header that point at or behind 'at'
    W(A, 0x18, I(A, 0x18) + d); foreach (int o in new[] { 0x3D, 0x45, 0x49, 0x51, 0x55, 0x59, 0xA5, 0xB1, 0xBD }) { int v = I(A, o); if (v != 0 && v >= at) W(A, o, v + d); } W64(A, 0xA9, L(A, 0xA9) + d); }
  void Insert(int at, byte[] b) { var r = new byte[A.Length + b.Length]; Array.Copy(A, 0, r, 0, at); b.CopyTo(r, at); Array.Copy(A, at, r, at + b.Length, A.Length - at); A = r; }
  public int AddImport(string clsPkg, string cls, int outer, string name) { for (int i = 1; i <= ImpN; i++) if (ObjName(-i) == name && Outer(-i) == outer) return -i; int at = Exp0; var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(Name(clsPkg)); w.Write(0); w.Write(Name(cls)); w.Write(0); w.Write(outer); w.Write(Name(name)); w.Write(0);
    Insert(at, m.ToArray()); int io = Imp0; Shift(at, 28); if (Imp0 != io) throw new Exception("import offset moved"); W(A, 0x41, ImpN + 1); for (int e = 0; e < ExpN; e++) { int o = Exp0 + 104 * e + 36; W64(A, o, L(A, o) + 28); } return -ImpN; }
  // ---- code writer. S = serialized bytes, Mem = size in memory (object pointers 8 bytes, names 12)
  public class Code { public AssetEdit E; public List<byte> S = new List<byte>(); public int Mem; public List<int> Refs = new List<int>(); public Dictionary<string, int> At = new Dictionary<string, int>(); Dictionary<string, int> known;
    public Code(AssetEdit e, int mem, Dictionary<string, int> k) { E = e; Mem = mem; known = k; }
    public void B(params int[] v) { foreach (int x in v) { S.Add((byte)x); Mem++; } } public void Int(int v) { S.AddRange(BitConverter.GetBytes(v)); Mem += 4; }
    public void Ptr(int i) { S.AddRange(BitConverter.GetBytes(i)); Mem += 8; if (i != 0 && !Refs.Contains(i)) Refs.Add(i); } public void Nam(string s) { S.AddRange(BitConverter.GetBytes(E.Name(s))); S.AddRange(BitConverter.GetBytes(0)); Mem += 12; }
    public void Mark(string l) { At[l] = Mem; } int T(string l) { int v; return known != null && known.TryGetValue(l, out v) ? v : 0; }
    public void Goto(string l) { B(6); Int(T(l)); } public void Goto(int m) { B(6); Int(m); } public void IfNot(string l, Action c) { B(7); Int(T(l)); c(); } public void Push(int m) { B(0x4C); Int(m); } public void Ret() { B(4, 0x0B); }
    public void Local(int p) { B(0); Ptr(p); } public void Inst(int p) { B(1); Ptr(p); } public void Out(int p) { B(0x48); Ptr(p); } public void Obj(int p) { B(0x20); Ptr(p); } public void Num(int v) { B(0x1D); Int(v); } public void Bool(bool v) { B(v ? 0x27 : 0x28); } public void Self() { B(0x17); }
    public void LetBool(Action l, Action r) { B(0x14); l(); r(); } public void Let(int p, Action l, Action r) { B(0x0F); Ptr(p); l(); r(); }
    public void Ctx(Action o, int rval, Action inner) { B(0x19); o(); int s = S.Count; Int(0); Ptr(rval); int m = Mem; inner(); BitConverter.GetBytes(Mem - m).CopyToList(S, s); }
    void Args(Action[] a) { foreach (var x in a) x(); B(0x16); }
    public void Math(int f, params Action[] a) { B(0x68); Ptr(f); Args(a); } public void Final(int f, params Action[] a) { B(0x1C); Ptr(f); Args(a); } public void Native(string n, params Action[] a) { B(0x1B); Nam(n); Args(a); } public void Script(string n, params Action[] a) { B(0x45); Nam(n); Args(a); }
    void Str8(string s) { B(0x1F); foreach (char c in s) B(c); B(0); } public void Text(string s, string key) { B(0x29, 1); B(0x34); foreach (char c in s) { B(c & 255, c >> 8); } B(0, 0); Str8(key); Str8(""); } }
  public class Swap { public int Ser; public byte[] Old, New; public Swap(int ser, byte[] o, byte[] n) { Ser = ser; Old = o; New = n; } }
  int ScriptAt(int e, out int buf, out int ser) { int p = (int)(L(A, Exp0 + 104 * (e - 1) + 36) - A.Length); if (Names[I(X, p)] != "None") throw new Exception("function layout"); p += 16; p += 4 + 4 * I(X, p); buf = I(X, p); ser = I(X, p + 4); return p + 8; }
  static byte[] Cut(byte[] b, int o, int n) { var r = new byte[n]; Array.Copy(b, o, r, 0, n); return r; }
  // swaps: same size in memory. tail(code): appended before EndOfScript; swaps may use labels of the tail through the 'at' dictionary.
  public void Patch(string func, Func<Dictionary<string, int>, Swap[]> swaps, Action<Code> tail) { int e = FindFunc(func), buf, ser, p = ScriptAt(e, out buf, out ser); if (X[p + ser - 1] != 0x53) throw new Exception("no EndOfScript");
    var c1 = new Code(this, buf - 1, null); tail(c1); var c = new Code(this, buf - 1, c1.At); tail(c); if (c.Mem != c1.Mem) throw new Exception("unstable code");
    var s = new List<byte>(Cut(X, p, ser - 1)); var sw = new List<Swap>(swaps(c.At)); sw.Sort((a, b) => b.Ser.CompareTo(a.Ser)); foreach (var w in sw) { for (int i = 0; i < w.Old.Length; i++) if (s[w.Ser + i] != w.Old[i]) throw new Exception(func + " differs at " + (w.Ser + i)); s.RemoveRange(w.Ser, w.Old.Length); s.InsertRange(w.Ser, w.New); } s.AddRange(c.S); s.Add(0x53);
    SetScript(e, p, ser, s.ToArray(), c.Mem + 1); AddDeps(e, c.Refs); }
  public void Replace(string func, Action<Code> body) { int e = FindFunc(func), buf, ser, p = ScriptAt(e, out buf, out ser); var c1 = new Code(this, 0, null); body(c1); var c = new Code(this, 0, c1.At); body(c); c.B(0x53); SetScript(e, p, ser, c.S.ToArray(), c.Mem); AddDeps(e, c.Refs); }
  void SetScript(int e, int p, int ser, byte[] s, int mem) { int d = s.Length - ser; var r = new byte[X.Length + d]; Array.Copy(X, 0, r, 0, p); s.CopyTo(r, p); Array.Copy(X, p + ser, r, p + s.Length, X.Length - p - ser); W(r, p - 8, mem); W(r, p - 4, s.Length); X = r;
    int eo = Exp0 + 104 * (e - 1); long at = L(A, eo + 36); W64(A, eo + 28, L(A, eo + 28) + d); for (int i = 0; i < ExpN; i++) { int o = Exp0 + 104 * i + 36; if (L(A, o) > at) W64(A, o, L(A, o) + d); } W64(A, 0xA9, L(A, 0xA9) + d); }
  void AddDeps(int e, List<int> refs) { int o = Exp0 + 104 * (e - 1), first = I(A, o + 84), n1 = I(A, o + 88), n2 = I(A, o + 92), n = n1 + n2 + I(A, o + 96) + I(A, o + 100), po = I(A, 0xBD); var l = new List<int>(); for (int i = 0; i < n; i++) l.Add(I(A, po + 4 * (first + i)));
    var add = new List<int>(); foreach (int r in refs) for (int q = r; q != 0; q = q < 0 ? Outer(q) : 0) if (q != e && !l.Contains(q) && !add.Contains(q) && !(q < 0 && Outer(q) == 0)) add.Add(q); if (add.Count == 0) return; l.InsertRange(n1 + n2, add);
    int c = I(A, 0xB9), d = 4 * l.Count; var b = new byte[d]; for (int i = 0; i < l.Count; i++) W(b, 4 * i, l[i]); int end = A.Length; Insert(end, b); W(A, 0x18, A.Length); W64(A, 0xA9, L(A, 0xA9) + d); W(A, 0xB9, c + l.Count); for (int i = 0; i < ExpN; i++) { int q = Exp0 + 104 * i + 36; W64(A, q, L(A, q) + d); } W(A, o + 84, c); W(A, o + 92, n2 + add.Count); }
  public void Save(string uasset) { AssetNames.Check(A, X.Length); long end = A.Length; for (int i = 0; i < ExpN; i++) { int o = Exp0 + 104 * i; if (L(A, o + 36) != end) throw new Exception("export " + (i + 1) + " offset"); end += L(A, o + 28); } if (end != A.Length + X.Length - 4) throw new Exception("export sizes"); if (I(A, 0xBD) + 4 * I(A, 0xB9) != A.Length) throw new Exception("preload end");
    Directory.CreateDirectory(Path.GetDirectoryName(uasset)); File.WriteAllBytes(uasset, A); File.WriteAllBytes(Path.ChangeExtension(uasset, ".uexp"), X); }
}
public static class CodeExt { public static void CopyToList(this byte[] b, List<byte> s, int at) { for (int i = 0; i < b.Length; i++) s[at + i] = b[i]; } }

// The three edits of the past/current switch.
public static class MelodySwitch {
  static byte[] I(int v) { return BitConverter.GetBytes(v); } static byte[] J(params object[] v) { var r = new List<byte>(); foreach (var o in v) { if (o is byte[]) r.AddRange((byte[])o); else r.Add((byte)(int)o); } return r.ToArray(); }
  // DoesSaveGameExist(out Exists) -> "is current mode"; GetSaveGameVersion() -> toggle. Mode = length of SaveGameReservedData (0 past, 1 current).
  public static void Handler(string src, string dst) { var e = new AssetEdit(src, new[] { "/Script/CoreUObject", "/Script/Engine", "Class", "Function", "ArrayProperty", "KismetArrayLibrary", "Default__KismetArrayLibrary", "Array_Length", "Array_Resize", "SaveGameReservedData", "Greater_IntInt", "Add_IntInt", "Percent_IntInt" });
    string co = "/Script/CoreUObject"; int eng = e.Find("/Script/Engine", null), math = e.Find("KismetMathLibrary", null), cls = e.Find("DgocSaveGame", "/Script/TG4AC"), valid = e.Find("IsValid", "KismetSystemLibrary"), save = e.Find("DgocSaveGame", "DgocSaveGameHandler_C");
    int al = e.AddImport(co, "Class", eng, "KismetArrayLibrary"), ad = e.AddImport("/Script/Engine", "KismetArrayLibrary", eng, "Default__KismetArrayLibrary"), len = e.AddImport(co, "Function", al, "Array_Length"), rs = e.AddImport(co, "Function", al, "Array_Resize"), res = e.AddImport(co, "ArrayProperty", cls, "SaveGameReservedData"), gt = e.AddImport(co, "Function", math, "Greater_IntInt"), plus = e.AddImport(co, "Function", math, "Add_IntInt"), mod = e.AddImport(co, "Function", math, "Percent_IntInt"), exists = e.Find("Exists", "DoesSaveGameExist");
    Func<AssetEdit.Code, Action> arr = c => () => c.Ctx(() => c.Inst(save), res, () => c.Inst(res)); Func<AssetEdit.Code, Action> n = c => () => c.Ctx(() => c.Obj(ad), 0, () => c.Final(len, arr(c)));
    e.Replace("DoesSaveGameExist", c => { c.LetBool(() => c.Out(exists), () => c.Bool(false)); c.IfNot("end", () => c.Math(valid, () => c.Inst(save))); c.LetBool(() => c.Out(exists), () => c.Math(gt, n(c), () => c.Num(0))); c.Mark("end"); c.Ret(); });
    e.Replace("GetSaveGameVersion", c => { c.IfNot("end", () => c.Math(valid, () => c.Inst(save))); c.Ctx(() => c.Obj(ad), 0, () => c.Final(rs, arr(c), () => c.Math(mod, () => c.Math(plus, n(c), () => c.Num(1)), () => c.Num(2)))); c.Mark("end"); c.Ret(); });
    e.Save(dst); }
  // Setup: StationMelody above 65535 holds past + current * 65536; replace it by the one the player chose.
  public static void Melody(string src, string dst) { var e = new AssetEdit(src, new[] { "/Script/CoreUObject", "Function", "Greater_IntInt", "Divide_IntInt", "Percent_IntInt", "GetGameInstanceBP", "GetDgocSaveGameHandler", "DoesSaveGameExist" });
    int math = e.Find("KismetMathLibrary", null), gt = e.AddImport("/Script/CoreUObject", "Function", math, "Greater_IntInt"), div = e.AddImport("/Script/CoreUObject", "Function", math, "Divide_IntInt"), mod = e.AddImport("/Script/CoreUObject", "Function", math, "Percent_IntInt");
    int sm = e.Find("StationMelody_25_7C4FA8BA4445DAB7A83C6AA083B1752E", null), dir = e.Find("SoundDirector", null), ann = e.Find("AnnounceData", null), util = e.Find("Default__UtilityFunction_C", null), cur = e.Find("CallFunc_GetDataTableRowFromName_ReturnValue", "Setup"), gi = e.Find("CallFunc_GetListener_Target", "Setup");
    e.Patch("Setup", at => new[] { new AssetEdit.Swap(0, J(0x4C, I(534)), J(6, I(at["start"]))) }, c => { Action v = () => { c.B(0x42); c.Ptr(sm); c.Ctx(() => c.Inst(dir), ann, () => c.Inst(ann)); };
      c.Mark("start"); c.IfNot("done", () => c.Math(gt, v, () => c.Num(65535))); c.LetBool(() => c.Local(cur), () => c.Bool(false));
      c.Ctx(() => c.Obj(util), 0, () => c.Script("GetGameInstanceBP", c.Self, () => c.Local(gi)));
      c.Ctx(() => c.Ctx(() => c.Local(gi), 0, () => c.Script("GetDgocSaveGameHandler")), 0, () => c.Script("DoesSaveGameExist", () => c.Local(cur)));
      c.IfNot("past", () => c.Local(cur)); c.Let(sm, v, () => c.Math(div, v, () => c.Num(65536))); c.Goto("done");
      c.Mark("past"); c.Let(sm, v, () => c.Math(mod, v, () => c.Num(65536))); c.Mark("done"); c.Push(534); c.Goto(5); });
    e.Save(dst); }
  // Sound settings: the title row above the driver voice becomes cursor position -1.
  public static void Screen(string src, string dst, string[] text) { var e = new AssetEdit(src, new[] { "GetParent", "GetDgocSaveGameHandler", "DoesSaveGameExist", "GetSaveGameVersion" });
    int eq = e.Find("EqualEqual_IntInt", null), ne = e.Find("NotEqual_IntInt", null), child = e.Find("GetChildAt", null), pos = e.Find("SettingItemCursorIndex", null), gi = e.Find("GameInstance", null), img = e.Find("Image_Frame_DriverVoiceType", "WI_Option_SoundConfig_C"), cur = e.Find("CallFunc_LessEqual_IntInt_ReturnValue", "UpdateAllSettingDisplay"), cmp = e.Find("K2Node_SwitchInteger_CmpSuccess_1", "ChangeSettingItem"), range = e.Find("InRange_IntInt", null);
    Func<AssetEdit.Code, Action> hand = c => () => c.Ctx(() => c.Inst(gi), 0, () => c.Script("GetDgocSaveGameHandler")); Func<AssetEdit.Code, Action> atTitle = c => () => c.Math(eq, () => c.Inst(pos), () => c.Num(-1));
    Action<AssetEdit.Code, int> title = (c, k) => { Action p1 = () => c.Ctx(() => c.Inst(img), 0, () => c.Native("GetParent")), p2 = () => c.Ctx(p1, 0, () => c.Native("GetParent")), row = () => c.Ctx(p2, 0, () => c.Final(child, () => c.Num(0))), tx = () => c.Ctx(row, 0, () => c.Final(child, () => c.Num(2))); c.Ctx(tx, 0, () => c.Native("SetText", () => c.Text(text[k], "MelodySwitch" + k))); c.Ret(); };
    e.Patch("UpdateAllSettingDisplay", at => new[] { new AssetEdit.Swap(0, J(0x4C, I(180)), J(0x4C, I(at["start"]))) }, c => { c.Mark("start"); c.LetBool(() => c.Local(cur), () => c.Bool(false)); c.Ctx(hand(c), 0, () => c.Script("DoesSaveGameExist", () => c.Local(cur)));
      c.IfNot("plain", atTitle(c)); c.IfNot("selPast", () => c.Local(cur)); title(c, 1); c.Mark("selPast"); title(c, 0); c.Mark("plain"); c.IfNot("plainPast", () => c.Local(cur)); title(c, 3); c.Mark("plainPast"); title(c, 2); });
    byte[] first = J(0x14, 0, I(cmp), 0x68, I(ne), 1, I(pos), 0x1D, I(0), 0x16); var pad = new byte[29]; for (int i = 0; i < 29; i++) pad[i] = 0x0B;
    e.Patch("ChangeSettingItem", at => new[] { new AssetEdit.Swap(0, first, J(6, I(at["start"]), pad)) }, c => { c.Mark("start"); c.IfNot("other", atTitle(c)); c.Ctx(hand(c), 0, () => c.Script("GetSaveGameVersion")); c.Script("PlayOnCursorSE"); c.Script("UpdateAllSettingDisplay"); c.Ret(); c.Mark("other"); c.LetBool(() => c.Local(cmp), () => c.Math(ne, () => c.Inst(pos), () => c.Num(0))); c.Goto(34); });
    e.Patch("MoveCursor", at => new[] { new AssetEdit.Swap(0, J(0x4C, I(510)), J(0x4C, I(at["start"]))), new AssetEdit.Swap(MoveRange, J(0x1D, I(0), 0x1D, I(7), 0x27, 0x27, 0x16), J(0x1D, I(-1), 0x1D, I(7), 0x27, 0x27, 0x16)) }, c => { c.Mark("start"); c.Script("UpdateAllSettingDisplay"); c.Ret(); });
    e.Patch("RequestPlaySampleSound", at => new[] { new AssetEdit.Swap(0x7B98 - 0x7A98, J(6, I(1239)), J(6, I(1101))) }, c => { });
    e.Save(dst); }
  const int MoveRange = 0x5A66 - 0x5A38 + 16; // the constants of InRange(new index, 0, 7) in MoveCursor
}
