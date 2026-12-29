using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SsmsExtPoc.Completion
{
    [DataContract]
    internal sealed class Snippet
    {
        public const string CursorMarker = "$CURSOR$";
        public const string SelectedMarker = "$SELECTED$";

        [DataMember(Name = "shortcut", Order = 1)]
        public string Shortcut { get; set; }

        [DataMember(Name = "description", Order = 2)]
        public string Description { get; set; }

        [DataMember(Name = "body", Order = 3)]
        public string Body { get; set; }

        public bool WrapsSelection => Body.IndexOf(SelectedMarker, StringComparison.Ordinal) >= 0;
    }

    /// <summary>
    /// 使用者自訂片段，存在 %AppData%\SsmsExtPoc\snippets.json；檔案不存在時寫入預設內容。
    /// 每次取用時比對檔案時間，存檔後下次使用就生效；格式錯誤時沿用上一版。
    /// </summary>
    internal static class Snippets
    {
        public const string Kind = "Snippet";

        public static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SsmsExtPoc", "snippets.json");

        private const string DefaultJson =
@"[
  {
    ""shortcut"": ""ssf"",
    ""description"": ""SELECT * FROM"",
    ""body"": ""SELECT * FROM $CURSOR$""
  },
  {
    ""shortcut"": ""st100"",
    ""description"": ""SELECT TOP (100) * FROM"",
    ""body"": ""SELECT TOP (100) * FROM $CURSOR$""
  },
  {
    ""shortcut"": ""scf"",
    ""description"": ""SELECT COUNT(*) FROM"",
    ""body"": ""SELECT COUNT(*) FROM $CURSOR$""
  },
  {
    ""shortcut"": ""bt"",
    ""description"": ""交易（可包住選取文字）"",
    ""body"": ""BEGIN TRAN;\n\n$SELECTED$$CURSOR$\n\n-- ROLLBACK;\n-- COMMIT;""
  }
]
";

        private static readonly object Gate = new object();
        private static IReadOnlyList<Snippet> _all = new List<Snippet>();
        private static DateTime _loadedStamp = DateTime.MinValue;

        public static IReadOnlyList<Snippet> All
        {
            get
            {
                lock (Gate)
                {
                    try
                    {
                        if (!File.Exists(FilePath))
                            WriteDefault();
                        var stamp = File.GetLastWriteTimeUtc(FilePath);
                        if (stamp != _loadedStamp)
                        {
                            _loadedStamp = stamp;
                            Load();
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Post("Snippets: cannot read " + FilePath + ": " + ex.Message);
                    }
                    return _all;
                }
            }
        }

        public static Snippet Find(string shortcut)
            => All.FirstOrDefault(s => string.Equals(s.Shortcut, shortcut, StringComparison.OrdinalIgnoreCase));

        /// <summary>確保檔案存在（供「編輯程式碼片段」開啟）。</summary>
        public static string EnsureFile()
        {
            lock (Gate)
            {
                if (!File.Exists(FilePath))
                    WriteDefault();
            }
            return FilePath;
        }

        private static void WriteDefault()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, DefaultJson.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
        }

        private static void Load()
        {
            Snippet[] parsed;
            try
            {
                var bytes = File.ReadAllBytes(FilePath);
                using (var stream = new MemoryStream(bytes))
                    parsed = (Snippet[])new DataContractJsonSerializer(typeof(Snippet[])).ReadObject(stream);
            }
            catch (Exception ex)
            {
                Log.Post("Snippets: " + FilePath + " has invalid JSON, keeping previous snippets. " + ex.Message);
                return;
            }

            var list = new List<Snippet>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in parsed ?? new Snippet[0])
            {
                if (s == null || string.IsNullOrWhiteSpace(s.Shortcut) || s.Body == null)
                {
                    Log.Post("Snippets: skipped an entry without shortcut or body.");
                    continue;
                }
                s.Shortcut = s.Shortcut.Trim();
                if (!s.Shortcut.All(SqlText.IsIdentifierChar))
                {
                    Log.Post($"Snippets: skipped \"{s.Shortcut}\" (shortcut may only contain letters, digits and _).");
                    continue;
                }
                if (!seen.Add(s.Shortcut))
                {
                    Log.Post($"Snippets: duplicate shortcut \"{s.Shortcut}\", using the first one.");
                    continue;
                }
                s.Body = s.Body.Replace("\r\n", "\n").Replace("\n", "\r\n");
                list.Add(s);
            }
            _all = list;
            Log.Post($"Snippets loaded: {list.Count} from {FilePath}.");
        }

        /// <summary>展開片段：每行補上起始行的縮排，代入選取文字，回傳文字與游標位置（相對於開頭的字元數）。</summary>
        public static string Expand(Snippet snippet, string indent, string selected, out int caret)
        {
            var lines = snippet.Body.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string body = string.Join("\r\n", lines.Select((l, i) => i == 0 || l.Length == 0 ? l : indent + l));
            int at = body.IndexOf(Snippet.CursorMarker, StringComparison.Ordinal);
            if (at >= 0)
            {
                body = body.Remove(at, Snippet.CursorMarker.Length);
                int before = CountOccurrences(body.Substring(0, at), Snippet.SelectedMarker);
                caret = at + before * ((selected ?? string.Empty).Length - Snippet.SelectedMarker.Length);
            }
            else
            {
                caret = -1;
            }
            body = body.Replace(Snippet.SelectedMarker, selected ?? string.Empty);
            if (caret < 0)
                caret = body.Length;
            return body;
        }

        private static int CountOccurrences(string text, string value)
        {
            int count = 0;
            for (int i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
                count++;
            return count;
        }
    }
}
