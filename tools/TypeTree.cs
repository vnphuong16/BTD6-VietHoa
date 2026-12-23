// TypeTree.cs - đọc/ghi object Unity theo typetree (để sửa TMP_FontAsset, Texture2D, Material)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

class TNode
{
    public string Type, Name; public int Size, Level, Meta; public byte Flags; public List<TNode> Kids = new List<TNode>();
    public bool Align { get { return (Meta & 0x4000) != 0; } }
    public bool IsArray { get { return (Flags & 1) != 0; } }
    public TNode Kid(string n) { foreach (var k in Kids) if (k.Name == n) return k; return null; }
}

class TV
{
    public TNode N; public byte[] Raw; public string S; public List<TV> K; public List<TV> A; public byte[] Bytes;
    public TV this[string name] { get { foreach (var k in K) if (k.N.Name == name) return k; throw new Exception("khong co truong " + name); } }
    public bool Has(string name) { if (K == null) return false; foreach (var k in K) if (k.N.Name == name) return true; return false; }
    public int I { get { return Raw.Length == 1 ? Raw[0] : Raw.Length == 2 ? BitConverter.ToInt16(Raw, 0) : BitConverter.ToInt32(Raw, 0); } set { var b = BitConverter.GetBytes(value); Array.Copy(b, Raw, Raw.Length); } }
    public long L { get { return BitConverter.ToInt64(Raw, 0); } set { Raw = BitConverter.GetBytes(value); } }
    public float F { get { return BitConverter.ToSingle(Raw, 0); } set { Raw = BitConverter.GetBytes(value); } }
    public TV Clone()
    {
        var c = new TV { N = N, S = S };
        if (Raw != null) c.Raw = (byte[])Raw.Clone();
        if (Bytes != null) c.Bytes = (byte[])Bytes.Clone();
        if (K != null) { c.K = new List<TV>(); foreach (var k in K) c.K.Add(k.Clone()); }
        if (A != null) { c.A = new List<TV>(); foreach (var k in A) c.A.Add(k.Clone()); }
        return c;
    }
}

static class TT
{
    static string common;
    public static string Common()
    {
        if (common == null)
        {
            var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "commonstrings.txt");
            if (!File.Exists(f)) f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\\tools\\commonstrings.txt");
            common = File.ReadAllText(f);
        }
        return common;
    }
    static string Str(byte[] local, uint off)
    {
        if ((off & 0x80000000) != 0) { var c = Common(); int o = (int)(off & 0x7fffffff); int e = c.IndexOf('\0', o); return c.Substring(o, e - o); }
        int s = (int)off, p = s; while (local[p] != 0) p++; return Encoding.UTF8.GetString(local, s, p - s);
    }
    public static TNode Parse(byte[] b, int pos, int nodes, int sbuf)
    {
        var sb = new byte[sbuf]; Buffer.BlockCopy(b, pos + nodes * 32, sb, 0, sbuf);
        var flat = new List<TNode>();
        for (int i = 0; i < nodes; i++)
        {
            int p = pos + i * 32;
            var n = new TNode
            {
                Level = b[p + 2], Flags = b[p + 3],
                Type = Str(sb, BitConverter.ToUInt32(b, p + 4)), Name = Str(sb, BitConverter.ToUInt32(b, p + 8)),
                Size = BitConverter.ToInt32(b, p + 12), Meta = BitConverter.ToInt32(b, p + 20)
            };
            flat.Add(n);
        }
        var st = new Stack<TNode>(); TNode root = flat[0]; st.Push(root);
        for (int i = 1; i < flat.Count; i++)
        {
            while (st.Peek().Level >= flat[i].Level) st.Pop();
            st.Peek().Kids.Add(flat[i]); st.Push(flat[i]);
        }
        return root;
    }

    static bool IsPrim(TNode n) { return n.Kids.Count == 0 && n.Type != "string"; }

    public static TV Read(TNode n, byte[] d, ref int p, int baseP)
    {
        var v = new TV { N = n };
        if (n.Type == "string")
        {
            int l = BitConverter.ToInt32(d, p); p += 4; v.S = Encoding.UTF8.GetString(d, p, l); p += l;
            p = baseP + ((p - baseP + 3) & ~3);
        }
        else if (n.Type == "TypelessData")
        {
            int l = BitConverter.ToInt32(d, p); p += 4; v.Bytes = new byte[l]; Buffer.BlockCopy(d, p, v.Bytes, 0, l); p += l;
        }
        else if (n.IsArray)
        {
            int cnt = BitConverter.ToInt32(d, p); p += 4; var el = n.Kids[1];
            if (IsPrim(el) && el.Size == 1) { v.Bytes = new byte[cnt]; Buffer.BlockCopy(d, p, v.Bytes, 0, cnt); p += cnt; }
            else { v.A = new List<TV>(cnt); for (int i = 0; i < cnt; i++) v.A.Add(Read(el, d, ref p, baseP)); }
        }
        else if (n.Kids.Count == 0)
        {
            v.Raw = new byte[n.Size]; Buffer.BlockCopy(d, p, v.Raw, 0, n.Size); p += n.Size;
        }
        else
        {
            v.K = new List<TV>(); foreach (var k in n.Kids) v.K.Add(Read(k, d, ref p, baseP));
        }
        if (n.Align) p = baseP + ((p - baseP + 3) & ~3);
        return v;
    }

    public static void Write(TV v, MemoryStream o)
    {
        var n = v.N;
        if (n.Type == "string")
        {
            var b = Encoding.UTF8.GetBytes(v.S ?? ""); o.Write(BitConverter.GetBytes(b.Length), 0, 4); o.Write(b, 0, b.Length);
            while (o.Length % 4 != 0) o.WriteByte(0);
        }
        else if (n.Type == "TypelessData") { o.Write(BitConverter.GetBytes(v.Bytes.Length), 0, 4); o.Write(v.Bytes, 0, v.Bytes.Length); }
        else if (n.IsArray)
        {
            if (v.Bytes != null) { o.Write(BitConverter.GetBytes(v.Bytes.Length), 0, 4); o.Write(v.Bytes, 0, v.Bytes.Length); }
            else { o.Write(BitConverter.GetBytes(v.A.Count), 0, 4); foreach (var x in v.A) Write(x, o); }
        }
        else if (n.Kids.Count == 0) o.Write(v.Raw, 0, v.Raw.Length);
        else foreach (var k in v.K) Write(k, o);
        if (n.Align) while (o.Length % 4 != 0) o.WriteByte(0);
    }

    public static byte[] ToBytes(TV v) { var o = new MemoryStream(); Write(v, o); return o.ToArray(); }

    public static void Dump(TV v, TextWriter w, string ind, int maxItems)
    {
        var n = v.N; string h = ind + n.Name + " (" + n.Type + ")";
        if (v.S != null) { w.WriteLine(h + " = \"" + (v.S.Length > 200 ? v.S.Substring(0, 200) + "..." : v.S) + "\""); return; }
        if (v.Bytes != null) { w.WriteLine(h + " bytes[" + v.Bytes.Length + "]"); return; }
        if (v.Raw != null)
        {
            string val;
            if (n.Type == "float") val = v.F.ToString("R");
            else if (n.Size == 8) val = v.L.ToString();
            else if (n.Type == "bool") val = (v.Raw[0] != 0).ToString();
            else if (n.Type == "unsigned int" || n.Type == "UInt32") val = BitConverter.ToUInt32(v.Raw, 0).ToString();
            else val = v.I.ToString();
            w.WriteLine(h + " = " + val); return;
        }
        if (v.A != null)
        {
            w.WriteLine(h + " [" + v.A.Count + "]");
            for (int i = 0; i < v.A.Count && i < maxItems; i++) Dump(v.A[i], w, ind + "  [" + i + "] ", maxItems);
            return;
        }
        w.WriteLine(h);
        foreach (var k in v.K) Dump(k, w, ind + "  ", maxItems);
    }
}
