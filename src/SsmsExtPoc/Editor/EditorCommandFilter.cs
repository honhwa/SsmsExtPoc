using System;
using System.Runtime.InteropServices;
using ISqlToolsWindowWithConnectionState = Microsoft.SqlServer.Management.UI.VSIntegration.ISqlToolsWindowWithConnectionState;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TextManager.Interop;
using SsmsExtPoc.Completion;
using SsmsExtPoc.Diagnostics;
using SsmsExtPoc.Settings;
using Cmd = Microsoft.VisualStudio.VSConstants.VSStd2KCmdID;

namespace SsmsExtPoc.Editor
{
    /// <summary>
    /// 插在編輯器命令鏈中：補完清單的按鍵處理（比照 Redgate TextViewMonitor），清單沒開時 Tab 展開 snippet。
    /// </summary>
    internal sealed class EditorCommandFilter : IOleCommandTarget, IVsTextViewEvents, IDisposable
    {
        private const uint OLECMDF_SUPPORTED_ENABLED = (uint)(OLECMDF.OLECMDF_SUPPORTED | OLECMDF.OLECMDF_ENABLED);

        private readonly IVsTextView _view;
        private readonly CompletionSession _session;
        private readonly SignatureSession _signature;
        private readonly QuickInfoSession _quickInfo;
        private readonly StarExpansionSession _star;
        private readonly ISqlToolsWindowWithConnectionState _queryWindow;
        private IConnectionPoint _eventsPoint;
        private uint _eventsCookie;

        public EditorCommandFilter(IVsTextView view, ISqlToolsWindowWithConnectionState queryWindow)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            _view = view;
            _queryWindow = queryWindow;
            if (queryWindow != null)
            {
                _session = new CompletionSession(view, queryWindow);
                _signature = new SignatureSession(view, queryWindow, _session.ParseState);
                _quickInfo = new QuickInfoSession(view, queryWindow, _session.ParseState);
                _star = new StarExpansionSession(view, queryWindow, _session.ParseState, SendTab);
                RequestWarmup();
            }

            if (view is IConnectionPointContainer container)
            {
                Guid riid = typeof(IVsTextViewEvents).GUID;
                container.FindConnectionPoint(ref riid, out _eventsPoint);
                _eventsPoint?.Advise(this, out _eventsCookie);
            }
        }

        public IOleCommandTarget Next { get; set; }

        private bool CompletionOn => _session != null && PocSettings.CompletionEnabled;

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (pguidCmdGroup != VSConstants.VSStd2K)
                return Forward(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

            var cmd = (Cmd)nCmdID;
            using (Activity.OnUi("before " + cmd))
            {
                try
                {
                    if (CompletionOn && TryHandleQuickInfoKey(cmd))
                        return VSConstants.S_OK;
                    if (CompletionOn && TryHandleCompletionKey(cmd))
                        return VSConstants.S_OK;
                    if (cmd == Cmd.TAB && CompletionOn && PocSettings.StarExpansionEnabled && !IsNativeCompletionListActive() && _star.TryHandleTab())
                        return VSConstants.S_OK;
                    if (cmd == Cmd.TAB && TryExpandSnippet())
                        return VSConstants.S_OK;
                }
                catch (Exception ex)
                {
                    Log.Write("Editor filter error: " + ex);
                }
            }

            var upper = PendingUppercase(cmd, pvaIn);

            int hr;
            using (Activity.OnUi("SSMS handling " + cmd, isPoc: false))
                hr = Forward(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

            if (upper != null)
                ApplyUppercase(upper.Value);

            if (CompletionOn)
            {
                using (Activity.OnUi("after " + cmd))
                {
                    try
                    {
                        AfterCommand(cmd, pvaIn);
                    }
                    catch (Exception ex)
                    {
                        Log.Write("Completion error: " + ex);
                    }
                }
            }
            return hr;
        }

        /// <summary>比照 Redgate：主動回報這些命令為支援且啟用，Shell 才會把按鍵送到這條命令鏈的 Exec。</summary>
        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (pguidCmdGroup == VSConstants.VSStd2K && cCmds > 0)
            {
                switch ((Cmd)prgCmds[0].cmdID)
                {
                    case Cmd.TYPECHAR:
                    case Cmd.RETURN:
                    case Cmd.TAB:
                    case Cmd.LEFT:
                    case Cmd.RIGHT:
                    case Cmd.UP:
                    case Cmd.DOWN:
                    case Cmd.PAGEUP:
                    case Cmd.PAGEDN:
                    case Cmd.CANCEL:
                    case Cmd.COMPLETEWORD:
                    case Cmd.SHOWMEMBERLIST:
                    case Cmd.PARAMINFO:
                    case Cmd.QUICKINFO:
                    case Cmd.SURROUNDWITH:
                        prgCmds[0].cmdf = OLECMDF_SUPPORTED_ENABLED;
                        return VSConstants.S_OK;
                }
            }

            return Next?.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText) ?? VSConstants.S_OK;
        }

        public void DismissCompletion()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _session?.Dismiss();
            _signature?.Dismiss();
            _quickInfo?.Dismiss();
        }

        /// <summary>* 不能展開時補送原本的 Tab（直接交給下一層，不再經過片段展開）。</summary>
        private void SendTab()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var group = VSConstants.VSStd2K;
            Forward(ref group, (uint)Cmd.TAB, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private int Forward(ref Guid group, uint id, uint opt, IntPtr pvaIn, IntPtr pvaOut)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return Next?.Exec(ref group, id, opt, pvaIn, pvaOut) ?? VSConstants.S_OK;
        }

        /// <summary>Ctrl+K, I 顯示說明；說明框開著時任何命令都先關閉它，Esc 只負責關閉。</summary>
        private bool TryHandleQuickInfoKey(Cmd cmd)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (cmd == Cmd.QUICKINFO)
            {
                _quickInfo.TriggerNow();
                return true;
            }
            if (!_quickInfo.IsActive)
                return false;
            _quickInfo.Dismiss();
            return cmd == Cmd.CANCEL;
        }

        private bool TryHandleCompletionKey(Cmd cmd)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (cmd == Cmd.COMPLETEWORD || cmd == Cmd.SHOWMEMBERLIST)
            {
                _session.TriggerNow();
                return true;
            }
            if (cmd == Cmd.PARAMINFO)
            {
                _signature.TriggerNow();
                return true;
            }
            if (cmd == Cmd.SURROUNDWITH)
                return _session.TryShowSurround();
            if (!_session.IsActive)
                return TryHandleSignatureKey(cmd);

            switch (cmd)
            {
                case Cmd.UP: _session.MoveSelection(-1); return true;
                case Cmd.DOWN: _session.MoveSelection(1); return true;
                case Cmd.PAGEUP: _session.MoveSelection(-_session.PageSize); return true;
                case Cmd.PAGEDN: _session.MoveSelection(_session.PageSize); return true;
                case Cmd.TAB:
                case Cmd.RETURN:
                    return _session.Commit();
                case Cmd.CANCEL:
                    _session.Dismiss();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>補完清單沒開時：有多載就用上下鍵切換，Esc 關閉參數提示。</summary>
        private bool TryHandleSignatureKey(Cmd cmd)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!_signature.IsActive)
                return false;

            switch (cmd)
            {
                case Cmd.UP when _signature.HasOverloads:
                    _signature.MoveOverload(-1);
                    return true;
                case Cmd.DOWN when _signature.HasOverloads:
                    _signature.MoveOverload(1);
                    return true;
                case Cmd.CANCEL:
                    _signature.Dismiss();
                    return true;
                default:
                    return false;
            }
        }

        private void AfterCommand(Cmd cmd, IntPtr pvaIn)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (cmd == Cmd.TYPECHAR)
            {
                char ch = (char)(ushort)Marshal.GetObjectForNativeVariant(pvaIn);
                _session.OnTypeChar(ch);
                _signature.OnTypeChar(ch);
            }
            else
            {
                _session.OnCaretMayHaveMoved();
                _signature.OnCaretMayHaveMoved();
            }
        }

        /// <summary>打完分隔字元前，記下游標前要轉大寫的保留字；等字元輸入後再改，Ctrl+Z 一次只還原大小寫。</summary>
        private (int Line, int Start, string Word, string Upper)? PendingUppercase(Cmd cmd, IntPtr pvaIn)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_session == null || !PocSettings.AutoUppercaseEnabled)
                return null;
            try
            {
                char delimiter;
                if (cmd == Cmd.TYPECHAR)
                    delimiter = (char)(ushort)Marshal.GetObjectForNativeVariant(pvaIn);
                else if (cmd == Cmd.RETURN)
                    delimiter = '\n';
                else if (cmd == Cmd.TAB)
                    delimiter = '\t';
                else
                    return null;
                if (!KeywordCase.IsDelimiter(delimiter))
                    return null;
                if (ErrorHandler.Failed(_view.GetCaretPos(out int line, out int col)) || col == 0 || ErrorHandler.Failed(_view.GetBuffer(out IVsTextLines buffer)))
                    return null;
                if (ErrorHandler.Failed(buffer.GetLineText(line, 0, line, col, out string before)))
                    return null;
                buffer.GetLengthOfLine(line, out int length);
                string next = string.Empty;
                if (col < length)
                    buffer.GetLineText(line, col, line, col + 1, out next);

                int start = KeywordCase.FindWord(before, string.IsNullOrEmpty(next) ? '\0' : next[0], delimiter, PocSettings.UppercaseFunctionsEnabled, out string upper);
                if (start < 0)
                    return null;
                if (ErrorHandler.Failed(buffer.GetLineText(0, 0, line, start, out string textBefore)) || SqlText.IsInStringOrComment(textBefore))
                    return null;
                return (line, start, before.Substring(start), upper);
            }
            catch (Exception ex)
            {
                Log.Write("Keyword uppercase error: " + ex.Message);
                return null;
            }
        }

        private void ApplyUppercase((int Line, int Start, string Word, string Upper) pending)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (ErrorHandler.Failed(_view.GetBuffer(out IVsTextLines buffer)))
                return;
            int end = pending.Start + pending.Word.Length;
            if (ErrorHandler.Failed(buffer.GetLineText(pending.Line, pending.Start, pending.Line, end, out string current)) || current != pending.Word)
                return;

            IntPtr text = Marshal.StringToCoTaskMemUni(pending.Upper);
            try
            {
                buffer.ReplaceLines(pending.Line, pending.Start, pending.Line, end, text, pending.Upper.Length, new TextSpan[1]);
            }
            finally
            {
                Marshal.FreeCoTaskMem(text);
            }
        }

        private bool TryExpandSnippet()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (IsNativeCompletionListActive())
                return Skip("IntelliSense completion list is active");
            if (ErrorHandler.Failed(_view.GetCaretPos(out int line, out int col)))
                return Skip("GetCaretPos failed");
            if (col == 0)
                return false;
            if (ErrorHandler.Failed(_view.GetBuffer(out IVsTextLines buffer)))
                return Skip("GetBuffer failed");
            if (ErrorHandler.Failed(buffer.GetLineText(line, 0, line, col, out string before)))
                return Skip("GetLineText failed");

            int start = SqlText.FindWordStart(before);
            string word = before.Substring(start);
            var snippet = word.Length == 0 ? null : Snippets.Find(word);
            if (snippet == null)
                return false;
            if (ErrorHandler.Succeeded(buffer.GetLineText(0, 0, line, col, out string textBefore)) && SqlText.IsInStringOrComment(textBefore))
                return false;
            if (!SnippetInserter.Insert(_view, buffer, snippet, line, start, line, col, string.Empty))
                return Skip("ReplaceLines failed");

            Log.Write($"Snippet expanded: {snippet.Shortcut}");
            return true;
        }

        /// <summary>SSMS 原生補完清單開著時 Tab 屬於 IntelliSense（S_OK = active，S_FALSE = inactive）。</summary>
        private bool IsNativeCompletionListActive()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return _view is IVsTextViewEx viewEx && viewEx.IsCompletorWindowActive() == VSConstants.S_OK;
        }

        private static bool Skip(string reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Log.Write("Snippet skipped: " + reason);
            return false;
        }

        void IVsTextViewEvents.OnKillFocus(IVsTextView pView)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _session?.Dismiss();
            _signature?.Dismiss();
            _quickInfo?.Dismiss();
        }

        void IVsTextViewEvents.OnChangeCaretLine(IVsTextView pView, int iNewLine, int iOldLine)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _session?.Dismiss();
            _signature?.OnCaretMayHaveMoved();
            _quickInfo?.Dismiss();
        }

        void IVsTextViewEvents.OnSetFocus(IVsTextView pView)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            RequestWarmup();
        }

        private void RequestWarmup()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                EngineWarmup.Request(_queryWindow);
            }
            catch (Exception ex)
            {
                Log.Write("Warm-up request failed: " + ex.Message);
            }
        }
        void IVsTextViewEvents.OnSetBuffer(IVsTextView pView, IVsTextLines pBuffer) { }
        void IVsTextViewEvents.OnChangeScrollInfo(IVsTextView pView, int iBar, int iMinUnit, int iMaxUnits, int iVisibleUnits, int iFirstVisibleUnit)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _quickInfo?.Dismiss();
        }

        public void Dispose()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_eventsPoint != null && _eventsCookie != 0)
                _eventsPoint.Unadvise(_eventsCookie);
            _session?.Dispose();
            _signature?.Dispose();
            _quickInfo?.Dispose();
        }
    }
}
