using System;
using System.ComponentModel.Design;
using Microsoft.VisualStudio.Shell;
using SsmsExtPoc.Completion;
using SsmsExtPoc.Editor;
using SsmsExtPoc.Settings;

namespace SsmsExtPoc.Commands
{
    internal static class CompletionCommands
    {
        public static void Register(SsmsExtPocPackage package, OleMenuCommandService commandService, TextViewHooker hooker)
        {
            var toggle = new OleMenuCommand((s, e) => SetCompletionEnabled(package, hooker, !PocSettings.CompletionEnabled), new CommandID(PackageGuids.CmdSet, PackageIds.ToggleCompletion));
            toggle.BeforeQueryStatus += (s, e) => toggle.Checked = PocSettings.CompletionEnabled;
            commandService.AddCommand(toggle);

            commandService.AddCommand(new MenuCommand((s, e) => Refresh(), new CommandID(PackageGuids.CmdSet, PackageIds.RefreshCompletion)));

            var alias = new OleMenuCommand((s, e) => ToggleAutoAlias(), new CommandID(PackageGuids.CmdSet, PackageIds.ToggleAutoAlias));
            alias.BeforeQueryStatus += (s, e) => alias.Checked = PocSettings.AutoAliasEnabled;
            commandService.AddCommand(alias);

            var upper = new OleMenuCommand((s, e) => ToggleAutoUppercase(), new CommandID(PackageGuids.CmdSet, PackageIds.ToggleAutoUppercase));
            upper.BeforeQueryStatus += (s, e) => upper.Checked = PocSettings.AutoUppercaseEnabled;
            commandService.AddCommand(upper);

            commandService.AddCommand(new MenuCommand((s, e) => EditSnippets(package), new CommandID(PackageGuids.CmdSet, PackageIds.EditSnippets)));
        }

        /// <summary>選單與「選項」設定頁共用：切換 PoC 補完並同步原生 IntelliSense。</summary>
        public static void SetCompletionEnabled(SsmsExtPocPackage package, TextViewHooker hooker, bool enabled)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (enabled == PocSettings.CompletionEnabled)
                return;
            try
            {
                PocSettings.CompletionEnabled = enabled;
                hooker.DismissAll();
                NativeIntelliSense.Apply((EnvDTE.DTE)package.Dte, enabled);
                Log.Write(enabled ? "PoC completion enabled." : "PoC completion disabled; using native IntelliSense.");
            }
            catch (Exception ex)
            {
                Log.Write("Toggle completion error: " + ex);
            }
        }

        private static void ToggleAutoAlias()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            bool enabled = !PocSettings.AutoAliasEnabled;
            PocSettings.AutoAliasEnabled = enabled;
            Log.Write(enabled ? "Auto table alias enabled." : "Auto table alias disabled.");
        }

        private static void ToggleAutoUppercase()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            bool enabled = !PocSettings.AutoUppercaseEnabled;
            PocSettings.AutoUppercaseEnabled = enabled;
            Log.Write(enabled ? "Auto keyword uppercase enabled." : "Auto keyword uppercase disabled.");
        }

        private static void EditSnippets(SsmsExtPocPackage package)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                package.Dte.ItemOperations.OpenFile(Snippets.EnsureFile());
            }
            catch (Exception ex)
            {
                Log.Write("Edit snippets error: " + ex.Message);
            }
        }

        private static void Refresh()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            CompletionEngine.Instance.ClearCache();
            Log.Write("Completion metadata cache cleared; it will reload on next completion.");
        }
    }
}
