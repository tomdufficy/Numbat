using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.UI;

namespace Numbat.Commands.Utilities.NumbatBlockSummary
{
    /// <summary>
    /// Lays out every block of the file in a grid of boxes on the ground plane, each labelled with its live name and
    /// count, on the nbBlockSummary layer. Opens a picker first; scripted (-nbBlockSummary) takes every block.
    /// </summary>
    public class NumbatBlockSummaryCommand : Command
    {
        public override string EnglishName => "nbBlockSummary";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            int existing = doc.Layers.FindByFullPath(BlockSummaryInfo.Layer, -1);
            List<BlockEntry> blocks = BlockSummarySolver.Blocks(doc, existing);
            if (blocks.Count == 0)
            {
                RhinoApp.WriteLine($"{BlockSummaryInfo.Name}: the file has no blocks.");
                return Result.Nothing;
            }

            if (mode == RunMode.Interactive)
            {
                blocks = BlockSummaryDialog.Ask(RhinoEtoApp.MainWindow, blocks);
                if (blocks == null) return Result.Cancel;
            }

            int layer = BlockSummaryBake.Layer(doc);
            if (layer < 0)
            {
                RhinoApp.WriteLine($"{BlockSummaryInfo.Name}: couldn't add the {BlockSummaryInfo.Layer} layer.");
                return Result.Failure;
            }
            BlockSummaryBake.Clear(doc, layer);
            List<BlockCell> cells = BlockSummarySolver.Layout(blocks, BlockSummaryBake.ModelBox(doc, layer), doc);
            BlockSummaryBake.Add(doc, layer, cells);

            BoundingBox grid = BoundingBox.Unset;
            foreach (BlockCell c in cells) grid.Union(c.Outline.BoundingBox);
            doc.Views.ActiveView?.ActiveViewport.ZoomBoundingBox(grid);
            doc.Views.Redraw();
            RhinoApp.WriteLine($"{BlockSummaryInfo.Name}: {cells.Count} block(s) on the {BlockSummaryInfo.Layer} layer.");
            return Result.Success;
        }
    }
}
