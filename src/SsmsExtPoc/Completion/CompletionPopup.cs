using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SsmsExtPoc.Completion
{
    /// <summary>候選清單：左側類型色塊、名稱、右側類型名稱；選取項目的說明另外顯示在旁邊的說明框。</summary>
    internal sealed class CompletionPopup : NoActivateForm
    {
        private const int MaxVisibleRows = 12;
        private const int PopupWidth = 420;
        private const int GlyphWidth = 22;

        private readonly NoFocusListBox _list;
        private Font _glyphFont;
        private float _fontSize;
        private Font _listFont;
        private readonly DescriptionPopup _description;
        private ThemeColors _colors;
        private IWin32Window _owner;

        public event EventHandler CommitRequested;
        public event EventHandler<CompletionItem> DescriptionNeeded;

        public CompletionPopup()
        {
            Padding = new Padding(1);

            _list = new NoFocusListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
            };
            ApplyFontSize(Settings.PocSettings.DefaultListFontSize);
            _list.DrawItem += OnDrawItem;
            _list.ItemDoubleClicked += (s, e) => CommitRequested?.Invoke(this, EventArgs.Empty);
            _list.SelectedIndexChanged += (s, e) => UpdateDescription();
            Controls.Add(_list);

            _description = new DescriptionPopup(DescriptionFont(_fontSize));
            ApplyTheme(ThemeColors.Current());
        }

        public CompletionItem SelectedItem => _list.SelectedItem as CompletionItem;

        public int PageSize => MaxVisibleRows - 1;

        public void SetItems(IReadOnlyList<CompletionItem> items)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var item in items)
                _list.Items.Add(item);
            if (_list.Items.Count > 0)
                _list.SelectedIndex = 0;
            _list.EndUpdate();
        }

        public void MoveSelection(int delta)
        {
            if (_list.Items.Count == 0)
                return;
            _list.SelectedIndex = Math.Max(0, Math.Min(_list.Items.Count - 1, _list.SelectedIndex + delta));
        }

        /// <param name="wordTopLeft">目前單字開頭的螢幕座標（該行頂端）</param>
        public void ShowAt(IWin32Window owner, Point wordTopLeft, int lineHeight)
        {
            var colors = ThemeColors.Current();
            if (!colors.Equals(_colors))
                ApplyTheme(colors);
            float fontSize = Settings.PocSettings.ListFontSize;
            if (fontSize != _fontSize)
            {
                ApplyFontSize(fontSize);
                _description.SetFont(DescriptionFont(fontSize));
            }

            int rows = Math.Max(1, Math.Min(MaxVisibleRows, _list.Items.Count));
            var size = new Size((int)(PopupWidth * _fontSize / Settings.PocSettings.DefaultListFontSize), rows * _list.ItemHeight + Padding.Vertical);

            var area = Screen.FromPoint(wordTopLeft).WorkingArea;
            int x = Math.Max(area.Left, Math.Min(wordTopLeft.X, area.Right - size.Width));
            int y = wordTopLeft.Y + lineHeight;
            if (y + size.Height > area.Bottom)
                y = wordTopLeft.Y - size.Height;

            bool wasShown = IsShown;
            _owner = owner;
            ShowNoActivate(owner, new Rectangle(new Point(x, y), size));
            UpdateDescription();

            if (!wasShown)
                Log.Write($"Completion popup shown at {Bounds} (visible: {IsShown}).");
        }

        public void RefreshDescription(CompletionItem item)
        {
            if (ReferenceEquals(item, SelectedItem))
                UpdateDescription();
        }

        public void HidePopup()
        {
            _description.HideIfShown();
            HideIfShown();
        }

        private void ApplyTheme(ThemeColors colors)
        {
            _colors = colors;
            BackColor = colors.Border;
            _list.BackColor = colors.Background;
            _list.ForeColor = colors.Text;
            _description.ApplyTheme(colors);
            _list.Invalidate();
        }

        /// <summary>說明框放在清單右側、對齊選取列；右側放不下時改放左側。</summary>
        private void UpdateDescription()
        {
            if (_owner == null || !IsShown)
                return;

            var item = SelectedItem;
            if (item != null && !item.DescriptionLoaded)
                DescriptionNeeded?.Invoke(this, item);

            var size = _description.SetContent(item);
            if (size.IsEmpty)
            {
                _description.HideIfShown();
                return;
            }

            var rowRect = _list.GetItemRectangle(Math.Max(0, _list.SelectedIndex));
            var rowTop = _list.PointToScreen(new Point(0, Math.Max(0, Math.Min(rowRect.Top, _list.Height - rowRect.Height))));
            var area = Screen.FromControl(this).WorkingArea;

            int x = Right + 2;
            if (x + size.Width > area.Right)
                x = Left - size.Width - 2;
            int y = Math.Max(area.Top, Math.Min(rowTop.Y, area.Bottom - size.Height));

            _description.ShowNoActivate(_owner, new Rectangle(new Point(x, y), size));
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            var item = (CompletionItem)_list.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var g = e.Graphics;
            var b = e.Bounds;

            using (var back = new SolidBrush(selected ? _colors.SelectedBackground : _colors.Background))
                g.FillRectangle(back, b);

            var glyphRect = new Rectangle(b.X + 3, b.Y + 2, GlyphWidth - 4, b.Height - 4);
            using (var glyphBrush = new SolidBrush(item.Style.Color))
                g.FillRectangle(glyphBrush, glyphRect);
            TextRenderer.DrawText(g, item.Style.Glyph, _glyphFont, glyphRect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            var fore = selected ? _colors.SelectedText : _colors.Text;
            var dim = selected ? _colors.SelectedText : _colors.DimText;
            string label = item.Style.LabelOr(item.Kind);

            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var labelSize = TextRenderer.MeasureText(label, e.Font);
            int textLeft = b.X + GlyphWidth + 2;
            var textRect = new Rectangle(textLeft, b.Y, b.Right - labelSize.Width - 8 - textLeft, b.Height);
            var labelRect = new Rectangle(b.Right - labelSize.Width - 4, b.Y, labelSize.Width, b.Height);
            TextRenderer.DrawText(g, item.DisplayText, e.Font, textRect, fore, flags);
            TextRenderer.DrawText(g, label, e.Font, labelRect, dim, flags);
        }

        /// <summary>以預設 9.75 點為基準等比例調整列高與類型色塊字型。</summary>
        private void ApplyFontSize(float size)
        {
            _fontSize = size;
            var old = _listFont;
            _listFont = new Font("Consolas", size);
            _list.Font = _listFont;
            _list.ItemHeight = _listFont.Height + 3;
            old?.Dispose();
            _glyphFont?.Dispose();
            _glyphFont = new Font("Segoe UI", 7.5f * size / Settings.PocSettings.DefaultListFontSize, FontStyle.Bold);
        }

        private static Font DescriptionFont(float listSize) => new Font("Segoe UI", Math.Max(6f, listSize - 0.75f));

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _description.Dispose();
                _glyphFont.Dispose();
                _listFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>點選時不取得焦點：ListBox 預設會 SetFocus，編輯器失去焦點就會關閉清單。單擊選取，雙擊插入。</summary>
        private sealed class NoFocusListBox : ListBox
        {
            private const int WM_MOUSEACTIVATE = 0x0021;
            private const int WM_LBUTTONDOWN = 0x0201;
            private const int WM_LBUTTONDBLCLK = 0x0203;
            private const int MA_NOACTIVATE = 3;

            public event EventHandler ItemDoubleClicked;

            protected override void WndProc(ref Message m)
            {
                switch (m.Msg)
                {
                    case WM_MOUSEACTIVATE:
                        m.Result = (IntPtr)MA_NOACTIVATE;
                        return;
                    case WM_LBUTTONDOWN:
                    case WM_LBUTTONDBLCLK:
                        long lp = m.LParam.ToInt64();
                        int index = IndexFromPoint((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
                        if (index >= 0 && index < Items.Count)
                        {
                            SelectedIndex = index;
                            if (m.Msg == WM_LBUTTONDBLCLK)
                                ItemDoubleClicked?.Invoke(this, EventArgs.Empty);
                        }
                        return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
