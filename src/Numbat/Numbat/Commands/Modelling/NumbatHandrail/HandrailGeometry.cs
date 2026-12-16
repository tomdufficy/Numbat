using System.Collections.Generic;
using System.Linq;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>The kinds of part a handrail is made of. Each is baked to its own sub-layer.</summary>
    internal enum HandrailPart { Posts, Rails, Infill, Glass }

    /// <summary>
    /// One piece of a handrail. Repeated pieces (posts, bars, panes of the same size) share a <see cref="Key"/> and a
    /// <see cref="Shape"/> built at the origin, placed by <see cref="Xform"/>; the bake turns them into one block
    /// definition with an instance each. Unique pieces (the continuous rails) have no key, a world shape and the identity.
    /// </summary>
    internal sealed class HandrailMember
    {
        public HandrailPart Part;
        public string Key;
        public Brep Shape;
        public Transform Xform = Transform.Identity;

        /// <summary>A short name for the block definition of a repeated piece ("Post", "Bar").</summary>
        public string Label;
    }

    /// <summary>Everything the builder made, plus what the window shows about it.</summary>
    internal sealed class HandrailGeometry
    {
        public readonly List<HandrailMember> Members = new List<HandrailMember>();

        public int Posts;
        public int Bays;
        public double Length;

        /// <summary>Problems the window's status line reports: bays left empty, panels too small.</summary>
        public readonly List<string> Notes = new List<string>();

        /// <summary>Preview dimensions: lines and labels, in model units.</summary>
        public readonly List<Line> DimLines = new List<Line>();
        public readonly List<(Point3d at, string text)> DimLabels = new List<(Point3d, string)>();

        public bool IsEmpty => Members.Count == 0;

        public BoundingBox Bounds
        {
            get
            {
                var box = BoundingBox.Empty;
                foreach (HandrailMember m in Members)
                {
                    BoundingBox b = m.Shape.GetBoundingBox(true);
                    if (!m.Xform.IsIdentity) b.Transform(m.Xform);
                    box.Union(b);
                }
                foreach (Line l in DimLines) box.Union(l.BoundingBox);
                return box;
            }
        }

        public IEnumerable<HandrailMember> Of(HandrailPart part) => Members.Where(m => m.Part == part);
    }
}
