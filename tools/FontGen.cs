// FontGen.cs - dựng lại TMP_FontAsset (SDF) từ file TTF/OTF có tiếng Việt
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class FontGen
{
    // Bộ ký tự tiếng Việt (hoa + thường)
    public const string Viet =
        "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúýĂăĐđĨĩŨũƠơƯư" +
        "ẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặẸẹẺẻẼẽẾếỀềỂểỄễỆệỈỉỊịỌọỎỏỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợỤụỦủỨứỪừỬửỮữỰựỲỳỴỵỶỷỸỹ";

    public static byte[] TexBytes(Bundle bd, TV tex)
    {
        var img = tex["image data"].Bytes; if (img != null && img.Length > 0) return img;
        var sd = tex["m_StreamData"]; long off = sd["offset"].L; int size = BitConverter.ToInt32(sd["size"].Raw, 0);
        string path = sd["path"].S; string nm = path.Substring(path.LastIndexOf('/') + 1);
        foreach (var n in bd.Nodes) if (n.Path == nm) { var r = new byte[size]; Buffer.BlockCopy(bd.Get(n), (int)off, r, 0, size); return r; }
        throw new Exception("khong thay " + path);
    }

    public static void SavePng(byte[] a8, int w, int h, string file)
    {
        var flip = new byte[w * h]; for (int y = 0; y < h; y++) Buffer.BlockCopy(a8, (h - 1 - y) * w, flip, y * w, w);
        var bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, flip, w);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bs)); using (var f = File.Create(file)) enc.Save(f);
    }

    // khoảng cách Euclid bình phương 1D (Felzenszwalb)
    static void Edt1(float[] f, int n, float[] d, int[] v, float[] z)
    {
        int k = 0; v[0] = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity;
        for (int q = 1; q < n; q++)
        {
            float s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2 * q - 2 * v[k]);
            while (s <= z[k]) { k--; s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2 * q - 2 * v[k]); }
            k++; v[k] = q; z[k] = s; z[k + 1] = float.PositiveInfinity;
        }
        k = 0;
        for (int q = 0; q < n; q++) { while (z[k + 1] < q) k++; d[q] = (q - v[k]) * (q - v[k]) + f[v[k]]; }
    }
    static float[] Edt(bool[] fg, int w, int h)
    {
        const float INF = 1e20f; var g = new float[w * h];
        for (int i = 0; i < g.Length; i++) g[i] = fg[i] ? 0 : INF;
        int m = Math.Max(w, h); var f = new float[m]; var d = new float[m]; var v = new int[m]; var z = new float[m + 1];
        for (int x = 0; x < w; x++) { for (int y = 0; y < h; y++) f[y] = g[y * w + x]; Edt1(f, h, d, v, z); for (int y = 0; y < h; y++) g[y * w + x] = d[y]; }
        for (int y = 0; y < h; y++) { for (int x = 0; x < w; x++) f[x] = g[y * w + x]; Edt1(f, w, d, v, z); for (int x = 0; x < w; x++) g[y * w + x] = d[x]; }
        return g;
    }

    class G { public uint U; public ushort Gi; public Geometry Geo; public Rect Box; public double Adv; public int W, H, X, Y; public byte[] Sdf; public uint Index; }

    // Dựng lại font asset: trả về object font, texture, (materials cập nhật nếu cần)
    public static void Rebuild(Bundle bd, SFile sf, long fontPid, string ttf, float pt, float gradScaleK, Dictionary<long, byte[]> repl, TextWriter log)
    {
        var fo = sf.Find(fontPid); var fa = sf.ReadObj(fo);
        long texPid = fa["m_AtlasTextures"]["Array"].A[0]["m_PathID"].L; var to = sf.Find(texPid); var tex = sf.ReadObj(to);
        int AW = fa["m_AtlasWidth"].I, AH = fa["m_AtlasHeight"].I, PAD = fa["m_AtlasPadding"].I;
        var gt = new GlyphTypeface(new Uri(Path.GetFullPath(ttf)));
        var map = gt.CharacterToGlyphMap;

        // bộ ký tự = ký tự gốc + tiếng Việt
        var want = new SortedSet<uint>();
        foreach (var c in fa["m_CharacterTable"]["Array"].A) want.Add(BitConverter.ToUInt32(c["m_Unicode"].Raw, 0));
        foreach (var ch in Viet) want.Add(ch);
        for (uint c = 0x20; c < 0x7f; c++) want.Add(c);
        List<uint> miss; List<G> gl; Dictionary<ushort, G> byGi; List<G> uniq; int cy, rowH; float pt0 = pt;
    retry:
        miss = new List<uint>(); gl = new List<G>(); byGi = new Dictionary<ushort, G>();
        foreach (var u in want)
        {
            ushort gi; if (!map.TryGetValue((int)u, out gi)) { miss.Add(u); continue; }
            G g; if (byGi.TryGetValue(gi, out g)) { gl.Add(new G { U = u, Gi = gi, Index = g.Index }); continue; }
            g = new G { U = u, Gi = gi, Adv = gt.AdvanceWidths[gi] * pt };
            g.Geo = gt.GetGlyphOutline(gi, pt, pt); g.Box = g.Geo.Bounds;
            if (g.Box.IsEmpty || g.Box.Width <= 0) { g.W = g.H = 0; }
            else { g.W = (int)Math.Ceiling(g.Box.Width) + 1; g.H = (int)Math.Ceiling(g.Box.Height) + 1; }
            g.Index = (uint)(byGi.Count + 1); byGi[gi] = g; gl.Add(g);
        }
        // các ký tự gốc mà font mới không có: giữ nguyên ký tự thì không được -> báo
        if (miss.Count > 0) log.WriteLine("  font moi thieu " + miss.Count + " ky tu: " + string.Join(" ", miss.Select(x => "U+" + x.ToString("X4")).Take(30)));

        // xếp kệ (shelf packing)
        uniq = byGi.Values.Where(g => g.W > 0).OrderByDescending(g => g.H).ThenByDescending(g => g.W).ToList();
        int cx = 0; cy = 0; rowH = 0;
        foreach (var g in uniq)
        {
            int cw = g.W + 2 * PAD, ch = g.H + 2 * PAD;
            if (cx + cw > AW) { cx = 0; cy += rowH; rowH = 0; }
            if (cy + ch > AH)
            {
                if (AW < 1024 || AH < 1024) { AW = Math.Max(AW, 1024); AH = Math.Max(AH, 1024); goto retry; }
                if (pt <= pt0 * 0.6f) throw new Exception("atlas " + AW + "x" + AH + " khong du (glyph " + uniq.Count + ")");
                pt -= 1; goto retry;
            }
            g.X = cx + PAD; g.Y = cy + PAD; cx += cw; rowH = Math.Max(rowH, ch);
        }
        log.WriteLine("  " + gt.FamilyNames.Values.First() + " pt=" + pt + " glyph=" + byGi.Count + " ky tu=" + gl.Count + " atlas dung toi y=" + (cy + rowH) + "/" + AH);

        // vẽ SDF
        const int S = 8; float spread = (PAD + 1) * gradScaleK;
        var atlas = new byte[AW * AH];
        foreach (var g in uniq)
        {
            int bw = (g.W + 2 * PAD) * S, bh = (g.H + 2 * PAD) * S;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(S, 0, 0, S, (-g.Box.Left + PAD) * S, (-g.Box.Top + PAD) * S));
                dc.DrawGeometry(Brushes.White, null, g.Geo);
            }
            var rtb = new RenderTargetBitmap(bw, bh, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            var px = new byte[bw * bh * 4]; rtb.CopyPixels(px, bw * 4, 0);
            var inside = new bool[bw * bh]; var outside = new bool[bw * bh];
            for (int i = 0; i < bw * bh; i++) { bool on = px[i * 4 + 3] >= 128; inside[i] = on; outside[i] = !on; }
            var dIn = Edt(inside, bw, bh);   // khoảng cách tới điểm trong
            var dOut = Edt(outside, bw, bh); // khoảng cách tới điểm ngoài
            int cw = g.W + 2 * PAD, chh = g.H + 2 * PAD;
            for (int ty = 0; ty < chh; ty++)
                for (int tx = 0; tx < cw; tx++)
                {
                    int sx = tx * S + S / 2, sy = ty * S + S / 2; int i = sy * bw + sx;
                    float dist = inside[i] ? (float)Math.Sqrt(dOut[i]) - 0.5f : -((float)Math.Sqrt(dIn[i]) - 0.5f);
                    dist /= S; // texel
                    float a = 0.5f + dist / (2 * spread); if (a < 0) a = 0; if (a > 1) a = 1;
                    int ax = g.X - PAD + tx, ay = g.Y - PAD + (chh - 1 - ty); // hàng 0 = đáy
                    if (ax >= 0 && ax < AW && ay >= 0 && ay < AH) { byte b = (byte)Math.Round(a * 255); if (b > atlas[ay * AW + ax]) atlas[ay * AW + ax] = b; }
                }
        }

        // bảng glyph & ký tự
        var gtab = fa["m_GlyphTable"]["Array"]; var proto = gtab.A[0]; var ng = new List<TV>();
        foreach (var g in byGi.Values.OrderBy(x => x.Index))
        {
            var e = proto.Clone(); BitConverter.GetBytes(g.Index).CopyTo(e["m_Index"].Raw, 0);
            var m = e["m_Metrics"];
            m["m_Width"].F = g.W; m["m_Height"].F = g.H;
            m["m_HorizontalBearingX"].F = g.W > 0 ? (float)g.Box.Left : 0; m["m_HorizontalBearingY"].F = g.W > 0 ? (float)-g.Box.Top : 0;
            m["m_HorizontalAdvance"].F = (float)g.Adv;
            var r = e["m_GlyphRect"]; r["m_X"].I = g.X; r["m_Y"].I = g.W > 0 ? g.Y : 0; r["m_Width"].I = g.W; r["m_Height"].I = g.H;
            e["m_Scale"].F = 1; e["m_AtlasIndex"].I = 0; ng.Add(e);
        }
        gtab.A = ng;
        var ctab = fa["m_CharacterTable"]["Array"]; var cproto = ctab.A[0]; var nc = new List<TV>();
        foreach (var g in gl.OrderBy(x => x.U))
        {
            var e = cproto.Clone(); e["m_ElementType"].Raw[0] = 1; BitConverter.GetBytes(g.U).CopyTo(e["m_Unicode"].Raw, 0);
            BitConverter.GetBytes(g.Index).CopyTo(e["m_GlyphIndex"].Raw, 0); e["m_Scale"].F = 1; nc.Add(e);
        }
        ctab.A = nc;
        var used = fa["m_UsedGlyphRects"]["Array"]; var rproto = used.A.Count > 0 ? used.A[0] : fa["m_FreeGlyphRects"]["Array"].A[0]; var nu = new List<TV>();
        foreach (var g in uniq) { var e = rproto.Clone(); e["m_X"].I = g.X - PAD; e["m_Y"].I = g.Y - PAD; e["m_Width"].I = g.W + 2 * PAD; e["m_Height"].I = g.H + 2 * PAD; nu.Add(e); }
        used.A = nu; fa["m_FreeGlyphRects"]["Array"].A = new List<TV>();
        foreach (var k in new[] { "m_GlyphPairAdjustmentRecords", "m_MarkToBaseAdjustmentRecords", "m_MarkToMarkAdjustmentRecords", "m_LigatureSubstitutionRecords", "m_MultipleSubstitutionRecords" })
            if (fa["m_FontFeatureTable"].Has(k)) fa["m_FontFeatureTable"][k]["Array"].A = new List<TV>();

        // FaceInfo
        var fi = fa["m_FaceInfo"]; var en = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        string fam = gt.FamilyNames.ContainsKey(en) ? gt.FamilyNames[en] : gt.FamilyNames.Values.First();
        string sty = gt.FaceNames.ContainsKey(en) ? gt.FaceNames[en] : gt.FaceNames.Values.First();
        float asc = (float)(gt.Baseline * pt), lh = (float)(gt.Height * pt), desc = asc - lh;
        fi["m_FamilyName"].S = fam; fi["m_StyleName"].S = sty; fi["m_PointSize"].F = pt; fi["m_Scale"].F = 1;
        fi["m_UnitsPerEM"].I = 1000; fi["m_LineHeight"].F = lh; fi["m_AscentLine"].F = asc;
        fi["m_CapLine"].F = (float)(gt.CapsHeight * pt); fi["m_MeanLine"].F = (float)(gt.XHeight * pt); fi["m_Baseline"].F = 0; fi["m_DescentLine"].F = desc;
        fi["m_SuperscriptOffset"].F = asc; fi["m_SubscriptOffset"].F = desc;
        fi["m_UnderlineOffset"].F = (float)(gt.UnderlinePosition * pt); fi["m_UnderlineThickness"].F = (float)(gt.UnderlineThickness * pt);
        fi["m_StrikethroughOffset"].F = (float)(gt.StrikethroughPosition * pt); fi["m_StrikethroughThickness"].F = (float)(gt.StrikethroughThickness * pt);
        fi["m_TabWidth"].F = (float)(byGi.Values.Where(x => x.U == 32).Select(x => x.Adv).DefaultIfEmpty(pt / 4).First());
        fa["m_CreationSettings"]["pointSize"].I = (int)pt;

        // kích thước atlas mới
        int oldW = fa["m_AtlasWidth"].I, oldH = fa["m_AtlasHeight"].I;
        fa["m_AtlasWidth"].I = AW; fa["m_AtlasHeight"].I = AH;
        fa["m_CreationSettings"]["atlasWidth"].I = AW; fa["m_CreationSettings"]["atlasHeight"].I = AH;
        tex["m_Width"].I = AW; tex["m_Height"].I = AH;
        if (AW != oldW || AH != oldH)
        {
            int nm = 0;
            foreach (var o in sf.Objs)
            {
                if (o.ClassId != 21) continue; var mat = sf.ReadObj(o); var sp = mat["m_SavedProperties"]; bool uses = false;
                foreach (var te in sp["m_TexEnvs"]["Array"].A)
                    if (te["first"].S == "_MainTex" && te["second"]["m_Texture"]["m_PathID"].L == texPid && te["second"]["m_Texture"]["m_FileID"].I == 0) uses = true;
                if (!uses) continue;
                foreach (var fl in sp["m_Floats"]["Array"].A)
                {
                    if (fl["first"].S == "_TextureWidth") fl["second"].F = AW;
                    if (fl["first"].S == "_TextureHeight") fl["second"].F = AH;
                }
                repl[o.PathId] = TT.ToBytes(mat); nm++;
            }
            log.WriteLine("  atlas " + oldW + "x" + oldH + " -> " + AW + "x" + AH + ", cap nhat " + nm + " material");
        }

        // texture: nhúng ảnh trực tiếp (không dùng resS)
        tex["image data"].Bytes = atlas; tex["m_CompleteImageSize"].Raw = BitConverter.GetBytes((uint)atlas.Length);
        var sdd = tex["m_StreamData"]; sdd["offset"].Raw = new byte[8]; sdd["size"].Raw = new byte[4]; sdd["path"].S = "";
        repl[fontPid] = TT.ToBytes(fa); repl[texPid] = TT.ToBytes(tex);
        if (Environment.GetEnvironmentVariable("FONTGEN_PNG") != null) SavePng(atlas, AW, AH, Path.Combine(Environment.GetEnvironmentVariable("FONTGEN_PNG"), fontPid + ".png"));
    }
}
