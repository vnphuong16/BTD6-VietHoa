// Review.cs - rà soát bản dịch: input TSV "key<TAB>en<TAB>vi" (\n đã escape), output báo cáo
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class Review
{
    class E { public string K, En, Vi; }
    static string Clean(string s) { s = Regex.Replace(s, "<[^>]*>", ""); s = Regex.Replace(s, @"\{[^}]*\}", " "); s = s.Replace("\\n", " "); return Regex.Replace(s, @"\s+", " ").Trim(); }
    static string Norm(string s) { return Clean(s).ToLowerInvariant().TrimEnd('.', '!', ':', '?'); }

    static int Main(string[] a)
    {
        var enc = new UTF8Encoding(false);
        var L = new List<E>();
        foreach (var l in File.ReadAllLines(a[0], enc)) { var p = l.Split('\t'); if (p.Length >= 3) L.Add(new E { K = p[0], En = p[1], Vi = p[2] }); }
        var o = new StringBuilder();
        var stop = new HashSet<string>((a.Length > 2 ? File.ReadAllLines(a[2], enc) : new string[0]).Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0));

        // 1. Cùng chuỗi EN ngắn -> nhiều bản VI khác nhau
        o.AppendLine("=== 1. CUNG EN, KHAC VI ===");
        foreach (var g in L.Where(e => Clean(e.En).Length <= 60 && Clean(e.En).Length >= 3).GroupBy(e => Norm(e.En)).OrderBy(g => g.Key))
        {
            var vs = g.GroupBy(e => Norm(e.Vi)).ToList(); if (vs.Count < 2) continue;
            o.AppendLine("[" + g.First().En + "]");
            foreach (var v in vs) o.AppendLine("    " + v.First().Vi + "   <- " + string.Join(",", v.Select(x => x.K).Take(6)) + (v.Count() > 6 ? " (+" + (v.Count() - 6) + ")" : ""));
        }

        // 2. Thuật ngữ (cụm Title Case 2-5 từ, dịch thống nhất) xuất hiện trong câu dài nhưng VI không chứa bản dịch
        o.AppendLine("=== 2. THUAT NGU KHONG KHOP TRONG CAU ===");
        var terms = new Dictionary<string, string>();
        foreach (var g in L.GroupBy(e => Norm(e.En)))
        {
            var en = Clean(g.First().En); var w = en.Split(' ');
            if (w.Length < 2 || w.Length > 5 || en.Length > 40 || Regex.IsMatch(en, @"[.!?,:;""()%\d]")) continue;
            if (!w.All(x => x.Length > 0 && (char.IsUpper(x[0]) || x == "of" || x == "the" || x == "and" || x == "a"))) continue;
            var vs = g.Select(e => Norm(e.Vi)).Distinct().ToList(); if (vs.Count != 1) continue;
            if (vs[0] == g.Key || stop.Contains(g.Key)) continue; // giữ nguyên tên riêng
            terms[g.Key] = vs[0];
        }
        var miss = new Dictionary<string, List<E>>();
        var lower = L.Select(e => new { e, en = " " + Clean(e.En).ToLowerInvariant() + " ", vi = Clean(e.Vi).ToLowerInvariant() }).ToList();
        foreach (var t in terms.OrderByDescending(x => x.Key.Length))
        {
            var rx = new Regex(@"(?<![\p{L}\p{N}])" + Regex.Escape(t.Key) + @"s?(?![\p{L}\p{N}])");
            foreach (var x in lower)
            {
                if (Norm(x.e.En) == t.Key) continue;
                if (x.en.IndexOf(t.Key, StringComparison.Ordinal) < 0 || !rx.IsMatch(x.en)) continue;
                if (x.vi.Contains(t.Value)) continue;
                List<E> li; if (!miss.TryGetValue(t.Key, out li)) miss[t.Key] = li = new List<E>(); li.Add(x.e);
            }
        }
        foreach (var m in miss.OrderByDescending(x => x.Value.Count))
        {
            o.AppendLine("[" + m.Key + "] => '" + terms[m.Key] + "'  (" + m.Value.Count + " cho)");
            foreach (var e in m.Value.Take(4)) o.AppendLine("    " + e.K + ": " + Clean(e.Vi).Substring(0, Math.Min(160, Clean(e.Vi).Length)));
        }

        // 3. Chưa dịch / còn tiếng Anh
        o.AppendLine("=== 3. CHUA DICH / CON TIENG ANH ===");
        var engw = new HashSet<string>("the and with your you of for from this that are will when have has into each all can their which more than tower towers monkey attack damage pops bloons upgrade".Split(' '));
        foreach (var e in L)
        {
            var en = Clean(e.En); var vi = Clean(e.Vi); if (en.Split(' ').Length < 3) continue;
            var ws = Regex.Matches(vi.ToLowerInvariant(), @"[a-z]+").Cast<Match>().Select(m => m.Value).ToList();
            int hit = ws.Count(x => engw.Contains(x));
            bool noViet = !Regex.IsMatch(vi, "[à-ỹÀ-ỸđĐăĂâÂêÊôÔơƠưƯ]");
            if (vi == en || hit >= 2 || (noViet && vi.Length > 15)) o.AppendLine("    " + e.K + ": " + vi);
        }

        // 4. Định dạng
        o.AppendLine("=== 4. DINH DANG ===");
        foreach (var e in L)
        {
            var r = new List<string>();
            if (Regex.Matches(e.En, @"\\n").Count != Regex.Matches(e.Vi, @"\\n").Count) r.Add("so dong \\n");
            if (e.Vi.Contains("  ") && !e.En.Contains("  ")) r.Add("2 dau cach");
            if (e.En.TrimEnd().EndsWith(".") != e.Vi.TrimEnd().EndsWith(".") && Clean(e.En).Length > 20) r.Add("dau cham cuoi");
            if (Regex.IsMatch(e.Vi, @"\s[,.!?:](?!\.)")) r.Add("cach truoc dau");
            if (Regex.IsMatch(e.Vi, @"[,](?=[\p{L}])")) r.Add("thieu cach sau dau phay");
            var en = Clean(e.En); var vi = Clean(e.Vi);
            if (en.Length > 3 && en == en.ToUpperInvariant() && Regex.IsMatch(en, "[A-Z]") && vi != vi.ToUpperInvariant()) r.Add("EN viet hoa het, VI khong");
            if (r.Count > 0) o.AppendLine("    " + e.K + " [" + string.Join("; ", r) + "]: " + e.Vi);
        }
        File.WriteAllText(a[1], o.ToString(), enc);
        Console.WriteLine("terms=" + terms.Count + " miss_terms=" + miss.Count + " -> " + a[1]);
        return 0;
    }
}
