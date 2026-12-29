using System;
using Microsoft.VisualStudio.Settings;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Settings;

namespace SsmsExtPoc.Settings
{
    /// <summary>存在 SSMS 使用者設定存放區（UserSettings\SsmsExtPoc），重開 SSMS 仍保留。</summary>
    internal static class PocSettings
    {
        private const string Collection = "SsmsExtPoc";
        private const string CompletionEnabledKey = "CompletionEnabled";
        private const string AutoAliasKey = "AutoAlias";
        private const string AutoUppercaseKey = "AutoUppercase";
        private const string UppercaseFunctionsKey = "UppercaseFunctions";
        private const string JoinSuggestionsKey = "JoinSuggestions";
        private const string StarExpansionKey = "StarExpansion";
        private const string CompletionDelayKey = "CompletionDelayMs";
        private const string ListFontSizeKey = "ListFontSize";

        public const int DefaultCompletionDelayMs = 150;
        public const float DefaultListFontSize = 9.75f;
        private const string NativeSavedKey = "NativeSaved";
        private const string NativeListMembersKey = "NativeAutoListMembers";
        private const string NativeListParamsKey = "NativeAutoListParams";

        private static WritableSettingsStore _store;

        public static void Initialize(IServiceProvider serviceProvider)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _store = new ShellSettingsManager(serviceProvider).GetWritableSettingsStore(SettingsScope.UserSettings);
            if (!_store.CollectionExists(Collection))
                _store.CreateCollection(Collection);
        }

        public static bool CompletionEnabled
        {
            get => _store.GetBoolean(Collection, CompletionEnabledKey, true);
            set => _store.SetBoolean(Collection, CompletionEnabledKey, value);
        }

        /// <summary>選擇資料表／檢視時自動加別名，預設開啟。</summary>
        public static bool AutoAliasEnabled
        {
            get => _store.GetBoolean(Collection, AutoAliasKey, true);
            set => _store.SetBoolean(Collection, AutoAliasKey, value);
        }

        /// <summary>打完保留字／內建函數時自動轉大寫，預設開啟。</summary>
        public static bool AutoUppercaseEnabled
        {
            get => _store.GetBoolean(Collection, AutoUppercaseKey, true);
            set => _store.SetBoolean(Collection, AutoUppercaseKey, value);
        }

        public static bool UppercaseFunctionsEnabled
        {
            get => _store.GetBoolean(Collection, UppercaseFunctionsKey, true);
            set => _store.SetBoolean(Collection, UppercaseFunctionsKey, value);
        }

        public static bool JoinSuggestionsEnabled
        {
            get => _store.GetBoolean(Collection, JoinSuggestionsKey, true);
            set => _store.SetBoolean(Collection, JoinSuggestionsKey, value);
        }

        public static bool StarExpansionEnabled
        {
            get => _store.GetBoolean(Collection, StarExpansionKey, true);
            set => _store.SetBoolean(Collection, StarExpansionKey, value);
        }

        public static int CompletionDelayMs
        {
            get => _store.GetInt32(Collection, CompletionDelayKey, DefaultCompletionDelayMs);
            set => _store.SetInt32(Collection, CompletionDelayKey, value);
        }

        /// <summary>存成百分之一點的整數。</summary>
        public static float ListFontSize
        {
            get => _store.GetInt32(Collection, ListFontSizeKey, (int)(DefaultListFontSize * 100)) / 100f;
            set => _store.SetInt32(Collection, ListFontSizeKey, (int)Math.Round(value * 100));
        }

        /// <summary>原生 IntelliSense 的原始設定；有值代表目前是由 PoC 關掉的。</summary>
        public static (bool ListMembers, bool ListParams)? SavedNative
        {
            get
            {
                if (!_store.GetBoolean(Collection, NativeSavedKey, false))
                    return null;
                return (_store.GetBoolean(Collection, NativeListMembersKey, true), _store.GetBoolean(Collection, NativeListParamsKey, true));
            }
            set
            {
                if (value == null)
                {
                    _store.SetBoolean(Collection, NativeSavedKey, false);
                    return;
                }
                _store.SetBoolean(Collection, NativeListMembersKey, value.Value.ListMembers);
                _store.SetBoolean(Collection, NativeListParamsKey, value.Value.ListParams);
                _store.SetBoolean(Collection, NativeSavedKey, true);
            }
        }
    }
}
