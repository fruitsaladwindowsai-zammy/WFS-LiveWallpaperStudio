using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace WfsStudio
{
    public class RemoteWallpaperItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Source { get; set; }
        public string Category { get; set; }
        public string Resolution { get; set; }
        public string ThumbUrl { get; set; }
        public string PreviewVideoUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string DetailUrl { get; set; }
        public double Relevance { get; set; }

        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object>
            {
                { "id", Id ?? "" },
                { "title", Title ?? "Live Wallpaper" },
                { "source", Source ?? "" },
                { "category", Category ?? "Featured" },
                { "resolution", Resolution ?? "HD" },
                { "thumbUrl", ThumbUrl ?? "" },
                { "previewVideoUrl", PreviewVideoUrl ?? "" },
                { "downloadUrl", DownloadUrl ?? "" },
                { "detailUrl", DetailUrl ?? "" }
            };
        }
    }

    /// <summary>
    /// Native content aggregator that pulls structured live wallpaper feeds, thumbnails, preview MP4s,
    /// and direct download links from free sources, with Damerau-Levenshtein typo-tolerant search ranking.
    /// </summary>
    public static class WallpaperFeedService
    {
        private const string UserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        static WallpaperFeedService()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        private class CachedFeed
        {
            public DateTime ExpiresUtc;
            public List<RemoteWallpaperItem> Items;
        }

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, CachedFeed> FeedCache =
            new Dictionary<string, CachedFeed>(StringComparer.OrdinalIgnoreCase);

        public static Task<List<RemoteWallpaperItem>> FetchFeedAsync(string source, string category, string query)
        {
            return FetchFeedAsync(source, category, query, 1, 1);
        }

        public static async Task<List<RemoteWallpaperItem>> FetchFeedAsync(string source, string category, string query, int startPage, int pageCount)
        {
            string src = (source ?? "all").ToLowerInvariant();
            string cat = (category ?? "trending").ToLowerInvariant();
            string q = Regex.Replace((query ?? "").Trim(), @"\s+", " ");
            int page = Math.Max(1, startPage);
            int pages = Math.Max(1, Math.Min(5, pageCount));
            string cacheKey = src + "|" + cat + "|" + q.ToLowerInvariant() + "|p" + page + "x" + pages;

            lock (CacheLock)
            {
                CachedFeed hit;
                if (FeedCache.TryGetValue(cacheKey, out hit) && hit.ExpiresUtc > DateTime.UtcNow)
                    return hit.Items;
            }

            List<RemoteWallpaperItem> finalItems;
            if (!string.IsNullOrEmpty(q))
            {
                finalItems = await SearchWithRelevanceAsync(src, q, page, pages);
            }
            else
            {
                finalItems = await FetchPagesRangeAsync(src, cat, "", page, pages);
            }

            if (finalItems.Count > 0 || !string.IsNullOrEmpty(q))
            {
                lock (CacheLock)
                {
                    FeedCache[cacheKey] = new CachedFeed
                    {
                        ExpiresUtc = DateTime.UtcNow.AddMinutes(5),
                        Items = finalItems
                    };
                }
            }

            return finalItems;
        }

        private static async Task<List<RemoteWallpaperItem>> FetchPagesRangeAsync(string src, string cat, string q, int startPage, int pageCount)
        {
            var pageTasks = new List<Task<List<RemoteWallpaperItem>>>();
            for (int p = startPage; p < startPage + pageCount; p++)
            {
                pageTasks.Add(FetchAllSourcesOnceAsync(src, cat, q, p));
            }
            var batches = await Task.WhenAll(pageTasks);
            var combined = new List<RemoteWallpaperItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var batch in batches)
            {
                AddUniqueCandidates(combined, seen, batch);
            }
            return combined;
        }

        private static async Task<List<RemoteWallpaperItem>> SearchWithRelevanceAsync(string src, string rawQuery, int startPage = 1, int pageCount = 1)
        {
            var queriesToTry = BuildPrimarySearchQueries(rawQuery);
            var candidates = new List<RemoteWallpaperItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string qv in queriesToTry)
            {
                var batch = await FetchPagesRangeAsync(src, "search", qv, startPage, pageCount);
                AddUniqueCandidates(candidates, seen, batch);
            }

            var ranked = ScoreAndFilterCandidates(candidates, rawQuery);

            // If strict/compound queries found fewer than 3 strong matches (e.g. typo like "strom trouper"),
            // expand with phonetic/transposition variants on page 1 and re-rank against the original query.
            if (startPage == 1 && ranked.Count < 3)
            {
                var fallbackQueries = BuildTypoRepairQueries(rawQuery);
                foreach (string fq in fallbackQueries)
                {
                    if (queriesToTry.Contains(fq)) continue;
                    var batch = await FetchPagesRangeAsync(src, "search", fq, 1, 1);
                    AddUniqueCandidates(candidates, seen, batch);
                }
                ranked = ScoreAndFilterCandidates(candidates, rawQuery);
            }

            return ranked;
        }

        private static void AddUniqueCandidates(
            List<RemoteWallpaperItem> target,
            HashSet<string> seen,
            List<RemoteWallpaperItem> batch)
        {
            foreach (var it in batch)
            {
                string key = (it.Source ?? "") + "|" + (it.DetailUrl ?? it.Title ?? "");
                if (seen.Add(key))
                    target.Add(it);
            }
        }

        private static List<string> BuildPrimarySearchQueries(string rawQuery)
        {
            var list = new List<string>();
            string q = rawQuery.Trim();
            if (!string.IsNullOrEmpty(q)) list.Add(q);

            string[] parts = Tokenize(q);
            if (parts.Length >= 2)
            {
                string joined = string.Join("", parts);
                if (!list.Contains(joined)) list.Add(joined);
            }
            return list;
        }

        private static List<string> BuildTypoRepairQueries(string rawQuery)
        {
            var outList = new List<string>();
            string[] tokens = Tokenize(rawQuery);
            var perTokenVariants = new List<List<string>>();

            foreach (string t in tokens)
            {
                var tv = new List<string> { t };
                if (t.Length >= 4)
                {
                    // Common phonetic vowel/consonant normalizations (e.g. trouper -> trooper, ph -> f)
                    string[][] rules =
                    {
                        new[] { "ou", "oo" },
                        new[] { "oo", "ou" },
                        new[] { "ei", "ie" },
                        new[] { "ie", "ei" },
                        new[] { "ph", "f" },
                        new[] { "ck", "k" }
                    };
                    foreach (var r in rules)
                    {
                        if (t.Contains(r[0]))
                        {
                            string rep = t.Replace(r[0], r[1]);
                            if (!tv.Contains(rep)) tv.Add(rep);
                        }
                    }

                    // Adjacent transposition swaps (e.g. strom -> storm)
                    for (int i = 0; i < t.Length - 1; i++)
                    {
                        if (t[i] == t[i + 1]) continue;
                        char[] arr = t.ToCharArray();
                        char tmp = arr[i];
                        arr[i] = arr[i + 1];
                        arr[i + 1] = tmp;
                        string swapped = new string(arr);
                        if (!tv.Contains(swapped)) tv.Add(swapped);
                    }
                }
                perTokenVariants.Add(tv);
            }

            if (perTokenVariants.Count == 1)
            {
                foreach (string v in perTokenVariants[0])
                {
                    if (!outList.Contains(v) && outList.Count < 5) outList.Add(v);
                }
            }
            else if (perTokenVariants.Count >= 2)
            {
                // Combine best phonetic + single-transposition pairs
                for (int i = 0; i < Math.Min(3, perTokenVariants[0].Count); i++)
                {
                    for (int j = 0; j < Math.Min(3, perTokenVariants[1].Count); j++)
                    {
                        string t0 = perTokenVariants[0][i];
                        string t1 = perTokenVariants[1][j];
                        string spaced = t0 + " " + t1;
                        string joined = t0 + t1;
                        if (!outList.Contains(joined) && outList.Count < 8) outList.Add(joined);
                        if (!outList.Contains(spaced) && outList.Count < 8) outList.Add(spaced);
                    }
                }
                // Also query the longest repaired token alone to catch broader matches
                string longest = "";
                foreach (var tv in perTokenVariants)
                {
                    string pick = tv.Count > 1 ? tv[1] : tv[0];
                    if (pick.Length > longest.Length) longest = pick;
                }
                if (!string.IsNullOrEmpty(longest) && !outList.Contains(longest))
                    outList.Add(longest);
            }

            return outList;
        }

        public static List<RemoteWallpaperItem> ScoreAndFilterCandidates(List<RemoteWallpaperItem> items, string rawQuery)
        {
            var passed = new List<RemoteWallpaperItem>();
            foreach (var it in items)
            {
                double score = ComputeRelevance(it.Title, it.Category, it.DetailUrl, rawQuery);
                if (score >= 0.48)
                {
                    it.Relevance = score;
                    passed.Add(it);
                }
            }
            passed.Sort((a, b) => b.Relevance.CompareTo(a.Relevance));
            return passed;
        }

        public static double ComputeRelevance(string title, string category, string detailUrl, string query)
        {
            string[] qTokens = Tokenize(query);
            if (qTokens.Length == 0) return 1.0;

            string slugPart = "";
            try
            {
                if (!string.IsNullOrEmpty(detailUrl))
                    slugPart = new Uri(detailUrl).AbsolutePath.Replace('-', ' ').Replace('/', ' ');
            }
            catch { }

            string combinedText = ((title ?? "") + " " + (category ?? "") + " " + slugPart).Trim();
            string[] cTokens = Tokenize(combinedText);
            if (cTokens.Length == 0) return 0.0;

            string qJoined = string.Join("", qTokens);
            string cJoined = string.Join("", cTokens);

            double bestJoined = 0.0;
            if (cJoined.Contains(qJoined))
            {
                bestJoined = 1.0;
            }
            else
            {
                // Compare joined query against single tokens and adjacent 2-token pairs
                foreach (string ct in cTokens)
                {
                    if (Math.Abs(ct.Length - qJoined.Length) <= 4)
                    {
                        double sim = DamerauSimilarity(qJoined, ct);
                        if (sim > bestJoined) bestJoined = sim;
                    }
                }
                for (int i = 0; i < cTokens.Length - 1; i++)
                {
                    string pair = cTokens[i] + cTokens[i + 1];
                    if (Math.Abs(pair.Length - qJoined.Length) <= 4)
                    {
                        double sim = DamerauSimilarity(qJoined, pair);
                        if (sim > bestJoined) bestJoined = sim;
                    }
                }
            }

            double tokenSum = 0.0;
            double minTokenSim = 1.0;
            foreach (string qt in qTokens)
            {
                double bestT = 0.0;
                foreach (string ct in cTokens)
                {
                    if (ct == qt) { bestT = 1.0; break; }
                    if (qt.Length >= 4 && ct.Contains(qt)) { bestT = Math.Max(bestT, 0.92); continue; }
                    double sim = DamerauSimilarity(qt, ct);
                    if (sim > bestT) bestT = sim;
                }
                tokenSum += bestT;
                if (bestT < minTokenSim) minTokenSim = bestT;
            }
            double avgToken = tokenSum / qTokens.Length;

            // Multi-word queries require either strong compound match OR all tokens reasonably matched
            if (qTokens.Length >= 2 && bestJoined < 0.72 && minTokenSim < 0.55)
                return Math.Min(avgToken * 0.45, 0.40);

            return Math.Max(bestJoined, avgToken);
        }

        private static string[] Tokenize(string s)
        {
            var matches = Regex.Matches((s ?? "").ToLowerInvariant(), @"[a-z0-9]+");
            var arr = new string[matches.Count];
            for (int i = 0; i < matches.Count; i++) arr[i] = matches[i].Value;
            return arr;
        }

        private static double DamerauSimilarity(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0.0;
            if (a == b) return 1.0;
            int maxLen = Math.Max(a.Length, b.Length);
            int dist = DamerauLevenshteinDistance(a, b);
            return 1.0 - (double)dist / maxLen;
        }

        private static int DamerauLevenshteinDistance(string a, string b)
        {
            int n = a.Length;
            int m = b.Length;
            var d = new int[n + 1, m + 1];
            for (int i = 0; i <= n; i++) d[i, 0] = i;
            for (int j = 0; j <= m; j++) d[0, j] = j;

            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= m; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int val = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);

                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                        val = Math.Min(val, d[i - 2, j - 2] + cost);

                    d[i, j] = val;
                }
            }
            return d[n, m];
        }

        private static async Task<List<RemoteWallpaperItem>> FetchAllSourcesOnceAsync(string src, string cat, string q, int page = 1)
        {
            var tasks = new List<Task<List<RemoteWallpaperItem>>>();
            if (src == "all" || src == "motionbgs")
                tasks.Add(FetchMotionBgsSafeAsync(cat, q, page));
            if (src == "all" || src == "desktophut")
                tasks.Add(FetchDesktopHutSafeAsync(cat, q, page));
            if (src == "all" || src == "moewalls")
                tasks.Add(FetchMoeWallsSafeAsync(cat, q, page));

            var results = await Task.WhenAll(tasks);
            var merged = new List<RemoteWallpaperItem>();

            int maxLen = 0;
            foreach (var list in results)
                if (list.Count > maxLen) maxLen = list.Count;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < maxLen; i++)
            {
                foreach (var list in results)
                {
                    if (i < list.Count)
                    {
                        var item = list[i];
                        string key = item.Source + "|" + item.Title;
                        if (seen.Add(key))
                            merged.Add(item);
                    }
                }
            }

            return merged;
        }

        public static async Task<Dictionary<string, object>> ResolveDetailAsync(string source, string detailUrl, string currentDownloadUrl, string currentPreviewUrl)
        {
            string dl = currentDownloadUrl ?? "";
            string pv = currentPreviewUrl ?? "";
            string s = (source ?? "").ToLowerInvariant();

            try
            {
                if (!string.IsNullOrEmpty(detailUrl))
                {
                    string html = await FetchHtmlAsync(detailUrl, 9000);
                    if (s == "desktophut")
                    {
                        var m = Regex.Match(html, @"https?://media\.desktophut\.com/files/[^""'\s>]+\.mp4", RegexOptions.IgnoreCase);
                        if (!m.Success)
                            m = Regex.Match(html, @"https?://www\.desktophut\.com/files/[^""'\s>]+\.mp4", RegexOptions.IgnoreCase);
                        if (m.Success) dl = m.Value;

                        var mp = Regex.Match(html, @"https?://media\.desktophut\.com/previews/[^""'\s>]+\.mp4", RegexOptions.IgnoreCase);
                        if (mp.Success) pv = mp.Value;
                    }
                    else if (s == "motionbgs")
                    {
                        var mp = Regex.Match(html, @"/media/\d+/[^""'\s>]+\.mp4", RegexOptions.IgnoreCase);
                        if (mp.Success) pv = "https://motionbgs.com" + mp.Value;

                        var md4k = Regex.Match(html, @"href=[""']?(/dl/4k/\d+)[""'\s>]", RegexOptions.IgnoreCase);
                        var mdHd = Regex.Match(html, @"href=[""']?(/dl/hd/\d+)[""'\s>]", RegexOptions.IgnoreCase);
                        if (md4k.Success) dl = "https://motionbgs.com" + md4k.Groups[1].Value;
                        else if (mdHd.Success) dl = "https://motionbgs.com" + mdHd.Groups[1].Value;
                    }
                    else if (s == "moewalls")
                    {
                        var mp = Regex.Match(html, @"<source[^>]+src=[""']([^""']+\.(?:webm|mp4))[""']", RegexOptions.IgnoreCase);
                        if (mp.Success)
                        {
                            string u = mp.Groups[1].Value;
                            if (u.StartsWith("/")) u = "https://moewalls.com" + u;
                            pv = u;
                            if (string.IsNullOrEmpty(dl)) dl = u;
                        }
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(dl) && !string.IsNullOrEmpty(pv))
                dl = pv;

            return new Dictionary<string, object>
            {
                { "downloadUrl", dl },
                { "previewVideoUrl", pv }
            };
        }

        private static async Task<List<RemoteWallpaperItem>> FetchMotionBgsSafeAsync(string category, string query, int page = 1)
        {
            var items = new List<RemoteWallpaperItem>();
            try
            {
                int p = Math.Max(1, page);
                string url = p > 1 ? "https://motionbgs.com/" + p + "/" : "https://motionbgs.com/";
                if (!string.IsNullOrEmpty(query))
                {
                    url = "https://motionbgs.com/search?q=" + Uri.EscapeDataString(query) + (p > 1 ? "&page=" + p : "");
                }
                else if (category == "4k")
                {
                    url = p > 1 ? "https://motionbgs.com/4k/" + p + "/" : "https://motionbgs.com/4k/";
                }
                else if (category == "anime" || category == "nature" || category == "cyberpunk" || category == "abstract" || category == "gaming" || category == "space")
                {
                    string tag = Uri.EscapeDataString(category);
                    url = p > 1 ? "https://motionbgs.com/tag:" + tag + "/" + p + "/" : "https://motionbgs.com/tag:" + tag + "/";
                }

                string html = await FetchHtmlAsync(url, 8000);
                var rx = new Regex(
                    @"<a[^>]+title=[""']([^""']+)[""'][^>]+href=[""']?(/[^\s""'>]+)[""']?[^>]*>[\s\S]{0,900}?/media/(\d+)/([^""'\s>]+?\.(?:jpg|jpeg|png|webp))",
                    RegexOptions.IgnoreCase);

                foreach (Match m in rx.Matches(html))
                {
                    if (items.Count >= 60) break;
                    string rawTitle = CleanTitle(m.Groups[1].Value);
                    string slug = m.Groups[2].Value.Trim();
                    string id = m.Groups[3].Value;
                    string file = m.Groups[4].Value;
                    if (file.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                        file = file.Substring(0, file.Length - 5);

                    string res = ExtractResolution(file);
                    string stem = Regex.Replace(file, @"\.\d+x\d+\.(jpg|jpeg|png)$", "", RegexOptions.IgnoreCase);
                    stem = Regex.Replace(stem, @"\.(jpg|jpeg|png)$", "", RegexOptions.IgnoreCase);

                    items.Add(new RemoteWallpaperItem
                    {
                        Id = "mb_" + id,
                        Title = rawTitle,
                        Source = "MotionBGs",
                        Category = string.IsNullOrEmpty(query) ? Capitalize(category) : "Search",
                        Resolution = string.IsNullOrEmpty(res) ? "HD" : res,
                        ThumbUrl = "https://motionbgs.com/media/" + id + "/" + file,
                        PreviewVideoUrl = "https://motionbgs.com/media/" + id + "/" + stem + ".960x540.mp4",
                        DownloadUrl = "https://motionbgs.com/dl/hd/" + id + "/",
                        DetailUrl = "https://motionbgs.com" + slug
                    });
                }
            }
            catch { }
            return items;
        }

        private static async Task<List<RemoteWallpaperItem>> FetchDesktopHutSafeAsync(string category, string query, int page = 1)
        {
            var items = new List<RemoteWallpaperItem>();
            try
            {
                int p = Math.Max(1, page);
                string qTerm = !string.IsNullOrEmpty(query)
                    ? query
                    : (category != "trending" && category != "all" && category != "featured" ? category : "");

                string url = string.IsNullOrEmpty(qTerm)
                    ? (p > 1 ? "https://www.desktophut.com/?page=" + p : "https://www.desktophut.com/")
                    : ("https://www.desktophut.com/search/" + Uri.EscapeDataString(qTerm) + (p > 1 ? "?page=" + p : ""));

                string html = await FetchHtmlAsync(url, 8000);
                var blocks = Regex.Matches(
                    html,
                    @"<a\b[^>]+href=[""'](/[^""']+)[""'][^>]*>(?:(?!<a\b)[\s\S])*?<h3[^>]*class=[""'][^""']*card-title[^""']*[""'][^>]*>([\s\S]*?)</h3>",
                    RegexOptions.IgnoreCase);

                foreach (Match b in blocks)
                {
                    if (items.Count >= 60) break;
                    string chunk = b.Value;
                    string href = b.Groups[1].Value;
                    string title = CleanTitle(StripTags(b.Groups[2].Value));
                    if (string.IsNullOrWhiteSpace(title)) continue;

                    var imgM = Regex.Match(chunk, @"(?:data-src|src)=[""'](https?://www\.desktophut\.com/images/[^""']+)[""']", RegexOptions.IgnoreCase);
                    if (!imgM.Success)
                        imgM = Regex.Match(chunk, @"(?:data-src|src)=[""'](/images/[^""']+)[""']", RegexOptions.IgnoreCase);
                    if (!imgM.Success) continue;

                    string thumb = imgM.Groups[1].Value;
                    if (thumb.StartsWith("/")) thumb = "https://www.desktophut.com" + thumb;

                    var pvM = Regex.Match(chunk, @"https?://media\.desktophut\.com/previews/[^""'\s>]+\.mp4", RegexOptions.IgnoreCase);
                    var resM = Regex.Match(chunk, @"badge-res[^>]*>([^<]+)<", RegexOptions.IgnoreCase);
                    string res = resM.Success ? resM.Groups[1].Value.Trim() : "1920x1080";

                    items.Add(new RemoteWallpaperItem
                    {
                        Id = "dh_" + Math.Abs(href.GetHashCode()),
                        Title = title,
                        Source = "DesktopHut",
                        Category = !string.IsNullOrEmpty(query) ? "Search" : (string.IsNullOrEmpty(qTerm) ? "Trending" : Capitalize(qTerm)),
                        Resolution = res,
                        ThumbUrl = thumb,
                        PreviewVideoUrl = pvM.Success ? pvM.Value : "",
                        DownloadUrl = "",
                        DetailUrl = "https://www.desktophut.com" + href
                    });
                }
            }
            catch { }
            return items;
        }

        private static async Task<List<RemoteWallpaperItem>> FetchMoeWallsSafeAsync(string category, string query, int page = 1)
        {
            var items = new List<RemoteWallpaperItem>();
            try
            {
                int p = Math.Max(1, page);
                string url;
                if (!string.IsNullOrEmpty(query))
                {
                    url = p > 1
                        ? "https://moewalls.com/page/" + p + "/?s=" + Uri.EscapeDataString(query)
                        : "https://moewalls.com/?s=" + Uri.EscapeDataString(query);
                }
                else if (category == "anime" || category == "nature" || category == "abstract" || category == "cyberpunk" || category == "gaming" || category == "space")
                {
                    string catSlug = Uri.EscapeDataString(category);
                    url = p > 1
                        ? "https://moewalls.com/category/" + catSlug + "/page/" + p + "/"
                        : "https://moewalls.com/category/" + catSlug + "/";
                }
                else
                {
                    url = p > 1 ? "https://moewalls.com/page/" + p + "/" : "https://moewalls.com/";
                }

                string html = await FetchHtmlAsync(url, 8000);
                var articles = Regex.Matches(html, @"<article[^>]*class=[""']([^""']+)[""'][^>]*>[\s\S]*?</article>", RegexOptions.IgnoreCase);

                foreach (Match art in articles)
                {
                    if (items.Count >= 60) break;
                    string cls = art.Groups[1].Value;
                    string chunk = art.Value;

                    var linkM = Regex.Match(chunk, @"<a[^>]+title=[""']([^""']+)[""'][^>]+href=[""'](https://moewalls\.com/[^""']+)[""']", RegexOptions.IgnoreCase);
                    if (!linkM.Success) continue;

                    var imgM = Regex.Match(chunk, @"src=[""'](https://moewalls\.com/wp-content/uploads/[^""']+)[""']", RegexOptions.IgnoreCase);
                    if (!imgM.Success) continue;

                    string thumb = imgM.Groups[1].Value;
                    string hiThumb = thumb.Replace("-364x205.", "-728x410.");
                    var resM = Regex.Match(cls, @"resolutions-(\d+x\d+)", RegexOptions.IgnoreCase);
                    var catM = Regex.Match(cls, @"category-([a-z0-9-]+)", RegexOptions.IgnoreCase);

                    items.Add(new RemoteWallpaperItem
                    {
                        Id = "mw_" + Math.Abs(linkM.Groups[2].Value.GetHashCode()),
                        Title = CleanTitle(linkM.Groups[1].Value),
                        Source = "MoeWalls",
                        Category = catM.Success ? Capitalize(catM.Groups[1].Value.Replace('-', ' ')) : "Anime",
                        Resolution = resM.Success ? resM.Groups[1].Value : "1920x1080",
                        ThumbUrl = hiThumb,
                        PreviewVideoUrl = "",
                        DownloadUrl = "",
                        DetailUrl = linkM.Groups[2].Value
                    });
                }
            }
            catch { }
            return items;
        }

        private static async Task<string> FetchHtmlAsync(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = UserAgent;
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (var resp = (HttpWebResponse)await req.GetResponseAsync())
            using (var stream = resp.GetResponseStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                return await reader.ReadToEndAsync();
            }
        }

        private static string ExtractResolution(string text)
        {
            var m = Regex.Match(text ?? "", @"(\d{3,4}x\d{3,4})");
            return m.Success ? m.Groups[1].Value : "";
        }

        private static string StripTags(string html)
        {
            return Regex.Replace(html ?? "", "<[^>]+>", " ").Trim();
        }

        private static string CleanTitle(string raw)
        {
            string s = WebUtility.HtmlDecode(raw ?? "").Trim();
            s = Regex.Replace(s, @"\s+live\s+wallpaper\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        private static string Capitalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Featured";
            if (s.Length == 1) return s.ToUpperInvariant();
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
