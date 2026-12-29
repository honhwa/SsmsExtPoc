using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;
using SsmsExtPoc.Commands;
using SsmsExtPoc.Completion;

namespace SsmsExtPoc.Settings
{
    /// <summary>工具 > 選項 > SSMS Ext PoC > 一般；值存在 PocSettings，與選單勾選項同步。</summary>
    [Guid("6d0e3c51-2f7a-4b8e-9a63-1c4f0b8d2e71")]
    [ComVisible(true)]
    public sealed class GeneralOptionsPage : DialogPage
    {
        private const string CompletionCategory = "1. 補完";
        private const string EditingCategory = "2. 編輯";
        private const string SnippetCategory = "3. 程式碼片段";

        private int _delay = PocSettings.DefaultCompletionDelayMs;
        private float _fontSize = PocSettings.DefaultListFontSize;

        [Category(CompletionCategory), DisplayName("使用 PoC 補完"), Description("取代 SSMS 原生 IntelliSense；關閉時還原原生 IntelliSense。")]
        public bool CompletionEnabled { get; set; } = true;

        [Category(CompletionCategory), DisplayName("選擇資料表時自動加上別名"), Description("在 SELECT 的 FROM／JOIN 選擇資料表或檢視時加上別名。")]
        public bool AutoAlias { get; set; } = true;

        [Category(CompletionCategory), DisplayName("JOIN 條件建議"), Description("打完 ON 後依外鍵、命名規則、同名關聯欄位建議 JOIN 條件。")]
        public bool JoinSuggestions { get; set; } = true;

        [Category(CompletionCategory), DisplayName("* 按 Tab 展開欄位"), Description("游標在 * 後按 Tab 時展開成欄位清單。")]
        public bool StarExpansion { get; set; } = true;

        [Category(CompletionCategory), DisplayName("清單出現延遲（毫秒）"), Description("停止打字後多久顯示候選清單，範圍 0～1000。")]
        public int CompletionDelayMs
        {
            get => _delay;
            set => _delay = Math.Max(0, Math.Min(1000, value));
        }

        [Category(CompletionCategory), DisplayName("清單字型大小"), Description("候選清單與說明框的字型大小（點），範圍 8～16。")]
        public float ListFontSize
        {
            get => _fontSize;
            set => _fontSize = Math.Max(8f, Math.Min(16f, value));
        }

        [Category(EditingCategory), DisplayName("關鍵字自動轉大寫"), Description("打完保留字後接空白、Tab、Enter、( ) , ; 時轉成大寫。")]
        public bool AutoUppercase { get; set; } = true;

        [Category(EditingCategory), DisplayName("內建函數也轉大寫"), Description("GETDATE、COUNT 等內建函數在後面接 ( 時轉成大寫（需開啟關鍵字自動轉大寫）。")]
        public bool UppercaseFunctions { get; set; } = true;

        [Category(SnippetCategory), DisplayName("片段檔案"), Description("用 PoC 選單「編輯程式碼片段...」開啟；存檔後即生效。")]
        public string SnippetFile => Snippets.FilePath;

        public override void LoadSettingsFromStorage()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            CompletionEnabled = PocSettings.CompletionEnabled;
            AutoAlias = PocSettings.AutoAliasEnabled;
            JoinSuggestions = PocSettings.JoinSuggestionsEnabled;
            StarExpansion = PocSettings.StarExpansionEnabled;
            CompletionDelayMs = PocSettings.CompletionDelayMs;
            ListFontSize = PocSettings.ListFontSize;
            AutoUppercase = PocSettings.AutoUppercaseEnabled;
            UppercaseFunctions = PocSettings.UppercaseFunctionsEnabled;
        }

        public override void SaveSettingsToStorage()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            PocSettings.AutoAliasEnabled = AutoAlias;
            PocSettings.JoinSuggestionsEnabled = JoinSuggestions;
            PocSettings.StarExpansionEnabled = StarExpansion;
            PocSettings.CompletionDelayMs = CompletionDelayMs;
            PocSettings.ListFontSize = ListFontSize;
            PocSettings.AutoUppercaseEnabled = AutoUppercase;
            PocSettings.UppercaseFunctionsEnabled = UppercaseFunctions;

            var package = SsmsExtPocPackage.Instance;
            if (package != null)
                CompletionCommands.SetCompletionEnabled(package, package.TextViewHooker, CompletionEnabled);
            else
                PocSettings.CompletionEnabled = CompletionEnabled;
            Log.Write("Options saved.");
        }

        protected override void OnActivate(CancelEventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            LoadSettingsFromStorage();
            base.OnActivate(e);
        }
    }
}
