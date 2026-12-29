using System;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TextManager.Interop;

namespace SsmsExtPoc.Completion
{
    internal static class SnippetInserter
    {
        /// <summary>以片段取代指定範圍（0-based 行列），縮排依起始行行首，游標移到 $CURSOR$。</summary>
        public static bool Insert(IVsTextView view, IVsTextLines buffer, Snippet snippet, int line, int startCol, int endLine, int endCol, string selected)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (ErrorHandler.Failed(buffer.GetLineText(line, 0, line, startCol, out string head)))
                return false;
            string indent = new string(head.TakeWhile(c => c == ' ' || c == '\t').ToArray());
            string text = Snippets.Expand(snippet, indent, selected, out int caret);

            IntPtr ptr = Marshal.StringToCoTaskMemUni(text);
            try
            {
                if (ErrorHandler.Failed(buffer.ReplaceLines(line, startCol, endLine, endCol, ptr, text.Length, new TextSpan[1])))
                    return false;
            }
            finally
            {
                Marshal.FreeCoTaskMem(ptr);
            }

            string before = text.Substring(0, caret);
            int lastNl = before.LastIndexOf('\n');
            int lines = before.Count(c => c == '\n');
            view.SetCaretPos(line + lines, lastNl < 0 ? startCol + caret : caret - lastNl - 1);
            return true;
        }
    }
}
