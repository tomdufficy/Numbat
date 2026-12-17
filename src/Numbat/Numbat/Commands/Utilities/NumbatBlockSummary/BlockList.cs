using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Numbat.UI;

namespace Numbat.Commands.Utilities.NumbatBlockSummary
{
    /// <summary>
    /// The picker's list: one row per block with a tick box, its name and how many are placed. Click a row or press
    /// Space on it to tick or untick it. Shows only the blocks that match <see cref="Filter"/>.
    /// </summary>
    internal sealed class BlockList : KitCanvas
    {
        public const float RowH = 28;
        private readonly IList<BlockEntry> _blocks;
        private string _filter = string.Empty;

        public BlockList(IList<BlockEntry> blocks, float width)
        {
            _blocks = blocks;
            Width = (int)Math.Ceiling(width * S);
            UpdateSize();
        }

        /// <summary>A tick was changed (by a click or by <see cref="SetAll"/>).</summary>
        public event EventHandler Changed;

        protected override bool DrawnTips => true;

        /// <summary>Shows only blocks whose name contains this text (any case).</summary>
        public string Filter
        {
            get => _filter;
            set
            {
                _filter = (value ?? string.Empty).Trim();
                UpdateSize();
                Invalidate();
            }
        }

        /// <summary>The blocks the filter shows, in list order.</summary>
        public List<BlockEntry> VisibleBlocks =>
            _blocks.Where(b => _filter.Length == 0 || b.Name.IndexOf(_filter, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();

        /// <summary>Ticks or unticks every shown block.</summary>
        public void SetAll(bool on)
        {
            foreach (BlockEntry b in VisibleBlocks) b.Checked = on;
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateSize() =>
            Height = (int)Math.Ceiling(Math.Max(1, VisibleBlocks.Count) * RowH * S);

        protected override void PaintContent(Graphics g)
        {
            KitPalette c = Kit.Colours;
            float w = LogicalWidth;
            List<BlockEntry> shown = VisibleBlocks;
            if (shown.Count == 0)
            {
                KitPaint.TextMiddle(g, KitFonts.Body, c.Text3, 12, 0, RowH, $"No block name contains “{_filter}”.");
                return;
            }

            for (int i = 0; i < shown.Count; i++)
            {
                BlockEntry b = shown[i];
                var row = new RectangleF(0, i * RowH, w, RowH);
                string id = "row" + i;
                AddTarget(id, row, () =>
                {
                    b.Checked = !b.Checked;
                    Invalidate();
                    Changed?.Invoke(this, EventArgs.Empty);
                }, null, Tip(b));
                PartState st = StateOf(id);
                if (st.Hover) g.FillRectangle(c.Surface2, row);

                var box = new RectangleF(12, row.Y + (RowH - 16) / 2, 16, 16);
                if (b.Checked)
                {
                    KitPaint.Fill(g, box, 3, c.Accent);
                    KitIcons.Draw(g, KitIcon.Check, RectangleF.Inflate(box, -2, -2), c.OnAccent);
                }
                else
                {
                    KitPaint.Stroke(g, RectangleF.Inflate(box, -0.5f, -0.5f), 3, c.Outline, 1);
                }
                if (st.Focused) KitPaint.FocusRing(g, box, 3);

                string count = b.Placed.ToString();
                float countW = KitPaint.Measure(KitFonts.Caption, count).Width;
                KitPaint.TextMiddle(g, KitFonts.Caption, c.Text3, w - 12 - countW, row.Y, RowH, count);
                float nameX = box.Right + 8;
                string name = KitPaint.Fit(KitFonts.Body, b.Name, w - 12 - countW - 12 - nameX);
                KitPaint.TextMiddle(g, KitFonts.Body, c.Text, nameX, row.Y, RowH, name);
            }
        }

        private static string Tip(BlockEntry b)
        {
            string tip = $"{b.Name} · {b.Placed} placed in the model";
            if (b.Nested > 0) tip += $", {b.Nested} inside other blocks";
            if (!b.Box.IsValid) tip += ". Empty: it gets a box but nothing to show in it";
            return tip + ".";
        }
    }
}
