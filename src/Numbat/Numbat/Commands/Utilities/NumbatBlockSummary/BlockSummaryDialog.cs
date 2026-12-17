using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using Numbat.UI;

namespace Numbat.Commands.Utilities.NumbatBlockSummary
{
    /// <summary>
    /// The picker before the grid is made: every block, ticked, with All / None and, for long lists, a filter.
    /// Returns the ticked blocks in list order, or null when cancelled.
    /// </summary>
    internal static class BlockSummaryDialog
    {
        private const float ListWidth = 360;
        private const int VisibleRows = 12;
        private const int FilterFrom = 16;
        private const float ScrollBarWidth = 18;

        public static List<BlockEntry> Ask(Window owner, List<BlockEntry> blocks)
        {
            Display.Load();
            var dialog = new KitDialog<List<BlockEntry>>(BlockSummaryInfo.DialogTitle);
            var list = new BlockList(blocks, ListWidth);
            var scroll = new Scrollable
            {
                Border = BorderType.None,
                ExpandContentWidth = true,
                BackgroundColor = Kit.Colours.Surface,
                Content = list,
                // A Scrollable doesn't size the dialog to its content, so give it the list's size, plus room for the
                // scroll bar when the list is longer than the visible rows.
                Width = list.Width + (blocks.Count > VisibleRows ? (int)Math.Ceiling(ScrollBarWidth * Kit.Scale) : 0),
                Height = (int)Math.Ceiling(Math.Min(blocks.Count, VisibleRows) * BlockList.RowH * Kit.Scale),
            };
            // A 1 px border in the kit's colour around the list.
            var frame = new Panel { Padding = 1, BackgroundColor = Kit.Colours.Border, Content = scroll };

            Label status = KitForm.Caption(string.Empty);
            var all = new KitButton("All", ButtonKind.Ghost) { Tip = "Tick every block shown." };
            var none = new KitButton("None", ButtonKind.Ghost) { Tip = "Untick every block shown." };
            var (ok, cancel) = dialog.StandardButtons("Create");

            void Update()
            {
                int n = blocks.Count(b => b.Checked);
                status.Text = $"{n} of {blocks.Count} blocks";
                ok.Enabled = n > 0;
            }

            list.Changed += (o, e) => Update();
            all.Click += (o, e) => list.SetAll(true);
            none.Click += (o, e) => list.SetAll(false);
            ok.Click += (o, e) => dialog.Close(blocks.Where(b => b.Checked).ToList());
            cancel.Click += (o, e) => dialog.Close(null);

            var body = new List<Control>();
            if (blocks.Count >= FilterFrom)
            {
                var filter = new SearchBox { PlaceholderText = "Filter by name" };
                filter.TextChanged += (o, e) => list.Filter = filter.Text;
                body.Add(filter);
            }
            body.Add(frame);
            body.Add(status);
            Update();

            dialog.SetContent(KitForm.VStack(8, body.ToArray()), new Control[] { cancel, ok }, new Control[] { all, none });
            return dialog.ShowModal(owner);
        }
    }
}
