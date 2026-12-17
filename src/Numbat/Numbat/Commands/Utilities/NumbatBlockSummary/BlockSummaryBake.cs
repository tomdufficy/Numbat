using System;
using System.Collections.Generic;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Numbat.Commands.Utilities.NumbatBlockSummary
{
    /// <summary>Writes the grid to the nbBlockSummary layer, replacing what an earlier run put there.</summary>
    internal static class BlockSummaryBake
    {
        /// <summary>The summary layer's index, adding the layer if it is missing. -1 if it can't be added.</summary>
        public static int Layer(RhinoDoc doc)
        {
            int index = doc.Layers.FindByFullPath(BlockSummaryInfo.Layer, -1);
            return index >= 0 ? index : doc.Layers.Add(BlockSummaryInfo.Layer, System.Drawing.Color.Black);
        }

        /// <summary>Deletes everything on the summary layer, locked or hidden objects included, and the groups left empty.</summary>
        public static void Clear(RhinoDoc doc, int layer)
        {
            RhinoObject[] old = doc.Objects.FindByLayer(doc.Layers[layer]);
            if (old == null) return;
            var groups = new HashSet<int>();
            foreach (RhinoObject o in old)
            {
                foreach (int g in o.Attributes.GetGroupList() ?? Array.Empty<int>()) groups.Add(g);
                doc.Objects.Delete(o, true, true);
            }
            foreach (int g in groups)
            {
                if (doc.Groups.GroupObjectCount(g) == 0) doc.Groups.Delete(g);
            }
        }

        /// <summary>The visible model's extent, without the summary layer.</summary>
        public static BoundingBox ModelBox(RhinoDoc doc, int layer)
        {
            BoundingBox box = BoundingBox.Unset;
            foreach (RhinoObject o in doc.Objects.GetObjectList(new ObjectEnumeratorSettings { NormalObjects = true, LockedObjects = true }))
            {
                if (o.Attributes.LayerIndex == layer) continue;
                BoundingBox b = o.Geometry.GetBoundingBox(true);
                if (b.IsValid) box.Union(b);
            }
            return box;
        }

        /// <summary>
        /// Adds each cell as a group of its outline, an instance of its block and a label. The label's text fields
        /// show the block's current name (from the instance, so it follows renames) and how many are placed in the
        /// model, not counting this one.
        /// </summary>
        public static void Add(RhinoDoc doc, int layer, IEnumerable<BlockCell> cells)
        {
            var attr = new ObjectAttributes { LayerIndex = layer };
            DimensionStyle style = doc.DimStyles.Current;
            foreach (BlockCell cell in cells)
            {
                var ids = new List<Guid>();
                Guid instance = doc.Objects.AddInstanceObject(cell.Block.Definition.Index, cell.Placement, attr);
                if (instance != Guid.Empty) ids.Add(instance);
                ids.Add(doc.Objects.AddPolyline(cell.Outline.ToPolyline(), attr));

                string text = $"%<BlockInstanceName(\"{instance}\")>%\n" +
                              $"%<BlockInstanceCount(\"{cell.Block.Name}\")-1>% placed";
                TextEntity label = TextEntity.Create(text, cell.LabelPlane, style, false, 0, 0);
                label.Justification = TextJustification.BottomLeft;
                label.TextHeight = cell.LabelHeight;
                label.DimensionScale = 1;
                ids.Add(doc.Objects.AddText(label, attr));

                doc.Groups.Add(ids);
            }
        }
    }
}
