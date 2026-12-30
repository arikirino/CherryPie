using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CherryPie.Helpers
{
    public enum CommandSuggestKind
    {
        Command,
        Emote,
        Option,
        Placeholder,
    }

    public sealed record CommandSuggestion(
        CommandSuggestKind Kind,
        string Label,
        string Detail,
        string Insert,
        uint Icon = 0
    );

    public sealed record CommandCompletionResult(int Start, IReadOnlyList<CommandSuggestion> Items)
    {
        public static readonly CommandCompletionResult Empty = new(0, Array.Empty<CommandSuggestion>());
    }

    /// <summary>
    /// Lazy-loaded slash-command, plugin-command, subcommand, and placeholder autocomplete
    /// inspired by Murmur's Completer / CommandHelp / KnownCommands architecture.
    /// </summary>
    internal sealed partial class CommandCompleter
    {
        private const int MaxSuggestions = 40;
        private const int MaxFixedWords = 5;
        private static readonly TimeSpan CacheFresh = TimeSpan.FromSeconds(30);

        private sealed record CommandEntry(string Name, string Detail, bool IsEmote, uint Icon = 0);
        private sealed record HelpWord(string Insert, string Label, string Detail);
        private sealed record HelpUsage(IReadOnlyList<Func<IReadOnlyList<HelpWord>>> Steps, IReadOnlySet<int>? Fills = null)
        {
            public HelpUsage(HelpWord only) : this(new Func<IReadOnlyList<HelpWord>>[] { () => new[] { only } }) { }
            public bool IsNameStep(int step) => Fills?.Contains(step) == true;
        }

        private static readonly (string Token, string Detail)[] Placeholders =
        {
            ("<t>", "Current target"),
            ("<me>", "Your name"),
            ("<tt>", "Target of target"),
            ("<mo>", "Under the mouse"),
            ("<f>", "Focus target"),
            ("<lt>", "Last target"),
            ("<le>", "Last enemy"),
            ("<r>", "Last tell sender"),
            ("<b>", "Companion"),
            ("<hp>", "Your HP"),
            ("<hpp>", "Your HP %"),
            ("<mp>", "Your MP"),
            ("<thpp>", "Target HP %"),
            ("<pos>", "Your position"),
            ("<flag>", "Map flag"),
            ("<job>", "Your job"),
            ("<class>", "Your job"),
            ("<se.1>", "Sound effect 1-16"),
            ("<1>", "Party member 1-8"),
            ("<2>", "Party member 2"),
            ("<3>", "Party member 3"),
        };

        private static readonly (string[] Commands, (string Line, string Detail)[] Lines)[] KnownPluginCommands =
        {
            (
                new[] { "/glamour" },
                new[]
                {
                    ("apply {design} | <me>", "On you"),
                    ("apply {design} | <t>", "On your target"),
                    ("revert <me>", "Back to your own look"),
                    ("revert <t>", "Target back to own look"),
                    ("reapply <me>", "Reapply current look"),
                    ("reapply <t>", "Reapply target look"),
                    ("reapplyautomation <me>", "Run automation again"),
                    ("reverttoautomation <me>", "Revert to automation"),
                    ("copy <me>", "Copy your look"),
                    ("copy <t>", "Copy target's look"),
                    ("save ", "Save look as design"),
                    ("update {design} | <me>", "Overwrite design"),
                    ("clearsettings <me>", "Clear temp settings"),
                    ("clearsettings all", "Clear all temp settings"),
                }
            ),
            (
                new[] { "/glamourer" },
                new[]
                {
                    ("qdb", "Toggle quick design bar"),
                    ("equip", "Toggle small equipment bar"),
                    ("lock", "Lock/unlock window"),
                    ("automation", "Toggle all automation"),
                    ("automation on", "Turn automation on"),
                    ("automation off", "Turn automation off"),
                }
            ),
            (
                new[] { "/penumbra" },
                new[]
                {
                    ("redraw", "Redraw everyone"),
                    ("redraw <me>", "Redraw yourself"),
                    ("redraw <t>", "Redraw your target"),
                    ("collection individual | {collection} | <me>", "Assign collection to you"),
                    ("collection individual | {collection} | <t>", "Assign collection to target"),
                    ("collection base | {collection}", "Set base collection"),
                    ("collection ui | {collection}", "Set UI collection"),
                    ("mod enable {collection} | {mod}", "Enable a mod"),
                    ("mod disable {collection} | {mod}", "Disable a mod"),
                    ("mod toggle {collection} | {mod}", "Toggle a mod"),
                    ("mod inherit {collection} | {mod}", "Inherit mod setting"),
                    ("clearsettings", "Clear temp settings"),
                    ("clearsettings all", "Clear all temp settings"),
                    ("enable", "Enable all mods"),
                    ("disable", "Disable all mods"),
                    ("toggle", "Toggle all mods"),
                    ("reload", "Reload mods"),
                    ("window", "Toggle window"),
                }
            ),
            (
                new[] { "/customize" },
                new[]
                {
                    ("profile enable <me>,{profile}", "Enable profile on self"),
                    ("profile disable <me>", "Disable active profile"),
                    ("profile disable <me>,{profile}", "Disable profile on self"),
                    ("profile toggle <me>,{profile}", "Toggle profile on self"),
                    ("profile enable <t>,{profile}", "Enable profile on target"),
                    ("profile disable <t>,{profile}", "Disable profile on target"),
                    ("profile toggle <t>,{profile}", "Toggle profile on target"),
                }
            ),
            (
                new[] { "/honorific" },
                new[]
                {
                    ("title enable ", "Turn a title on"),
                    ("title disable ", "Turn a title off"),
                    ("title toggle ", "Toggle a title"),
                    ("random", "Pick a random title"),
                    ("force set ", "Wear a custom title"),
                    ("force clear", "Clear forced title"),
                    ("identity set ", "Use another character's titles"),
                    ("identity reset", "Use your own titles"),
                }
            ),
            (
                new[] { "/heels" },
                new[]
                {
                    ("temp", "Toggle temp offset window"),
                    ("temp set ", "Set temp offset"),
                    ("temp add ", "Add to temp offset"),
                    ("temp reset", "Reset temp offset"),
                    ("livepose", "Toggle live posing"),
                    ("livepose speed ", "Animation speed %"),
                    ("livepose speed togglefreeze", "Freeze/unfreeze animation"),
                    ("livepose load body ", "Load body pose"),
                    ("livepose load expression ", "Load face pose"),
                    ("livepose reset all", "Reset whole pose"),
                    ("emotesync", "Sync emotes"),
                    ("enable", "Enable Simple Heels"),
                    ("disable", "Disable Simple Heels"),
                    ("toggle", "Toggle Simple Heels"),
                }
            ),
            (
                new[] { "/moodle" },
                (
                    from act in new[] { "apply", "remove", "toggle" }
                    from who in new[] { "self", "target" }
                    from what in new[] { "moodle", "preset", "automation" }
                    select ($"{act} {who} {what} \"", "Then name and closing \"")
                ).ToArray()
            ),
        };

        private List<CommandEntry>? _gameCommands;
        private readonly Dictionary<string, (DateTime Read, IReadOnlyList<string> Names)> _ipcNameCache = new(StringComparer.OrdinalIgnoreCase);
        private (string Command, DateTime Read, IReadOnlyList<HelpUsage>? Usages) _lastHelp = ("", default, null);

        public static CommandCompleter Instance { get; } = new CommandCompleter();

        public CommandCompletionResult Find(string input)
        {
            if (string.IsNullOrEmpty(input))
                return CommandCompletionResult.Empty;

            // 1. Typing the slash command itself (no space yet)
            if (input.StartsWith('/') && !input.Contains(' '))
            {
                return FindCommands(input);
            }

            // 2. Typing a subcommand/argument for a known or documented slash command
            if (input.StartsWith('/'))
            {
                int firstSpace = input.IndexOf(' ');
                if (firstSpace > 1)
                {
                    string cmd = input[..firstSpace];
                    CommandCompletionResult sub = FindSubcommands(cmd, input, firstSpace + 1);
                    if (sub.Items.Count > 0)
                        return sub;
                }
            }

            // 3. Typing a placeholder like <t>, <me>, <mo>
            int wordStart = input.LastIndexOf(' ') + 1;
            string word = input[wordStart..];
            if (word.StartsWith('<'))
            {
                List<CommandSuggestion> hits = new List<CommandSuggestion>();
                for (int i = 0; i < Placeholders.Length; i++)
                {
                    if (Placeholders[i].Token.StartsWith(word, StringComparison.OrdinalIgnoreCase))
                    {
                        hits.Add(new CommandSuggestion(
                            CommandSuggestKind.Placeholder,
                            Placeholders[i].Token,
                            Placeholders[i].Detail,
                            Placeholders[i].Token
                        ));
                    }
                }
                if (hits.Count > 0)
                    return new CommandCompletionResult(wordStart, hits);
            }

            return CommandCompletionResult.Empty;
        }

        private CommandCompletionResult FindCommands(string query)
        {
            List<CommandEntry> all = GetAllCommands();
            List<CommandEntry> prefix = new List<CommandEntry>();
            List<CommandEntry> contains = new List<CommandEntry>();

            string inner = query.Length > 1 ? query[1..] : "";
            for (int i = 0; i < all.Count; i++)
            {
                CommandEntry c = all[i];
                if (c.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                {
                    prefix.Add(c);
                }
                else if (query.Length > 2 && c.Name.Contains(inner, StringComparison.OrdinalIgnoreCase))
                {
                    contains.Add(c);
                }
            }

            prefix.Sort((a, b) =>
            {
                int len = a.Name.Length.CompareTo(b.Name.Length);
                return len != 0 ? len : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            List<CommandSuggestion> items = new List<CommandSuggestion>(Math.Min(MaxSuggestions, prefix.Count + contains.Count));
            for (int i = 0; i < prefix.Count && items.Count < MaxSuggestions; i++)
            {
                CommandEntry c = prefix[i];
                items.Add(new CommandSuggestion(
                    c.IsEmote ? CommandSuggestKind.Emote : CommandSuggestKind.Command,
                    c.Name,
                    c.Detail,
                    c.Name + " ",
                    c.Icon
                ));
            }
            for (int i = 0; i < contains.Count && items.Count < MaxSuggestions; i++)
            {
                CommandEntry c = contains[i];
                items.Add(new CommandSuggestion(
                    c.IsEmote ? CommandSuggestKind.Emote : CommandSuggestKind.Command,
                    c.Name,
                    c.Detail,
                    c.Name + " ",
                    c.Icon
                ));
            }

            return new CommandCompletionResult(0, items);
        }

        private List<CommandEntry> GetAllCommands()
        {
            _gameCommands ??= BuildGameCommands();

            // Merge live plugin commands (cheap: usually ~50-200 entries)
            Dictionary<string, CommandEntry> seen = new Dictionary<string, CommandEntry>(_gameCommands.Count + 128, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _gameCommands.Count; i++)
            {
                seen[_gameCommands[i].Name] = _gameCommands[i];
            }

            foreach (var kv in Plugin.CommandManager.Commands)
            {
                if (!kv.Key.StartsWith('/')) continue;
                if (!seen.ContainsKey(kv.Key))
                {
                    string help = kv.Value.HelpMessage ?? "";
                    int nl = help.IndexOf('\n');
                    string firstLine = nl >= 0 ? help[..nl].Trim() : help.Trim();
                    seen[kv.Key] = new CommandEntry(kv.Key, firstLine, false);
                }
            }

            return seen.Values.ToList();
        }

        private static List<CommandEntry> BuildGameCommands()
        {
            Dictionary<string, (string Name, uint Icon)> emotesByCmd = new Dictionary<string, (string, uint)>(StringComparer.OrdinalIgnoreCase);
            var emoteSheet = Plugin.DataManager.GetExcelSheet<Emote>();
            if (emoteSheet != null)
            {
                foreach (Emote e in emoteSheet)
                {
                    if (e.Icon == 0 || e.TextCommand.RowId == 0 || !e.TextCommand.IsValid) continue;
                    string cmd = e.TextCommand.Value.Command.ExtractText();
                    string name = e.Name.ExtractText();
                    if (cmd.StartsWith('/') && name.Length > 0 && !emotesByCmd.ContainsKey(cmd))
                    {
                        emotesByCmd[cmd] = (name, e.Icon);
                    }
                }
            }

            Dictionary<string, CommandEntry> list = new Dictionary<string, CommandEntry>(StringComparer.OrdinalIgnoreCase);
            var cmdSheet = Plugin.DataManager.GetExcelSheet<TextCommand>();
            if (cmdSheet != null)
            {
                foreach (TextCommand c in cmdSheet)
                {
                    string main = c.Command.ExtractText();
                    bool hasEmote = emotesByCmd.TryGetValue(main, out var emote);
                    string[] variants = { main, c.ShortCommand.ExtractText(), c.Alias.ExtractText(), c.ShortAlias.ExtractText() };
                    for (int i = 0; i < variants.Length; i++)
                    {
                        string v = variants[i];
                        if (!v.StartsWith('/') || list.ContainsKey(v)) continue;
                        string detail = hasEmote ? emote.Name : (v == main ? "" : main);
                        list[v] = new CommandEntry(v, detail, hasEmote, hasEmote ? emote.Icon : 0u);
                    }
                }
            }

            return list.Values.ToList();
        }

        private CommandCompletionResult FindSubcommands(string command, string fullInput, int argStart)
        {
            IReadOnlyList<HelpUsage>? usages = GetHelpUsages(command);
            if (usages == null || usages.Count == 0)
                return CommandCompletionResult.Empty;

            List<(int At, int Rank, HelpWord Word)> found = new List<(int, int, HelpWord)>();
            for (int i = 0; i < usages.Count; i++)
            {
                FollowUsage(usages[i], 0, fullInput, argStart, found);
            }

            if (found.Count == 0)
                return CommandCompletionResult.Empty;

            int bestStart = found.Max(f => f.At);
            List<CommandSuggestion> items = found
                .Where(f => f.At == bestStart)
                .OrderBy(f => f.Rank)
                .Select(f => f.Word)
                .DistinctBy(w => w.Label, StringComparer.OrdinalIgnoreCase)
                .Take(MaxSuggestions)
                .Select(w => new CommandSuggestion(CommandSuggestKind.Option, w.Label, w.Detail, w.Insert))
                .ToList();

            return new CommandCompletionResult(bestStart, items);
        }

        private static void FollowUsage(HelpUsage usage, int step, string input, int at, List<(int At, int Rank, HelpWord Word)> output)
        {
            if (step >= usage.Steps.Count) return;

            string typed = input[at..];
            IReadOnlyList<HelpWord> words = usage.Steps[step]();
            bool isName = usage.IsNameStep(step);
            bool isLast = step == usage.Steps.Count - 1;

            int beforeCount = output.Count;
            for (int i = 0; i < words.Count; i++)
            {
                HelpWord w = words[i];
                bool more = w.Insert.Length > typed.Length || isName || isLast;
                if (more && w.Insert.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                {
                    output.Add((at, 0, w));
                }
            }

            if (typed.Length > 0 && isName)
            {
                for (int i = 0; i < words.Count; i++)
                {
                    HelpWord w = words[i];
                    if (!w.Insert.StartsWith(typed, StringComparison.OrdinalIgnoreCase) &&
                        w.Insert.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    {
                        output.Add((at, 1, w));
                    }
                }
            }

            if (output.Count > beforeCount) return;

            HelpWord? matched = null;
            for (int i = 0; i < words.Count; i++)
            {
                HelpWord w = words[i];
                if (typed.StartsWith(w.Insert, StringComparison.OrdinalIgnoreCase))
                {
                    if (matched == null || w.Insert.Length > matched.Insert.Length)
                    {
                        matched = w;
                    }
                }
            }

            if (matched != null)
            {
                FollowUsage(usage, step + 1, input, at + matched.Insert.Length, output);
            }
        }

        private IReadOnlyList<HelpUsage>? GetHelpUsages(string command)
        {
            if (_lastHelp.Command.Equals(command, StringComparison.OrdinalIgnoreCase) &&
                DateTime.Now - _lastHelp.Read < CacheFresh)
            {
                return _lastHelp.Usages;
            }

            List<HelpUsage> usages = new List<HelpUsage>();

            // 1. Parse live plugin command help messages
            var all = Plugin.CommandManager.Commands;
            KeyValuePair<string, Dalamud.Game.Command.IReadOnlyCommandInfo>? entry = null;
            foreach (var kv in all)
            {
                if (kv.Key.Equals(command, StringComparison.OrdinalIgnoreCase))
                {
                    entry = kv;
                    break;
                }
            }

            List<string> aliasKeys = new List<string> { command };
            if (entry.HasValue)
            {
                string own = entry.Value.Value.HelpMessage ?? "";
                List<KeyValuePair<string, Dalamud.Game.Command.IReadOnlyCommandInfo>> same = new();
                foreach (var kv in all)
                {
                    if (kv.Key.Equals(entry.Value.Key, StringComparison.OrdinalIgnoreCase) ||
                        (kv.Value.Handler.Equals(entry.Value.Value.Handler) &&
                         (own.Trim().Length == 0 || own == kv.Value.HelpMessage || own.Contains(kv.Key + " ") || own.EndsWith(kv.Key))))
                    {
                        same.Add(kv);
                    }
                }

                aliasKeys = same.Select(s => s.Key).ToList();
                foreach (var s in same)
                {
                    ParseHelpMessage(s.Value.HelpMessage ?? "", aliasKeys, usages);
                }
            }

            // 2. Append curated KnownPluginCommands (Glamourer, Penumbra, Customize+, Heels, Honorific, Moodles)
            foreach (var group in KnownPluginCommands)
            {
                if (group.Commands.Any(c => aliasKeys.Contains(c, StringComparer.OrdinalIgnoreCase)))
                {
                    foreach (var line in group.Lines)
                    {
                        usages.Add(BuildKnownUsage(line.Line, line.Detail));
                    }
                }
            }

            _lastHelp = (command, DateTime.Now, usages.Count > 0 ? usages : null);
            return _lastHelp.Usages;
        }

        private HelpUsage BuildKnownUsage(string line, string detail)
        {
            List<Func<IReadOnlyList<HelpWord>>> steps = new();
            HashSet<int> fills = new();

            string[] pieces = line.Replace("{", "\0{").Replace("}", "}\0").Split('\0', StringSplitOptions.RemoveEmptyEntries);
            foreach (string piece in pieces)
            {
                if (piece[0] == '{' && piece[^1] == '}')
                {
                    string kind = piece[1..^1];
                    string labelKind = char.ToUpperInvariant(kind[0]) + kind[1..];
                    fills.Add(steps.Count);
                    steps.Add(() => GetPluginNames(kind).Select(n => new HelpWord(n, n, labelKind)).ToList());
                }
                else
                {
                    string trimmed = piece.Trim(' ', '|', ',', '"');
                    HelpWord word = new HelpWord(piece, trimmed.Length > 0 ? trimmed : piece.Trim(), detail);
                    steps.Add(() => new[] { word });
                }
            }

            return new HelpUsage(steps, fills);
        }

        private IReadOnlyList<string> GetPluginNames(string kind)
        {
            if (_ipcNameCache.TryGetValue(kind, out var cached) && DateTime.Now - cached.Read < CacheFresh)
            {
                return cached.Names;
            }

            IReadOnlyList<string> names = Array.Empty<string>();
            try
            {
                IEnumerable<string> raw = kind switch
                {
                    "design" => Plugin.PluginInterface.GetIpcSubscriber<Dictionary<Guid, string>>("Glamourer.GetDesignList.V2").InvokeFunc().Values,
                    "collection" => Plugin.PluginInterface.GetIpcSubscriber<Dictionary<Guid, string>>("Penumbra.GetCollections.V5").InvokeFunc().Values,
                    "mod" => Plugin.PluginInterface.GetIpcSubscriber<Dictionary<string, string>>("Penumbra.GetModList").InvokeFunc().Values,
                    "profile" => Plugin.PluginInterface
                        .GetIpcSubscriber<IList<(Guid, string Name, string, List<(string, ushort, byte, ushort)>, int, bool)>>("CustomizePlus.Profile.GetList")
                        .InvokeFunc()
                        .Select(p => p.Name),
                    _ => Array.Empty<string>(),
                };

                names = raw.Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch { }

            _ipcNameCache[kind] = (DateTime.Now, names);
            return names;
        }

        private static void ParseHelpMessage(string help, IReadOnlyCollection<string> names, List<HelpUsage> output)
        {
            if (string.IsNullOrWhiteSpace(help)) return;

            foreach (string raw in help.Replace("\\n", "\n").Split('\n'))
            {
                string line = QuotedRegex().Replace(raw.Trim(), "$1 - ").TrimStart('"', '\'', '`', '-', '•', ' ');
                int space = line.IndexOf(' ');
                if (space < 0 || !names.Contains(line[..space], StringComparer.OrdinalIgnoreCase))
                    continue;

                string rest = line[space..];
                Match split = ExplainsRegex().Match(rest);
                string detail = split.Success ? rest[(split.Index + split.Length)..].Trim() : "";
                string[] parts = (split.Success ? rest[..split.Index] : rest)
                    .Trim()
                    .TrimEnd('"', '\'', '`')
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries);

                List<string> fixedOnes = new List<string>();
                for (int i = 0; i < parts.Length; i++)
                {
                    if (IsValueToken(parts[i])) break;
                    fixedOnes.Add(parts[i]);
                }

                if (fixedOnes.Count == 0 || fixedOnes.Count > MaxFixedWords)
                    continue;

                string value = string.Join(' ', parts.Skip(fixedOnes.Count));
                foreach (string words in ExpandChoices(fixedOnes))
                {
                    string insert = words + (value.Length > 0 ? " " : "");
                    string label = $"{words} {value}".Trim();
                    output.Add(new HelpUsage(new HelpWord(insert, label, detail)));
                }
            }
        }

        private static bool IsValueToken(string part) =>
            part[0] is '<' or '[' or '(' or '"' or '\'' or '{' && !PlainChoiceRegex().IsMatch(part);

        private static IEnumerable<string> ExpandChoices(List<string> fixedOnes)
        {
            IEnumerable<string> acc = new[] { "" };
            foreach (string part in fixedOnes)
            {
                string[] choices = part.Trim('<', '>', '[', ']').Split('|', StringSplitOptions.RemoveEmptyEntries);
                List<string> filtered = choices
                    .Where(a => !choices.Any(b => b.Length > a.Length && b.StartsWith(a, StringComparison.OrdinalIgnoreCase) && a.Length == 1))
                    .ToList();
                if (filtered.Count == 0) filtered.Add(part);

                acc = acc.SelectMany(s => filtered.Select(n => s.Length == 0 ? n : s + " " + n)).ToList();
            }
            return acc;
        }

        [GeneratedRegex("^[\"'`](/[^\"'`]+)[\"'`]")]
        private static partial Regex QuotedRegex();

        [GeneratedRegex(@"\s*(→|->|=>)\s*|\s+[-–—:]\s+|:\s+")]
        private static partial Regex ExplainsRegex();

        [GeneratedRegex(@"^[<\[]([a-z]+|On|Off)(\|([a-z]+|On|Off))+[>\]]$")]
        private static partial Regex PlainChoiceRegex();
    }
}
