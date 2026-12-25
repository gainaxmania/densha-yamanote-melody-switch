// Reads and writes CRI @UTF tables and AFS2 (AWB) archives.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public class AcbBuilder {
    static ushort U16(byte[] b, int o) { return (ushort)((b[o] << 8) | b[o + 1]); }
    static uint U32(byte[] b, int o) { return (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]); }
    static ulong U64(byte[] b, int o) { return ((ulong)U32(b, o) << 32) | U32(b, o + 4); }
    static float F32(byte[] b, int o) { byte[] t = { b[o+3], b[o+2], b[o+1], b[o] }; return BitConverter.ToSingle(t, 0); }

    static void W16(Stream s, ushort v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)(v & 0xFF)); }
    static void W32(Stream s, uint v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)((v >> 16) & 0xFF)); s.WriteByte((byte)((v >> 8) & 0xFF)); s.WriteByte((byte)(v & 0xFF)); }
    static void W64(Stream s, ulong v) { W32(s, (uint)(v >> 32)); W32(s, (uint)(v & 0xFFFFFFFF)); }
    static void WF32(Stream s, float v) { byte[] b = BitConverter.GetBytes(v); s.WriteByte(b[3]); s.WriteByte(b[2]); s.WriteByte(b[1]); s.WriteByte(b[0]); }
    static void WF64(Stream s, double v) { byte[] b = BitConverter.GetBytes(v); for (int i = 7; i >= 0; i--) s.WriteByte(b[i]); }
    static string CStr(byte[] b, int o) { int e = o; while (e < b.Length && b[e] != 0) e++; return Encoding.UTF8.GetString(b, o, e - o); }

    public class Col {
        public string Name;
        public byte Flags; // high nibble = storage (0x50=row, 0x30=const, 0x10=null), low nibble = type
        public byte Type { get { return (byte)(Flags & 0x0F); } }
        public byte Storage { get { return (byte)(Flags & 0xF0); } set { Flags = (byte)((value & 0xF0) | Type); } }
        public object ConstVal;
    }

    public class UtfTable {
        public string Name;
        public ushort UnkHeader; // e.g. 0x0100 (encoding type)
        public List<Col> Cols = new List<Col>();
        public List<Dictionary<string, object>> Rows = new List<Dictionary<string, object>>();

        public Col GetCol(string name) {
            foreach (var c in Cols) if (c.Name == name) return c;
            return null;
        }

        public static UtfTable Parse(byte[] buf, int baseOff = 0) {
            if (Encoding.ASCII.GetString(buf, baseOff, 4) != "@UTF") throw new Exception("Not @UTF");
            ushort unk = U16(buf, baseOff + 8);
            ushort rOff = U16(buf, baseOff + 10);
            int strOff = baseOff + 8 + (int)U32(buf, baseOff + 12);
            int datOff = baseOff + 8 + (int)U32(buf, baseOff + 16);
            int tNameOff = (int)U32(buf, baseOff + 20);
            ushort numCols = U16(buf, baseOff + 24);
            ushort rowSz = U16(buf, baseOff + 26);
            int numRows = (int)U32(buf, baseOff + 28);

            var t = new UtfTable { Name = CStr(buf, strOff + tNameOff), UnkHeader = unk };
            int p = baseOff + 32;
            for (int c = 0; c < numCols; c++) {
                byte fl = buf[p++];
                int nmOff = (int)U32(buf, p); p += 4;
                var col = new Col { Name = CStr(buf, strOff + nmOff), Flags = fl };
                if ((fl & 0x30) == 0x30) col.ConstVal = ReadVal(buf, ref p, (byte)(fl & 0x0F), strOff, datOff);
                t.Cols.Add(col);
            }
            int rBase = baseOff + 8 + rOff;
            for (int r = 0; r < numRows; r++) {
                int rp = rBase + r * rowSz;
                var row = new Dictionary<string, object>();
                for (int c = 0; c < numCols; c++) {
                    var col = t.Cols[c];
                    byte st = col.Storage;
                    if (st == 0x50) row[col.Name] = ReadVal(buf, ref rp, col.Type, strOff, datOff);
                    else if (st == 0x30) row[col.Name] = col.ConstVal;
                    else row[col.Name] = null;
                }
                t.Rows.Add(row);
            }
            return t;
        }

        static object ReadVal(byte[] buf, ref int p, byte type, int strOff, int datOff) {
            switch (type) {
                case 0: return buf[p++];
                case 1: return (sbyte)buf[p++];
                case 2: { var v = U16(buf, p); p += 2; return v; }
                case 3: { var v = (short)U16(buf, p); p += 2; return v; }
                case 4: { var v = U32(buf, p); p += 4; return v; }
                case 5: { var v = (int)U32(buf, p); p += 4; return v; }
                case 6: { var v = U64(buf, p); p += 8; return v; }
                case 7: { var v = (long)U64(buf, p); p += 8; return v; }
                case 8: { var v = F32(buf, p); p += 4; return v; }
                case 9: { byte[] b = new byte[8]; for (int i = 0; i < 8; i++) b[i] = buf[p + 7 - i]; p += 8; return BitConverter.ToDouble(b, 0); }
                case 10: { int o = (int)U32(buf, p); p += 4; return CStr(buf, strOff + o); }
                case 11: { int o = (int)U32(buf, p); int l = (int)U32(buf, p + 4); p += 8; byte[] d = new byte[l]; Array.Copy(buf, datOff + o, d, 0, l); return d; }
                default: return null;
            }
        }

        static int TypeSize(byte t) {
            switch (t) {
                case 0: case 1: return 1;
                case 2: case 3: return 2;
                case 4: case 5: case 8: case 10: return 4;
                case 6: case 7: case 9: case 11: return 8;
                default: return 0;
            }
        }

        public byte[] Serialize(int dataAlign = 32, int endAlign = 0) {
            if (endAlign <= 0) endAlign = (dataAlign > 4) ? dataAlign : 4;
            // If a column is const (0x30), verify all rows agree or promote to per-row (0x50)!
            // Also if a column is 0x10 (null) and any row is non-null, promote to 0x50!
            foreach (var col in Cols) {
                if (col.Storage == 0x30) {
                    foreach (var r in Rows) {
                        if (!EqualsVal(r[col.Name], col.ConstVal)) { col.Storage = 0x50; break; }
                    }
                } else if (col.Storage == 0x10) {
                    foreach (var r in Rows) {
                        if (r[col.Name] != null) { col.Storage = 0x50; break; }
                    }
                }
            }

            var strPool = new MemoryStream();
            var strMap = new Dictionary<string, uint>();
            // Match CRI convention: "<NULL>" at offset 0 if "" is used? Or add TableName & strings in order
            Func<string, uint> addStr = delegate(string s) {
                if (s == null) s = "";
                uint off;
                if (strMap.TryGetValue(s, out off)) return off;
                off = (uint)strPool.Length;
                strMap[s] = off;
                byte[] b = Encoding.UTF8.GetBytes(s);
                strPool.Write(b, 0, b.Length);
                strPool.WriteByte(0);
                return off;
            };
            uint tNameOff = addStr(Name);
            var colNameOffs = new uint[Cols.Count];
            for (int c = 0; c < Cols.Count; c++) colNameOffs[c] = addStr(Cols[c].Name);

            var dataPool = new MemoryStream();
            Func<byte[], int, uint> addData = delegate(byte[] b, int align) {
                if (b == null || b.Length == 0) return 0u;
                while ((dataPool.Length % align) != 0) dataPool.WriteByte(0);
                uint off = (uint)dataPool.Length;
                dataPool.Write(b, 0, b.Length);
                return off;
            };

            // Pre-register schema const strings/data + row strings/data
            var schemaMs = new MemoryStream();
            for (int c = 0; c < Cols.Count; c++) {
                var col = Cols[c];
                schemaMs.WriteByte(col.Flags);
                W32(schemaMs, colNameOffs[c]);
                if (col.Storage == 0x30) {
                    WriteVal(schemaMs, col.Type, col.ConstVal, addStr, delegate(byte[] b) { return addData(b, dataAlign); });
                }
            }
            byte[] schemaBytes = schemaMs.ToArray();

            ushort rowWidth = 0;
            foreach (var col in Cols) if (col.Storage == 0x50) rowWidth += (ushort)TypeSize(col.Type);

            var rowsMs = new MemoryStream();
            foreach (var r in Rows) {
                foreach (var col in Cols) {
                    if (col.Storage == 0x50) {
                        WriteVal(rowsMs, col.Type, r[col.Name], addStr, delegate(byte[] b) { return addData(b, dataAlign); });
                    }
                }
            }
            byte[] rowsBytes = rowsMs.ToArray();
            byte[] strBytes = strPool.ToArray();
            // Align dataPool trailing? Keep as-is; CRI aligns dataOff relative to hdr(8)!
            byte[] dataBytes = dataPool.ToArray();

            // Header after @UTF + uint32 size is 24 bytes:
            int rowsOffInHdr = 24 + schemaBytes.Length;
            int strOffInHdr = rowsOffInHdr + rowsBytes.Length;
            int datOffInHdr = strOffInHdr + strBytes.Length;
            int padBeforeData = 0;
            if (dataBytes.Length > 0 && dataAlign > 1) {
                int align = dataAlign;
                int rem = (8 + datOffInHdr) % align;
                if (rem != 0) padBeforeData = align - rem;
                datOffInHdr += padBeforeData;
            }
            int bodySize = datOffInHdr + dataBytes.Length;
            int padEnd = (endAlign - ((8 + bodySize) % endAlign)) % endAlign;
            bodySize += padEnd;

            var ms = new MemoryStream();
            ms.Write(Encoding.ASCII.GetBytes("@UTF"), 0, 4);
            W32(ms, (uint)bodySize);
            W16(ms, UnkHeader);
            W16(ms, (ushort)rowsOffInHdr);
            W32(ms, (uint)strOffInHdr);
            W32(ms, (uint)datOffInHdr);
            W32(ms, tNameOff);
            W16(ms, (ushort)Cols.Count);
            W16(ms, rowWidth);
            W32(ms, (uint)Rows.Count);
            ms.Write(schemaBytes, 0, schemaBytes.Length);
            ms.Write(rowsBytes, 0, rowsBytes.Length);
            ms.Write(strBytes, 0, strBytes.Length);
            for (int i = 0; i < padBeforeData; i++) ms.WriteByte(0);
            ms.Write(dataBytes, 0, dataBytes.Length);
            for (int i = 0; i < padEnd; i++) ms.WriteByte(0);
            return ms.ToArray();
        }

        static bool EqualsVal(object a, object b) {
            if (a == null && b == null) return true;
            if (a == null || b == null) return false;
            if (a is byte[] && b is byte[]) {
                byte[] x = (byte[])a, y = (byte[])b;
                if (x.Length != y.Length) return false;
                for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
                return true;
            }
            return a.Equals(b);
        }

        static void WriteVal(Stream s, byte type, object v, Func<string, uint> addStr, Func<byte[], uint> addData) {
            switch (type) {
                case 0: s.WriteByte(v == null ? (byte)0 : Convert.ToByte(v)); break;
                case 1: s.WriteByte(v == null ? (byte)0 : unchecked((byte)Convert.ToSByte(v))); break;
                case 2: W16(s, v == null ? (ushort)0 : Convert.ToUInt16(v)); break;
                case 3: W16(s, v == null ? (ushort)0 : unchecked((ushort)Convert.ToInt16(v))); break;
                case 4: W32(s, v == null ? 0u : Convert.ToUInt32(v)); break;
                case 5: W32(s, v == null ? 0u : unchecked((uint)Convert.ToInt32(v))); break;
                case 6: W64(s, v == null ? 0ul : Convert.ToUInt64(v)); break;
                case 7: W64(s, v == null ? 0ul : unchecked((ulong)Convert.ToInt64(v))); break;
                case 8: WF32(s, v == null ? 0f : Convert.ToSingle(v)); break;
                case 9: WF64(s, v == null ? 0.0 : Convert.ToDouble(v)); break;
                case 10: W32(s, addStr((string)v)); break;
                case 11: {
                    byte[] d = (byte[])v;
                    if (d == null || d.Length == 0) { W32(s, 0); W32(s, 0); }
                    else { uint off = addData(d); W32(s, off); W32(s, (uint)d.Length); }
                    break;
                }
            }
        }
    }

    public static byte[] RebuildAfs2(byte[] origAwb, List<byte[]> newStreams, out int origCount) {
        if (Encoding.ASCII.GetString(origAwb, 0, 4) != "AFS2") throw new Exception("Not AFS2");
        byte ver = origAwb[4];
        byte offSz = origAwb[5];
        byte idSz = origAwb[6];
        byte subType = origAwb[7];
        origCount = BitConverter.ToInt32(origAwb, 8);
        ushort align = BitConverter.ToUInt16(origAwb, 12);
        ushort subkey = BitConverter.ToUInt16(origAwb, 14);
        if (offSz != 4 || idSz != 2) throw new Exception("Unsupported AFS2 sizes");

        int oldIdOff = 16;
        int oldOffTable = oldIdOff + origCount * 2;
        var existingBlobs = new List<byte[]>();
        for (int i = 0; i < origCount; i++) {
            uint rawStart = BitConverter.ToUInt32(origAwb, oldOffTable + i * 4);
            uint rawEnd = BitConverter.ToUInt32(origAwb, oldOffTable + (i + 1) * 4);
            int alignedStart = (int)((rawStart + align - 1) & ~(align - 1));
            int len = (int)rawEnd - alignedStart;
            byte[] blob = new byte[len];
            Array.Copy(origAwb, alignedStart, blob, 0, len);
            existingBlobs.Add(blob);
        }

        int totalCount = origCount + newStreams.Count;
        int newHdrLen = 16 + totalCount * 2 + (totalCount + 1) * 4;
        var allBlobs = new List<byte[]>(existingBlobs);
        allBlobs.AddRange(newStreams);

        uint cur = (uint)newHdrLen;
        uint[] offsets = new uint[totalCount + 1];
        offsets[0] = cur;
        for (int i = 0; i < totalCount; i++) {
            uint alignedStart = (cur + align - 1u) & ~((uint)align - 1u);
            cur = alignedStart + (uint)allBlobs[i].Length;
            offsets[i + 1] = cur;
        }

        byte[] outAwb = new byte[cur];
        Encoding.ASCII.GetBytes("AFS2").CopyTo(outAwb, 0);
        outAwb[4] = ver; outAwb[5] = offSz; outAwb[6] = idSz; outAwb[7] = subType;
        BitConverter.GetBytes(totalCount).CopyTo(outAwb, 8);
        BitConverter.GetBytes(align).CopyTo(outAwb, 12);
        BitConverter.GetBytes(subkey).CopyTo(outAwb, 14);
        for (int i = 0; i < totalCount; i++) BitConverter.GetBytes((ushort)i).CopyTo(outAwb, 16 + i * 2);
        int offTable = 16 + totalCount * 2;
        for (int i = 0; i <= totalCount; i++) BitConverter.GetBytes(offsets[i]).CopyTo(outAwb, offTable + i * 4);
        for (int i = 0; i < totalCount; i++) {
            uint alignedStart = (offsets[i] + align - 1u) & ~((uint)align - 1u);
            allBlobs[i].CopyTo(outAwb, alignedStart);
        }
        return outAwb;
    }
}
