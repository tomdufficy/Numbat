using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Numbat.Commands.Utilities.NumbatBlockSummary
{
    /// <summary>One block definition as the picker and the grid see it.</summary>
    internal sealed class BlockEntry
    {
        public InstanceDefinition Definition;
        public string Name;

        /// <summary>The definition's geometry in block space; invalid for an empty block.</summary>
        public BoundingBox Box;

        /// <summary>Instances placed directly in the model, not counting the summary's own.</summary>
        public int Placed;

        /// <summary>Instances inside other block definitions.</summary>
        public int Nested;

        public bool Checked = true;
    }

    /// <summary>One box of the grid: its outline, where its block goes and where its label goes.</summary>
    internal sealed class BlockCell
    {
        public BlockEntry Block;
        public Rectangle3d Outline;
        public Transform Placement;
        public Plane LabelPlane;
        public double LabelHeight;
    }

    /// <summary>The grid's maths: block sizes, box size, grid position. Reads the document, never changes it.</summary>
    internal static class BlockSummarySolver
    {
        // Proportions of a box's side. A block fills at most 1 / SideFactor of the side, so the margin around it
        // (0.14 of the side) holds the two-line label below it.
        private const double SideFactor = 1.4;
        private const double GapFactor = 0.1;
        private const double LabelFactor = 0.035;
        private const double InsetFactor = 0.025;

        /// <summary>Box side used when every chosen block is empty.</summary>
        private const double FallbackSizeMm = 1000;

        /// <summary>Every block definition in the file, by name, with its size and instance counts.</summary>
        public static List<BlockEntry> Blocks(RhinoDoc doc, int summaryLayer)
        {
            var list = new List<BlockEntry>();
            foreach (InstanceDefinition def in doc.InstanceDefinitions)
            {
                // Worksession references belong to another file; empty names are Rhino's internal definitions.
                if (def == null || def.IsDeleted || def.IsReference || string.IsNullOrEmpty(def.Name)) continue;
                list.Add(new BlockEntry
                {
                    Definition = def,
                    Name = def.Name,
                    Box = GeometryBox(def),
                    Placed = def.GetReferences(0).Count(o => o.Attributes.LayerIndex != summaryLayer),
                    Nested = def.GetReferences(2).Length,
                });
            }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

        private static BoundingBox GeometryBox(InstanceDefinition def)
        {
            BoundingBox box = BoundingBox.Unset;
            foreach (RhinoObject o in def.GetObjects())
            {
                BoundingBox b = o.Geometry.GetBoundingBox(true);
                if (b.IsValid) box.Union(b);
            }
            return box;
        }

        /// <summary>
        /// Lays the blocks out in a near-square grid of equal boxes, in the order given, row by row. The grid's top
        /// left corner is one box to the right of <paramref name="model"/>, level with its back edge, or at the origin
        /// when the model is empty. Each block is centred in its box in plan with its lowest point at Z = 0.
        /// </summary>
        public static List<BlockCell> Layout(IList<BlockEntry> blocks, BoundingBox model, RhinoDoc doc)
        {
            double largest = blocks.Where(b => b.Box.IsValid).Select(b => Math.Max(b.Box.Max.X - b.Box.Min.X, b.Box.Max.Y - b.Box.Min.Y))
                                   .DefaultIfEmpty(0).Max();
            if (largest <= doc.ModelAbsoluteTolerance)
                largest = FallbackSizeMm * RhinoMath.UnitScale(UnitSystem.Millimeters, doc.ModelUnitSystem);

            double side = largest * SideFactor;
            double pitch = side * (1 + GapFactor);
            int columns = (int)Math.Ceiling(Math.Sqrt(blocks.Count));
            int rows = (int)Math.Ceiling(blocks.Count / (double)columns);

            double left, top;
            if (model.IsValid)
            {
                left = model.Max.X + side;
                top = model.Max.Y;
            }
            else
            {
                left = 0;
                top = rows * pitch - side * GapFactor;
            }

            var cells = new List<BlockCell>(blocks.Count);
            for (int i = 0; i < blocks.Count; i++)
            {
                BlockEntry b = blocks[i];
                double x0 = left + (i % columns) * pitch;
                double y0 = top - (i / columns) * pitch - side;
                double cx = x0 + side / 2, cy = y0 + side / 2;
                Vector3d move = b.Box.IsValid
                    ? new Vector3d(cx - b.Box.Center.X, cy - b.Box.Center.Y, -b.Box.Min.Z)
                    : new Vector3d(cx, cy, 0);
                double inset = side * InsetFactor;
                cells.Add(new BlockCell
                {
                    Block = b,
                    Outline = new Rectangle3d(Plane.WorldXY, new Point3d(x0, y0, 0), new Point3d(x0 + side, y0 + side, 0)),
                    Placement = Transform.Translation(move),
                    LabelPlane = new Plane(new Point3d(x0 + inset, y0 + inset, 0), Vector3d.XAxis, Vector3d.YAxis),
                    LabelHeight = side * LabelFactor,
                });
            }
            return cells;
        }
    }
}
