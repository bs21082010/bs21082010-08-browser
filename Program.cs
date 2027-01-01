using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

class MiniHTMLParser
{
    public readonly List<string> Out = new List<string>();
    string href = null;
    bool inStyle = false;
    bool inScript = false;

    static readonly HashSet<string> BlockTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { "p","div","section","article","header","footer","li","tr","h1","h2","h3","h4","h5","h6" };
    static readonly HashSet<string> BlockEndTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { "p","div","section","article","header","footer","ul","ol","table","h1","h2","h3","h4","h5","h6" };

    public void Feed(string html)
    {
        // Very small parser: iterate through tags and text.
        int i = 0;
        while (i < html.Length)
        {
            if (html[i] == '<')
            {
                int j = html.IndexOf('>', i + 1);
                if (j < 0) { HandleData(html.Substring(i)); break; }
                string tagContent = html.Substring(i + 1, j - i - 1).Trim();
                HandleTag(tagContent);
                i = j + 1;
            }
            else
            {
                int j = html.IndexOf('<', i);
                if (j < 0) j = html.Length;
                string data = html.Substring(i, j - i);
                HandleData(DecodeEntities(data));
                i = j;
            }
        }
    }

    void HandleTag(string tagContent)
    {
        if (tagContent.Length == 0) return;
        if (tagContent.StartsWith("!--"))
        {
            // comment - naive (may not handle all cases) but fine for demo
            return;
        }
        bool isEnd = tagContent.StartsWith("/");
        string inner = isEnd ? tagContent.Substring(1).Trim() : tagContent;
        // get tag name
        int sp = inner.IndexOfAny(new[] { ' ', '\t', '\n', '\r', '/' });
        string tag = (sp >= 0 ? inner.Substring(0, sp) : inner).ToLowerInvariant();
        bool selfClosing = inner.EndsWith("/") || tag == "br" || tag == "img" || tag == "meta" || tag == "link" || tag == "input" || tag == "hr";

        var attrs = ParseAttrs(inner);

        if (isEnd) HandleEndTag(tag);
        else
        {
            HandleStartTag(tag, attrs);
            // for self-closing non-void tags written as <br/> style no explicit end needed
            // but <br> is handled in start only
        }
    }

    static Dictionary<string, string> ParseAttrs(string inner)
    {
        var attrs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // remove tag name
        int sp = inner.IndexOfAny(new[] { ' ', '\t', '\n', '\r' });
        if (sp < 0) return attrs;
        string rest = inner.Substring(sp + 1);
        // match attr="value" or attr='value' or attr=value or attr
        var re = new Regex("(\\w[\\w:-]*)(?:\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s\"'=<>`]+)))?");
        foreach (Match m in re.Matches(rest))
        {
            string key = m.Groups[1].Value;
            string val = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Success ? m.Groups[4].Value : "";
            attrs[key] = val;
        }
        return attrs;
    }

    void HandleStartTag(string tag, Dictionary<string, string> attrs)
    {
        if (tag == "style") { inStyle = true; return; }
        if (tag == "script") { inScript = true; return; }
        if (tag == "br") { Out.Add("\n"); return; }
        if (BlockTags.Contains(tag)) Out.Add("\n");
        if (tag == "h1") Out.Add("# ");
        else if (tag == "h2") Out.Add("## ");
        else if (tag == "h3") Out.Add("### ");
        if (tag == "li") Out.Add("- ");
        if (tag == "a") { href = attrs.ContainsKey("href") ? attrs["href"] : null; }
        if (tag == "img")
        {
            string alt = attrs.ContainsKey("alt") ? attrs["alt"] : null;
            string src = attrs.ContainsKey("src") ? attrs["src"] : "";
            Out.Add($"[img:{(string.IsNullOrEmpty(alt) ? src : alt)}]");
        }
    }

    void HandleEndTag(string tag)
    {
        if (tag == "style") { inStyle = false; return; }
        if (tag == "script") { inScript = false; return; }
        if (BlockEndTags.Contains(tag)) Out.Add("\n");
        if (tag == "a" && href != null)
        {
            Out.Add($" ({href})");
            href = null;
        }
    }

    void HandleData(string data)
    {
        if (inStyle || inScript) return;
        // collapse whitespace
        string text = Regex.Replace(data, "\\s+", " ").Trim();
        if (text.Length > 0) Out.Add(text + " ");
    }

    static string DecodeEntities(string s)
    {
        return s.Replace("&nbsp;", " ").Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&#39;", "'");
    }
}

class Browser
{
    public static string Render(string htmlText, int width = 80)
    {
        var p = new MiniHTMLParser();
        p.Feed(htmlText);
        string raw = string.Join("", p.Out);
        var lines = raw.Split('\n');
        var outLines = new List<string>();
        bool blank = false;
        foreach (var rawLine in lines)
        {
            string l = rawLine.Trim();
            if (l.Length == 0)
            {
                if (!blank) outLines.Add("");
                blank = true;
            }
            else
            {
                foreach (var wrapped in Wrap(l, width)) outLines.Add(wrapped);
                blank = false;
            }
        }
        // trim leading/trailing blank lines
        string result = string.Join("\n", outLines).Trim();
        return result;
    }

    static IEnumerable<string> Wrap(string text, int width)
    {
        if (text.Length <= width) { yield return text; yield break; }
        var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var line = new StringBuilder();
        foreach (var w in words)
        {
            if (line.Length == 0) { line.Append(w); }
            else if (line.Length + 1 + w.Length <= width) { line.Append(' '); line.Append(w); }
            else { yield return line.ToString(); line.Clear(); line.Append(w); }
        }
        if (line.Length > 0) yield return line.ToString();
    }

    public static string Fetch(string url)
    {
        if (url.StartsWith("http://") || url.StartsWith("https://"))
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MiniBrowser/0.1");
            client.Timeout = TimeSpan.FromSeconds(10);
            var resp = client.GetAsync(url).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();
            return resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
        else
        {
            return File.ReadAllText(url);
        }
    }
}

class Program
{
    static void Main()
    {
        string sample = "<!doctype html><html><head><title>Demo</title><style>body{}</style></head>\n" +
        "    <body>\n" +
        "    <h1>Mini Browser</h1>\n" +
        "    <p>This is a <b>tiny</b> browser that parses HTML and renders text.</p>\n" +
        "    <ul><li><a href=\"https://example.com\">Example link</a></li>\n" +
        "    <li>Second item</li></ul>\n" +
        "    <h2>Section</h2>\n" +
        "    <p>It ignores scripts and styles. <img alt=\"logo\" src=\"logo.png\"></p>\n" +
        "    <script>console.log('ignored')</script>\n" +
        "    </body></html>";
        Console.WriteLine(Browser.Render(sample));
        Console.WriteLine();
        Console.WriteLine("--- live fetch: example.com ---");
        try
        {
            string page = Browser.Fetch("http://example.com");
            string rendered = Browser.Render(page);
            if (rendered.Length > 800) rendered = rendered.Substring(0, 800);
            Console.WriteLine(rendered);
            Console.WriteLine();
            Console.WriteLine("Browser demo OK.");
        }
        catch (Exception e)
        {
            Console.WriteLine("Live fetch skipped: " + e.Message);
            Console.WriteLine("Browser demo OK (local render).");
        }
    }
}
