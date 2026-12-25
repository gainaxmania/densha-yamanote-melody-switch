using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

public class PakBuildMulti {
    static uint Adler32(byte[] data) {
        const uint MOD = 65521;
        uint a = 1, b = 0;
        for (int i = 0; i < data.Length; i++) {
            a = (a + data[i]) % MOD;
            b = (b + a) % MOD;
        }
        return (b << 16) | a;
    }

    static byte[] ZlibCompress(byte[] raw) {
        using (var ms = new MemoryStream()) {
            ms.WriteByte(0x78); ms.WriteByte(0x9C);
            using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, true)) {
                ds.Write(raw, 0, raw.Length);
            }
            uint adler = Adler32(raw);
            ms.WriteByte((byte)(adler >> 24));
            ms.WriteByte((byte)((adler >> 16) & 0xFF));
            ms.WriteByte((byte)((adler >> 8) & 0xFF));
            ms.WriteByte((byte)(adler & 0xFF));
            return ms.ToArray();
        }
    }

    static void WriteFString(BinaryWriter bw, string s) {
        byte[] b = Encoding.UTF8.GetBytes(s);
        bw.Write(b.Length + 1);
        bw.Write(b);
        bw.Write((byte)0);
    }

    const int BLOCK = 65536;
    // blocks: compressed sizes. Offsets are relative to the entry header, as in the original paks.
    static void WritePakEntry(BinaryWriter bw, long offsetField, long compSize, long uncompSize, byte[] sha1, List<int> blocks) {
        bw.Write(offsetField);
        bw.Write(compSize);
        bw.Write(uncompSize);
        bw.Write(1); // CompressionMethod = 1 (Zlib)
        bw.Write(sha1);
        bw.Write(blocks.Count);
        long p = 48 + 4 + 16L * blocks.Count + 1 + 4;
        foreach (int c in blocks) { bw.Write(p); p += c; bw.Write(p); }
        bw.Write((byte)0); // Flags
        bw.Write(uncompSize < BLOCK ? (int)uncompSize : BLOCK);
    }
    public static void Main(string[] args) {
        string rootDir = Path.GetFullPath(args[0]); // e.g. ...\out_content (parent of DgocGame)
        string outPak = args[1];

        var files = new List<string>(Directory.GetFiles(rootDir, "*", SearchOption.AllDirectories));
        files.Sort(StringComparer.OrdinalIgnoreCase);

        Directory.CreateDirectory(Path.GetDirectoryName(outPak));
        var sha = SHA1.Create();

        using (var fs = File.Create(outPak))
        using (var bw = new BinaryWriter(fs)) {
            var records = new List<Tuple<string, long, long, long, byte[], List<int>>>();
            foreach (string f in files) {
                while ((fs.Position & 0xF) != 0) bw.Write((byte)0); // 16-byte align each entry like official Switch paks
                string rel = f.Substring(rootDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                byte[] raw = File.ReadAllBytes(f);
                var blocks = new List<int>(); var all = new MemoryStream();
                for (int o = 0; o < raw.Length; o += BLOCK) { var part = new byte[Math.Min(BLOCK, raw.Length - o)]; Array.Copy(raw, o, part, 0, part.Length); byte[] z = ZlibCompress(part); blocks.Add(z.Length); all.Write(z, 0, z.Length); }
                byte[] comp = all.ToArray();
                byte[] hash = sha.ComputeHash(comp);
                long entryOffset = fs.Position;
                WritePakEntry(bw, 0L, comp.Length, raw.Length, hash, blocks);
                bw.Write(comp);
                records.Add(Tuple.Create(rel, entryOffset, (long)comp.Length, (long)raw.Length, hash, blocks));
                Console.WriteLine(string.Format("  + {0} ({1} -> {2} bytes)", rel, raw.Length, comp.Length));
            }

            long indexOffset = fs.Position;
            byte[] indexBytes;
            using (var ims = new MemoryStream())
            using (var ibw = new BinaryWriter(ims)) {
                WriteFString(ibw, "../../../");
                ibw.Write(records.Count);
                foreach (var r in records) {
                    WriteFString(ibw, r.Item1);
                    WritePakEntry(ibw, r.Item2, r.Item3, r.Item4, r.Item5, r.Item6);
                }
                indexBytes = ims.ToArray();
            }
            bw.Write(indexBytes);
            byte[] indexHash = sha.ComputeHash(indexBytes);

            // Write 221-byte FPakInfo footer (UE4 v8)
            bw.Write(new byte[16]); // EncryptionKeyGuid
            bw.Write((byte)0);      // bEncryptedIndex
            bw.Write(0x5A6F12E1u);  // Magic
            bw.Write(8);            // Version = 8
            bw.Write(indexOffset);
            bw.Write((long)indexBytes.Length);
            bw.Write(indexHash);
            byte[] compMethods = new byte[160]; // 5 * 32
            Encoding.ASCII.GetBytes("Zlib").CopyTo(compMethods, 0);
            bw.Write(compMethods);
        }
        Console.WriteLine("Built " + outPak + " (" + new FileInfo(outPak).Length + " bytes)");
    }
}
