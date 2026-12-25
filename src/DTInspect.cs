using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public class DTInspect {
    static string ReadFString(BinaryReader br) {
        int len = br.ReadInt32();
        if (len == 0) return "";
        if (len < 0) {
            byte[] b = br.ReadBytes((-len) * 2);
            return Encoding.Unicode.GetString(b, 0, Math.Max(0, b.Length - 2));
        } else {
            byte[] b = br.ReadBytes(len);
            return Encoding.UTF8.GetString(b, 0, Math.Max(0, b.Length - 1));
        }
    }

    static string ReadFName(BinaryReader br, List<string> names) {
        int idx = br.ReadInt32();
        int num = br.ReadInt32();
        string baseName = (idx >= 0 && idx < names.Count) ? names[idx] : ("?" + idx);
        return num > 0 ? (baseName + "_" + (num - 1)) : baseName;
    }

    static List<string> ReadNames(string uassetPath, out int fileVerUE4) {
        byte[] ua = File.ReadAllBytes(uassetPath);
        using (var ms = new MemoryStream(ua))
        using (var br = new BinaryReader(ms)) {
            br.ReadUInt32();
            int legacyVer = br.ReadInt32();
            if (legacyVer != -4) br.ReadInt32();
            fileVerUE4 = br.ReadInt32();
            br.ReadInt32();
            int cvc = br.ReadInt32();
            for (int i = 0; i < cvc; i++) br.ReadBytes(20);
            br.ReadInt32();
            ReadFString(br);
            br.ReadUInt32();
            int nameCount = br.ReadInt32();
            int nameOffset = br.ReadInt32();
            ms.Seek(nameOffset, SeekOrigin.Begin);
            var names = new List<string>();
            for (int i = 0; i < nameCount; i++) {
                names.Add(ReadFString(br));
                br.ReadUInt32();
            }
            return names;
        }
    }

    static void DumpDataTable(string uassetPath) {
        int ver;
        var names = ReadNames(uassetPath, out ver);
        byte[] ue = File.ReadAllBytes(Path.ChangeExtension(uassetPath, ".uexp"));
        Console.WriteLine("=== DATATABLE: " + Path.GetFileName(uassetPath) + " (uexp=" + ue.Length + ") ===");
        using (var ms = new MemoryStream(ue))
        using (var br = new BinaryReader(ms)) {
            // Skip UDataTable's own FPropertyTag list until None
            while (ms.Position < ue.Length - 4) {
                string propName = ReadFName(br, names);
                if (propName == "None") break;
                string propType = ReadFName(br, names);
                long size = br.ReadInt32();
                int arrIdx = br.ReadInt32();
                if (propType == "ObjectProperty" || propType == "StructProperty" || propType == "ByteProperty" || propType == "StrProperty" || propType == "IntProperty" || propType == "FloatProperty") {
                    if (propType == "StructProperty") { ReadFName(br, names); br.ReadBytes(16); }
                    else if (propType == "ByteProperty") { ReadFName(br, names); }
                }
                byte hasGuid = br.ReadByte();
                if (hasGuid != 0) br.ReadBytes(16);
                br.ReadBytes((int)size);
            }
            int dtFlags = br.ReadInt32(); // 4 bytes before rowCount
            int rowCount = br.ReadInt32();
            Console.WriteLine("RowCount = " + rowCount);
            for (int r = 0; r < rowCount && ms.Position < ue.Length - 8; r++) {
                string rowName = ReadFName(br, names);
                var fields = new List<string>();
                while (ms.Position < ue.Length - 4) {
                    string pName = ReadFName(br, names);
                    if (pName == "None") break;
                    string pType = ReadFName(br, names);
                    int pSize = br.ReadInt32();
                    int arrIdx = br.ReadInt32();
                    string extra = "";
                    if (pType == "StructProperty") { ReadFName(br, names); br.ReadBytes(16); }
                    else if (pType == "ByteProperty") { extra = ReadFName(br, names); }
                    else if (pType == "EnumProperty") { extra = ReadFName(br, names); }
                    else if (pType == "BoolProperty") {
                        byte bval = br.ReadByte();
                        byte hasGuid2 = br.ReadByte(); if (hasGuid2 != 0) br.ReadBytes(16);
                        fields.Add(pName.Split('_')[0] + "=" + bval);
                        continue;
                    }
                    byte hasGuid = br.ReadByte();
                    if (hasGuid != 0) br.ReadBytes(16);
                    long pStart = ms.Position;
                    string val = "";
                    if (pType == "StrProperty") val = ReadFString(br);
                    else if (pType == "IntProperty") val = ms.Position + "@" + br.ReadInt32();
                    else if (pType == "FloatProperty") val = br.ReadSingle().ToString("F3");
                    else if (pType == "ByteProperty" || pType == "EnumProperty") {
                        if (pSize == 1) val = br.ReadByte().ToString();
                        else val = ReadFName(br, names);
                    } else if (pType == "NameProperty") val = ReadFName(br, names);
                    else if (pType == "ObjectProperty") val = "Obj(" + br.ReadInt32() + ")";
                    else { br.ReadBytes(pSize); val = "[" + pType + ":" + pSize + "]"; }
                    ms.Position = pStart + pSize;
                    fields.Add(pName.Split('_')[0] + "=" + val);
                }
                Console.WriteLine("  ROW [{0}] => {1}", rowName, string.Join(" | ", fields));
            }
        }
    }

    public static void Main(string[] args) {
        foreach (string a in args) {
            try { DumpDataTable(a); }
            catch (Exception ex) { Console.WriteLine("ERR " + a + ": " + ex.Message); }
        }
    }
}
