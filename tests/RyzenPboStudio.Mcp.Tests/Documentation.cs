using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Client;
using RyzenPboStudio.Mcp;

/// <summary>Checks the Markdown conventions used by the release package against the server's tools/list.</summary>
internal static class Documentation
{
    private static readonly Regex Fence = new(@"(?ms)^ *```(\w*)\n(.*?)^ *``` *$");

    public static int Check(string root, IEnumerable<McpClientTool> tools)
    {
        try
        {
            root = Path.GetFullPath(root);
            var server = tools.ToDictionary(t => t.Name);
            var pages = new Dictionary<string, string>();
            string Read(string file)
            {
                string path = Path.Combine(root, file);
                if (!File.Exists(path)) throw new InvalidDataException($"Missing {file}");
                string text = File.ReadAllText(path).ReplaceLineEndings("\n");
                if (text.Split("```").Length % 2 == 0) throw new InvalidDataException($"{file}: unclosed code block");
                pages[file] = Fence.Replace(text, "");
                return text;
            }

            void Pair(string en, string zh)
            {
                string original = Read(en), translation = Read(zh);
                Same(zh, "headings and tables", Layout(pages[en]), Layout(pages[zh]));
                Same(zh, "numbers", Numbers(pages[en]), Numbers(pages[zh]));
                Same(zh, "code examples", Examples(en, original), Examples(zh, translation));
            }

            Pair("README.md", "README.zh-CN.md");
            string docs = Path.Combine(root, "docs");
            const string zh = "zh-CN/";
            var files = Directory.GetFiles(docs, "*.md", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(docs, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();
            var english = files.Where(f => !f.StartsWith(zh, StringComparison.Ordinal)).ToArray();
            Same("docs/zh-CN", "translated files", english, files.Except(english).Select(f => f[zh.Length..]));
            foreach (string file in english) Pair("docs/" + file, "docs/zh-CN/" + file);

            string UiNames(string name)
            {
                string file = $"skills/{name}/SKILL.md";
                string skill = Read(file);
                var section = Regex.Match(skill, @"(?ms)^## Language and UI names\n(.+?)(?=^## |\z)");
                if (!skill.StartsWith($"---\nname: {name}\n") || !section.Success)
                    throw new InvalidDataException($"{file}: check the skill name and Language and UI names section");
                return section.Value;
            }
            if (UiNames("ryzen-pbo-tuning") != UiNames("ryzen-memory-tuning"))
                throw new InvalidDataException("The two skills must have identical Language and UI names sections.");

            const string notes = ".github/release-notes.md";
            Read(notes);
            string[] release = pages[notes].Split('\n');
            string tag = "v" + StudioClient.ClientVersion;
            if (!release.Contains("## Highlights") || !release.Contains("## What's Changed") ||
                !release.Any(line => line.Contains("Full Changelog") && line.EndsWith($"...{tag})")))
                throw new InvalidDataException($"{notes}: expected Highlights, What's Changed and a Full Changelog link ending in {tag}");
            string minimum = Regex.Match(pages["README.md"], @"\*\*\d+\.\d+\.\d+ or later\*\*").Value;
            if (minimum == "" || !pages[notes].Contains(minimum))
                throw new InvalidDataException($"{notes}: minimum AMD Ryzen PBO Studio version must match README.md");

            CheckLinks(root, pages);
            var groups = ToolGroups("README.md", pages["README.md"]);
            foreach (string file in new[] { "README.zh-CN.md", "docs/tool-reference.md", "docs/zh-CN/tool-reference.md" })
                Same(file, "tool groups in README.md", groups, ToolGroups(file, pages[file]));
            foreach (string file in new[] { "docs/tool-reference.md", "docs/zh-CN/tool-reference.md" })
                CheckReference(file, pages[file], groups, server);

            Console.WriteLine($"Documentation OK: {pages.Count} files, {server.Count} tools, {tag}.");
            return 0;
        }
        catch (InvalidDataException e)
        {
            Console.Error.WriteLine($"FAIL documentation: {e.Message}");
            return 1;
        }
    }

    private static void Same(string file, string what, IEnumerable<string> expected, IEnumerable<string> actual)
    {
        var a = expected.ToArray();
        var b = actual.ToArray();
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            if (a.ElementAtOrDefault(i) != b.ElementAtOrDefault(i))
                throw new InvalidDataException($"{file}: {what}, item {i + 1}: expected '{a.ElementAtOrDefault(i) ?? "(end)"}', got '{b.ElementAtOrDefault(i) ?? "(end)"}'");
    }

    private static IEnumerable<string> Layout(string text) =>
        Regex.Matches(text, @"(?m)^#+ |^\|.*$").Select(m => m.Value[0] == '|' ? $"row with {m.Value.Count(c => c == '|') - 1} cells" : m.Value);

    private static IEnumerable<string> Numbers(string text)
    {
        string prose = Regex.Replace(text, @"\]\([^)]+\)", "]");
        prose = Regex.Replace(prose, @"(?i)\bzero\b", "0");
        return Regex.Matches(prose, @"[-+]?[0-9]+(?:\.[0-9]+)*").Select(m => m.Value);
    }

    private static IEnumerable<string> Examples(string file, string text)
    {
        foreach (Match block in Fence.Matches(text))
        {
            string language = block.Groups[1].Value;
            string code = block.Groups[2].Value.Trim().Replace("用户名", "YOUR_NAME");
            if (language == "json")
            {
                try { using var json = JsonDocument.Parse(code); }
                catch (JsonException e) { throw new InvalidDataException($"{file}: invalid JSON example: {e.Message}"); }
            }
            yield return language;
            if (language is "json" or "powershell")
                foreach (string line in code.Split('\n')) yield return line;
        }
    }

    private static void CheckLinks(string root, Dictionary<string, string> pages)
    {
        static string Slug(string title) => Regex.Replace(title.ToLowerInvariant(), @"[^\w -]", "").Replace(' ', '-');
        var headings = pages.ToDictionary(p => p.Key, p => Regex.Matches(p.Value, @"(?m)^#+ (.+)$")
            .Select(m => Slug(m.Groups[1].Value)).ToHashSet());
        foreach (var (file, text) in pages)
        foreach (Match link in Regex.Matches(text, @"\]\(([^)]+)\)"))
        {
            string href = link.Groups[1].Value;
            if (Uri.TryCreate(href, UriKind.Absolute, out _)) continue;
            string[] parts = Uri.UnescapeDataString(href).Split('#', 2);
            string path = parts[0] == "" ? file : Path.GetRelativePath(root,
                Path.Combine(root, Path.GetDirectoryName(file)!, parts[0])).Replace('\\', '/');
            bool exists = pages.ContainsKey(path) || (path is "LICENSE" or "THIRD-PARTY-NOTICES.txt" && File.Exists(Path.Combine(root, path)));
            if (!exists || parts.Length == 2 && (!headings.TryGetValue(path, out var ids) || !ids.Contains(parts[1])))
                throw new InvalidDataException($"{file}: broken link {href}");
        }
    }

    private static string[] ToolGroups(string file, string text)
    {
        var groups = new List<string>();
        foreach (Match group in Regex.Matches(text, @"(?m)^- \*\*.+\*\* *[(（](\d+) (?:tools?|个工具)[)）]\n((?:  - .+\n)+)"))
        {
            var names = Regex.Matches(group.Groups[2].Value, @"`(\w+)`").Select(m => m.Groups[1].Value).ToArray();
            if (names.Length.ToString() != group.Groups[1].Value)
                throw new InvalidDataException($"{file}: wrong tool count for {group.Value.Split('\n')[0]}");
            groups.Add(string.Join(", ", names));
        }
        return groups.ToArray();
    }

    private static void CheckReference(string file, string text, string[] groups, Dictionary<string, McpClientTool> tools)
    {
        bool zh = file.Contains("/zh-CN/");
        var sections = Regex.Matches(text, @"(?ms)^### `(\w+)`\n(.*?)(?=^##+ |\z)");
        var names = sections.Select(m => m.Groups[1].Value).ToArray();
        var remaining = tools.Keys.ToHashSet();
        foreach (string name in names)
            if (!remaining.Remove(name)) throw new InvalidDataException($"{file}: unknown or duplicate tool in tools/list comparison: {name}");
        if (remaining.Count > 0) throw new InvalidDataException($"{file}: missing tools from tools/list: {string.Join(", ", remaining)}");
        Same(file, "tool order", groups.SelectMany(g => g.Split(", ")), names);
        foreach (Match section in sections)
        {
            string name = section.Groups[1].Value, body = section.Groups[2].Value;
            var hints = tools[name].ProtocolTool.Annotations;
            if (body.Contains(zh ? "**只读**" : "**Read-only**") != (hints?.ReadOnlyHint == true) ||
                body.Contains(zh ? "**可能影响系统**" : "**Can affect the system**") != (hints?.DestructiveHint == true))
                throw new InvalidDataException($"{file}: {name} has the wrong read-only or destructive label");
            var lines = body.Split('\n').Where(l => l.TrimStart().StartsWith("- `"))
                .Select(l => l.Split([':', '：'], 2)[0].Replace("（", " (").Replace("，可选", ", optional").Replace('）', ')'));
            Same(file, $"{name} parameters", Parameters(tools[name].JsonSchema), lines);
        }
    }

    private static IEnumerable<string> Parameters(JsonElement schema, string indent = "")
    {
        var required = schema.TryGetProperty("required", out var names)
            ? names.EnumerateArray().Select(n => n.GetString()).ToHashSet() : [];
        foreach (var field in schema.GetProperty("properties").EnumerateObject())
        {
            bool array = field.Value.TryGetProperty("items", out var item);
            var value = array ? item : field.Value;
            var type = value.GetProperty("type");
            if (type.ValueKind == JsonValueKind.Array) type = type.EnumerateArray().Single(t => t.GetString() != "null");
            string optional = required.Contains(field.Name) ? "" : ", optional";
            yield return $"{indent}- `{field.Name}` ({type.GetString()}{(array ? "[]" : "")}{optional})";
            if (type.GetString() == "object")
                foreach (string child in Parameters(value, indent + "  ")) yield return child;
        }
    }
}
