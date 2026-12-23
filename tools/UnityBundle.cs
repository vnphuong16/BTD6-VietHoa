// UnityBundle - đọc/ghi UnityFS asset bundle (LZ4/LZ4HC/không nén) và thay TextAsset bên trong.
//   list    <bundle>                               : liệt kê file trong bundle và các TextAsset
//   extract <bundle> <outDir>                      : xuất toàn bộ TextAsset ra outDir
//   replace <bundle> <outBundle> <name=file> ...   : thay nội dung TextAsset theo tên, ghi bundle mới (không nén)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

static class Lz4
{
    public static byte[] Decode(byte[] src, int uSize)
    {
        var dst = new byte[uSize]; int si = 0, di = 0;
        while (si < src.Length)
        {
            int tok = src[si++];
            int lit = tok >> 4;
            if (lit == 15) { int b; do { b = src[si++]; lit += b; } while (b == 255); }
            Buffer.BlockCopy(src, si, dst, di, lit); si += lit; di += lit;
            if (si >= src.Length) break;
            int off = src[si] | (src[si + 1] << 8); si += 2;
            int ml = tok & 15;
            if (ml == 15) { int b; do { b = src[si++]; ml += b; } while (b == 255); }
            ml += 4;
            int mp = di - off;
            for (int i = 0; i < ml; i++) dst[di++] = dst[mp + i];
        }
        if (di != uSize) throw new Exception("LZ4 size mismatch " + di + " != " + uSize);
        return dst;
    }
}

class BE
{
    public static uint U32(byte[] b, ref int p) { uint v = (uint)(b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]); p += 4; return v; }
    public static long I64(byte[] b, ref int p) { long hi = U32(b, ref p); long lo = U32(b, ref p); return (hi << 32) | (uint)lo; }
    public static ushort U16(byte[] b, ref int p) { ushort v = (ushort)(b[p] << 8 | b[p + 1]); p += 2; return v; }
    public static string CStr(byte[] b, ref int p) { int s = p; while (b[p] != 0) p++; string r = Encoding.UTF8.GetString(b, s, p - s); p++; return r; }
    public static void W32(Stream s, uint v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
    public static void W64(Stream s, long v) { W32(s, (uint)(v >> 32)); W32(s, (uint)v); }
    public static void W16(Stream s, ushort v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
    public static void WCStr(Stream s, string t) { var b = Encoding.UTF8.GetBytes(t); s.Write(b, 0, b.Length); s.WriteByte(0); }
}

class BundleNode { public long Offset, Size; public uint Flags; public string Path; }

class Bundle
{
    public string Signature, UnityVer, UnityRev; public uint FormatVer; public uint Flags;
    public byte[] Data; public List<BundleNode> Nodes = new List<BundleNode>();

    public static Bundle Load(string path)
    {
        var f = File.ReadAllBytes(path); int p = 0; var bd = new Bundle();
        bd.Signature = BE.CStr(f, ref p); if (bd.Signature != "UnityFS") throw new Exception("Khong phai UnityFS");
        bd.FormatVer = BE.U32(f, ref p); bd.UnityVer = BE.CStr(f, ref p); bd.UnityRev = BE.CStr(f, ref p);
        long total = BE.I64(f, ref p); uint cbi = BE.U32(f, ref p), ubi = BE.U32(f, ref p); bd.Flags = BE.U32(f, ref p);
        if (bd.FormatVer >= 7) p = (p + 15) & ~15;
        byte[] biRaw; int biPos;
        if ((bd.Flags & 0x80) != 0) { biPos = (int)(f.Length - cbi); } else { biPos = p; p += (int)cbi; }
        biRaw = new byte[cbi]; Buffer.BlockCopy(f, biPos, biRaw, 0, (int)cbi);
        byte[] bi = Decomp(biRaw, (int)ubi, (int)(bd.Flags & 0x3F));
        if ((bd.Flags & 0x200) != 0) p = (p + 15) & ~15;
        int q = 16; int nb = (int)BE.U32(bi, ref q);
        var ms = new MemoryStream();
        for (int i = 0; i < nb; i++)
        {
            uint us = BE.U32(bi, ref q), cs = BE.U32(bi, ref q); ushort fl = BE.U16(bi, ref q);
            var blk = new byte[cs]; Buffer.BlockCopy(f, p, blk, 0, (int)cs); p += (int)cs;
            var d = Decomp(blk, (int)us, fl & 0x3F); ms.Write(d, 0, d.Length);
        }
        bd.Data = ms.ToArray();
        int nn = (int)BE.U32(bi, ref q);
        for (int i = 0; i < nn; i++) bd.Nodes.Add(new BundleNode { Offset = BE.I64(bi, ref q), Size = BE.I64(bi, ref q), Flags = BE.U32(bi, ref q), Path = BE.CStr(bi, ref q) });
        return bd;
    }

    static byte[] Decomp(byte[] b, int u, int type)
    {
        if (type == 0) return b;
        if (type == 2 || type == 3) return Lz4.Decode(b, u);
        throw new Exception("Kieu nen chua ho tro: " + type);
    }

    public byte[] Get(BundleNode n) { var r = new byte[n.Size]; Buffer.BlockCopy(Data, (int)n.Offset, r, 0, (int)n.Size); return r; }

    // Ghi lại bundle, các block không nén.
    public void Save(string path, Dictionary<string, byte[]> files)
    {
        var data = new MemoryStream(); var nodes = new List<BundleNode>();
        foreach (var n in Nodes)
        {
            var b = files.ContainsKey(n.Path) ? files[n.Path] : Get(n);
            nodes.Add(new BundleNode { Offset = data.Length, Size = b.Length, Flags = n.Flags, Path = n.Path });
            data.Write(b, 0, b.Length);
        }
        var all = data.ToArray();
        const int BS = 0x20000;
        var bi = new MemoryStream(); bi.Write(new byte[16], 0, 16);
        int nb = (all.Length + BS - 1) / BS; BE.W32(bi, (uint)nb);
        for (int i = 0; i < nb; i++) { int sz = Math.Min(BS, all.Length - i * BS); BE.W32(bi, (uint)sz); BE.W32(bi, (uint)sz); BE.W16(bi, 0); }
        BE.W32(bi, (uint)nodes.Count);
        foreach (var n in nodes) { BE.W64(bi, n.Offset); BE.W64(bi, n.Size); BE.W32(bi, n.Flags); BE.WCStr(bi, n.Path); }
        var biB = bi.ToArray();
        uint flags = 0x40 | 0x200; // block+dir combined, padding; không nén
        var o = new MemoryStream();
        BE.WCStr(o, Signature); BE.W32(o, FormatVer); BE.WCStr(o, UnityVer); BE.WCStr(o, UnityRev);
        long totalPos = o.Length; BE.W64(o, 0); BE.W32(o, (uint)biB.Length); BE.W32(o, (uint)biB.Length); BE.W32(o, flags);
        if (FormatVer >= 7) while (o.Length % 16 != 0) o.WriteByte(0);
        o.Write(biB, 0, biB.Length);
        while (o.Length % 16 != 0) o.WriteByte(0);
        o.Write(all, 0, all.Length);
        long total = o.Length; o.Position = totalPos; BE.W64(o, total);
        File.WriteAllBytes(path, o.ToArray());
    }
}

class SObj { public long PathId, Start; public uint Size; public int TypeIdx; public int ClassId; public int EntryPos; }

class SFile
{
    public byte[] B; public uint Version; public bool Big; public long DataOffset; public List<SObj> Objs = new List<SObj>();
    public List<int> TypeClass = new List<int>();
    public List<TNode> Trees = new List<TNode>();
    public SObj Find(long pid) { foreach (var o in Objs) if (o.PathId == pid) return o; throw new Exception("khong co object " + pid); }
    public TV ReadObj(SObj o) { var d = ObjData(o); int p = 0; return TT.Read(Trees[o.TypeIdx], d, ref p, 0); }
    int p;

    int I32() { int v = Big ? (B[p] << 24 | B[p + 1] << 16 | B[p + 2] << 8 | B[p + 3]) : BitConverter.ToInt32(B, p); p += 4; return v; }
    long I64() { long v = Big ? ((long)(uint)I32Raw(p) << 32 | (uint)I32Raw(p + 4)) : BitConverter.ToInt64(B, p); p += 8; return v; }
    int I32Raw(int at) { return B[at] << 24 | B[at + 1] << 16 | B[at + 2] << 8 | B[at + 3]; }
    short I16() { short v = Big ? (short)(B[p] << 8 | B[p + 1]) : BitConverter.ToInt16(B, p); p += 2; return v; }
    string CStr() { int s = p; while (B[p] != 0) p++; var r = Encoding.UTF8.GetString(B, s, p - s); p++; return r; }
    void Align() { p = (p + 3) & ~3; }

    public SFile(byte[] b)
    {
        B = b; p = 0;
        int q = 0; BE.U32(b, ref q); BE.U32(b, ref q); Version = BE.U32(b, ref q); BE.U32(b, ref q);
        if (Version < 22) throw new Exception("SerializedFile version " + Version + " chua ho tro");
        Big = b[16] != 0; q = 20; BE.U32(b, ref q); BE.I64(b, ref q); DataOffset = BE.I64(b, ref q);
        p = 48;
        CStr(); I32(); // unity version, platform
        bool typeTree = B[p++] != 0;
        int nt = I32();
        for (int i = 0; i < nt; i++)
        {
            int cls = I32(); p++; short sidx = I16();
            if (cls == 114 || sidx >= 0) p += 16;
            p += 16;
            if (typeTree)
            {
                int nodes = I32(), sbuf = I32(); Trees.Add(TT.Parse(B, p, nodes, sbuf)); p += nodes * 32 + sbuf;
                int nd = I32(); p += nd * 4;
            }
            TypeClass.Add(cls);
        }
        int no = I32();
        for (int i = 0; i < no; i++)
        {
            Align(); var o = new SObj(); o.PathId = I64(); o.EntryPos = p; o.Start = I64(); o.Size = (uint)I32(); o.TypeIdx = I32();
            o.ClassId = TypeClass[o.TypeIdx]; Objs.Add(o);
        }
    }

    public byte[] ObjData(SObj o) { var r = new byte[o.Size]; Buffer.BlockCopy(B, (int)(DataOffset + o.Start), r, 0, (int)o.Size); return r; }

    // TextAsset: string m_Name; string m_Script (bytes)
    public static string TaName(byte[] d) { int n = BitConverter.ToInt32(d, 0); return Encoding.UTF8.GetString(d, 4, n); }
    public static byte[] TaScript(byte[] d) { int n = BitConverter.ToInt32(d, 0); int p = (4 + n + 3) & ~3; int l = BitConverter.ToInt32(d, p); var r = new byte[l]; Buffer.BlockCopy(d, p + 4, r, 0, l); return r; }
    public static byte[] TaBuild(byte[] old, byte[] script)
    {
        int n = BitConverter.ToInt32(old, 0); int p = (4 + n + 3) & ~3; int l = BitConverter.ToInt32(old, p);
        int restStart = (p + 4 + l + 3) & ~3;
        var ms = new MemoryStream(); ms.Write(old, 0, p); ms.Write(BitConverter.GetBytes(script.Length), 0, 4); ms.Write(script, 0, script.Length);
        while (ms.Length % 4 != 0) ms.WriteByte(0);
        if (restStart < old.Length) ms.Write(old, restStart, old.Length - restStart);
        return ms.ToArray();
    }

    // Thay dữ liệu các object, xếp lại vùng dữ liệu
    public byte[] Rebuild(Dictionary<long, byte[]> repl)
    {
        if (Big) throw new Exception("big-endian chua ho tro");
        var head = new byte[DataOffset]; Buffer.BlockCopy(B, 0, head, 0, (int)DataOffset);
        var data = new MemoryStream();
        var sorted = new List<SObj>(Objs); sorted.Sort((a, b) => a.Start.CompareTo(b.Start));
        foreach (var o in sorted)
        {
            while (data.Length % 8 != 0) data.WriteByte(0);
            var d = repl.ContainsKey(o.PathId) ? repl[o.PathId] : ObjData(o);
            Buffer.BlockCopy(BitConverter.GetBytes(data.Length), 0, head, o.EntryPos, 8);
            Buffer.BlockCopy(BitConverter.GetBytes((uint)d.Length), 0, head, o.EntryPos + 8, 4);
            data.Write(d, 0, d.Length);
        }
        long fileSize = DataOffset + data.Length;
        var o2 = new MemoryStream(); o2.Write(head, 0, head.Length); data.Position = 0; data.CopyTo(o2);
        var r = o2.ToArray();
        int q = 24; // header v22: 16 endian, 20 metadataSize(u32), 24 fileSize(u64), 32 dataOffset(u64)
        var fs = BitConverter.GetBytes(fileSize); Array.Reverse(fs); Buffer.BlockCopy(fs, 0, r, q, 8);
        return r;
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        try
        {
            if (a.Length >= 1 && a[0] == "list")
            {
                var bd = Bundle.Load(a[1]);
                Console.WriteLine("Unity " + bd.UnityVer + " flags=0x" + bd.Flags.ToString("X") + " data=" + bd.Data.Length);
                foreach (var n in bd.Nodes)
                {
                    Console.WriteLine("NODE " + n.Path + " size=" + n.Size + " flags=" + n.Flags);
                    if ((n.Flags & 4) == 0) continue;
                    var sf = new SFile(bd.Get(n));
                    var cnt = new Dictionary<int, int>(); foreach (var o in sf.Objs) { int c; cnt.TryGetValue(o.ClassId, out c); cnt[o.ClassId] = c + 1; }
                    foreach (var kv in cnt) Console.WriteLine("   class " + kv.Key + " x" + kv.Value);
                    foreach (var o in sf.Objs) if (o.ClassId == 49) { var d = sf.ObjData(o); Console.WriteLine("   TextAsset " + SFile.TaName(d) + " (" + SFile.TaScript(d).Length + " bytes) path=" + o.PathId); }
                }
                return 0;
            }
            if (a.Length >= 3 && a[0] == "dump")
            {
                var bd = Bundle.Load(a[1]); long pid = long.Parse(a[2]); int mx = a.Length > 3 ? int.Parse(a[3]) : 3;
                foreach (var n in bd.Nodes)
                {
                    if ((n.Flags & 4) == 0) continue; var sf = new SFile(bd.Get(n));
                    foreach (var o in sf.Objs) if (o.PathId == pid)
                    {
                        var v = sf.ReadObj(o); TT.Dump(v, Console.Out, "", mx);
                        var back = TT.ToBytes(v); var orig = sf.ObjData(o); bool same = back.Length == orig.Length;
                        for (int i = 0; same && i < back.Length; i++) if (back[i] != orig[i]) same = false;
                        Console.WriteLine("# roundtrip=" + same + " size=" + orig.Length);
                    }
                }
                return 0;
            }
            if (a.Length == 4 && a[0] == "texpng")
            {
                var bd = Bundle.Load(a[1]); long pid = long.Parse(a[2]);
                foreach (var n in bd.Nodes)
                {
                    if ((n.Flags & 4) == 0) continue; var sf = new SFile(bd.Get(n));
                    foreach (var o in sf.Objs) if (o.PathId == pid)
                    {
                        var t = sf.ReadObj(o); int w = t["m_Width"].I, h = t["m_Height"].I; var px = FontGen.TexBytes(bd, t);
                        FontGen.SavePng(px, w, h, a[3]);
                        // đo độ dốc SDF: hàng có nhiều chuyển tiếp nhất
                        var hist = new int[256]; foreach (var b in px) hist[b]++;
                        int steps = 0; double sum = 0;
                        for (int y = 0; y < h; y++) for (int x = 1; x < w; x++) { int d = Math.Abs(px[y * w + x] - px[y * w + x - 1]); int v = px[y * w + x]; if (v > 96 && v < 160 && d > 0) { sum += d; steps++; } }
                        Console.WriteLine("w=" + w + " h=" + h + " doc tb quanh 0.5 = " + (sum / Math.Max(1, steps)).ToString("F2") + "/255 moi texel (ngang)");
                    }
                }
                return 0;
            }
            if (a.Length == 2 && a[0] == "fonts")
            {
                var bd = Bundle.Load(a[1]);
                foreach (var n in bd.Nodes)
                {
                    if ((n.Flags & 4) == 0) continue; var sf = new SFile(bd.Get(n));
                    foreach (var o in sf.Objs)
                    {
                        if (o.ClassId != 114) continue; var v = sf.ReadObj(o); if (!v.Has("m_FaceInfo")) continue;
                        var fb = new List<string>(); foreach (var x in v["m_FallbackFontAssetTable"]["Array"].A) fb.Add(x["m_PathID"].L.ToString());
                        var tex = v["m_AtlasTextures"]["Array"].A; string tx = ""; foreach (var t in tex) tx += t["m_PathID"].L + " ";
                        int vi = 0; foreach (var c in v["m_CharacterTable"]["Array"].A) { uint u = BitConverter.ToUInt32(c["m_Unicode"].Raw, 0); if (u == 0x1EA1 || u == 0x1EBF || u == 0x01B0 || u == 0x0111) vi++; }
                        Console.WriteLine(o.PathId + "\t" + v["m_Name"].S + "\t" + v["m_FaceInfo"]["m_FamilyName"].S + "/" + v["m_FaceInfo"]["m_StyleName"].S +
                            "\tpt=" + v["m_FaceInfo"]["m_PointSize"].F + " chars=" + v["m_CharacterTable"]["Array"].A.Count + " vi4=" + vi + " atlas=" + v["m_AtlasWidth"].I + "x" + v["m_AtlasHeight"].I +
                            " pad=" + v["m_AtlasPadding"].I + " mode=" + v["m_AtlasPopulationMode"].I + " tex=" + tx + " fb=" + string.Join(",", fb.ToArray()) + " mat=" + v["m_Material"]["m_PathID"].L);
                    }
                }
                return 0;
            }
            if (a.Length == 3 && a[0] == "nodes")
            {
                var bd = Bundle.Load(a[1]); Directory.CreateDirectory(a[2]);
                foreach (var n in bd.Nodes) File.WriteAllBytes(Path.Combine(a[2], n.Path), bd.Get(n));
                return 0;
            }
            if (a.Length >= 2 && a[0] == "names")
            {
                // in tên object: Texture2D(28), Font(128), MonoBehaviour(114), Material(21)
                var bd = Bundle.Load(a[1]); string filt = a.Length > 2 ? a[2].ToLowerInvariant() : null;
                foreach (var n in bd.Nodes)
                {
                    if ((n.Flags & 4) == 0) continue; var sf = new SFile(bd.Get(n));
                    foreach (var o in sf.Objs)
                    {
                        if (o.ClassId != 28 && o.ClassId != 128 && o.ClassId != 114 && o.ClassId != 21) continue;
                        var d = sf.ObjData(o); int off = o.ClassId == 114 ? 28 : 0; string nm = "";
                        try { int l = BitConverter.ToInt32(d, off); if (l > 0 && l < 200 && off + 4 + l <= d.Length) nm = Encoding.UTF8.GetString(d, off + 4, l); } catch { }
                        if (o.ClassId == 114 && nm == "") continue;
                        if (filt != null && !nm.ToLowerInvariant().Contains(filt)) continue;
                        Console.WriteLine(o.ClassId + "\t" + o.PathId + "\t" + d.Length + "\t" + nm);
                    }
                }
                return 0;
            }
            if (a.Length == 3 && a[0] == "extract")
            {
                var bd = Bundle.Load(a[1]); Directory.CreateDirectory(a[2]);
                foreach (var n in bd.Nodes)
                {
                    if ((n.Flags & 4) == 0) continue; var sf = new SFile(bd.Get(n));
                    foreach (var o in sf.Objs) if (o.ClassId == 49) { var d = sf.ObjData(o); File.WriteAllBytes(Path.Combine(a[2], SFile.TaName(d)), SFile.TaScript(d)); }
                }
                return 0;
            }
            if (a.Length >= 4 && a[0] == "replace")
            {
                var bd = Bundle.Load(a[1]);
                var want = new Dictionary<string, byte[]>(); var fonts = new List<string[]>();
                for (int i = 3; i < a.Length; i++)
                {
                    int e = a[i].IndexOf('=');
                    if (a[i].StartsWith("font:")) { var r = a[i].Substring(e + 1).Split('|'); fonts.Add(new[] { a[i].Substring(5, e - 5), r[0], r[1] }); continue; }
                    want[a[i].Substring(0, e)] = File.ReadAllBytes(a[i].Substring(e + 1));
                }
                var outFiles = new Dictionary<string, byte[]>(); var done = new HashSet<string>();
                foreach (var n in bd.Nodes)
                {
                    if ((n.Flags & 4) == 0) continue; var sf = new SFile(bd.Get(n)); var repl = new Dictionary<long, byte[]>();
                    foreach (var o in sf.Objs) if (o.ClassId == 49)
                    {
                        var d = sf.ObjData(o); var nm = SFile.TaName(d);
                        if (want.ContainsKey(nm)) { repl[o.PathId] = SFile.TaBuild(d, want[nm]); done.Add(nm); Console.WriteLine("  thay " + nm); }
                    }
                    foreach (var f in fonts)
                    {
                        long pid = long.Parse(f[0]); bool has = false; foreach (var o in sf.Objs) if (o.PathId == pid) has = true;
                        if (!has) continue;
                        Console.WriteLine("  font " + pid + " <- " + Path.GetFileName(f[1]));
                        FontGen.Rebuild(bd, sf, pid, f[1], float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture), 1f, repl, Console.Out);
                        done.Add("font:" + pid);
                    }
                    if (repl.Count > 0) outFiles[n.Path] = sf.Rebuild(repl);
                }
                foreach (var k in want.Keys) if (!done.Contains(k)) throw new Exception("Khong tim thay TextAsset " + k);
                foreach (var f in fonts) if (!done.Contains("font:" + f[0])) Console.Error.WriteLine("CANH BAO: khong tim thay font " + f[0] + " (bo qua)");
                bd.Save(a[2], outFiles);
                // tự kiểm tra: đọc lại
                var chk = Bundle.Load(a[2]); foreach (var n in chk.Nodes) if ((n.Flags & 4) != 0) new SFile(chk.Get(n));
                Console.WriteLine("Da ghi " + a[2]);
                return 0;
            }
            if (a.Length == 4 && a[0] == "nocrc")
            {
                // Tắt kiểm tra CRC của 1 bundle trong Addressables catalog.bin:
                // sau đường dẫn "...StandaloneWindows64\<Full|Half>\<bundle>" có [crc u32][size u32] (little-endian).
                var c = File.ReadAllBytes(a[1]); var name = Encoding.ASCII.GetBytes("StandaloneWindows64");
                var bn = Encoding.ASCII.GetBytes(a[2]); uint size = uint.Parse(a[3]); int hits = 0;
                for (int i = 0; i + bn.Length <= c.Length; i++)
                {
                    int k = 0; while (k < bn.Length && c[i + k] == bn[k]) k++;
                    if (k < bn.Length) continue;
                    // chỉ nhận chuỗi đường dẫn đầy đủ (có StandaloneWindows64 ngay trước)
                    int st = Math.Max(0, i - 80); bool isPath = false;
                    for (int j = st; j + name.Length <= i && !isPath; j++) { int m = 0; while (m < name.Length && c[j + m] == name[m]) m++; if (m == name.Length) isPath = true; }
                    if (!isPath) continue;
                    for (int p = i + bn.Length; p + 4 <= c.Length && p < i + bn.Length + 512; p++)
                        if (BitConverter.ToUInt32(c, p) == size)
                        {
                            Console.WriteLine("  crc@" + (p - 4) + " = 0x" + BitConverter.ToUInt32(c, p - 4).ToString("X8") + " -> 0");
                            c[p - 4] = c[p - 3] = c[p - 2] = c[p - 1] = 0; hits++; break;
                        }
                }
                if (hits == 0) { Console.Error.WriteLine("LOI: khong tim thay muc CRC"); return 3; }
                File.WriteAllBytes(a[1], c); Console.WriteLine("Da tat CRC (" + hits + " muc)");
                return 0;
            }
            Console.WriteLine("UnityBundle list|extract|replace|nocrc ...");
            return 2;
        }
        catch (Exception ex) { Console.Error.WriteLine("LOI: " + ex); return 1; }
    }
}
