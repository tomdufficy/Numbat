using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Rhino;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// One continuous handrail: a flat polyline whose points are its nodes. Every node gets a post, and straight
    /// stretches are split into equal bays no longer than the post spacing. A closed run goes all the way round.
    /// </summary>
    internal sealed class HandrailRun
    {
        public HandrailRun(IList<Point3d> nodes, bool closed)
        {
            Nodes = nodes.ToList();
            Closed = closed && Nodes.Count >= 3;
        }

        /// <summary>The corners, in order, all at the floor height. A closed run doesn't repeat its first node.</summary>
        public List<Point3d> Nodes { get; }

        public bool Closed { get; }

        /// <summary>The floor the handrail stands on.</summary>
        public double FloorZ => Nodes[0].Z;

        public int SegmentCount => Closed ? Nodes.Count : Nodes.Count - 1;

        public Line Segment(int i) => new Line(Nodes[i], Nodes[(i + 1) % Nodes.Count]);

        public double Length
        {
            get
            {
                double total = 0;
                for (int i = 0; i < SegmentCount; i++) total += Segment(i).Length;
                return total;
            }
        }

        public Polyline ToPolyline()
        {
            var pl = new Polyline(Nodes);
            if (Closed) pl.Add(Nodes[0]);
            return pl;
        }

        public HandrailRun Transformed(Transform xform)
        {
            return new HandrailRun(Nodes.Select(p => { Point3d q = p; q.Transform(xform); return q; }).ToList(), Closed);
        }
    }

    /// <summary>
    /// The handrail's path: one or more runs, from picked points or selected polylines. Only straight, flat runs for
    /// now; the solver works on the run's nodes and segments so slopes, stairs and curves can be added later.
    /// </summary>
    internal sealed class HandrailPath
    {
        public HandrailPath(IEnumerable<HandrailRun> runs)
        {
            Runs = runs.ToList();
        }

        public List<HandrailRun> Runs { get; }

        public bool IsEmpty => Runs.Count == 0;

        public double Length => Runs.Sum(r => r.Length);

        public BoundingBox Bounds
        {
            get
            {
                var box = BoundingBox.Empty;
                foreach (HandrailRun r in Runs) box.Union(new BoundingBox(r.Nodes));
                return box;
            }
        }

        /// <summary>Why a curve can't be a run, for the command line.</summary>
        public enum Problem { None, NotStraight, NotFlat, TooShort }

        /// <summary>
        /// A run from a curve: lines, polylines and polycurves of lines. Points closer than the tolerance are merged.
        /// </summary>
        public static HandrailRun FromCurve(Curve curve, double tolerance, out Problem problem)
        {
            problem = Problem.None;
            if (curve == null || !curve.TryGetPolyline(out Polyline pl))
            {
                problem = Problem.NotStraight;
                return null;
            }
            BoundingBox box = pl.BoundingBox;
            if (box.Max.Z - box.Min.Z > tolerance)
            {
                problem = Problem.NotFlat;
                return null;
            }
            bool closed = pl.Count > 3 && pl[0].DistanceTo(pl[pl.Count - 1]) <= tolerance;
            HandrailRun run = FromPoints(pl, closed, tolerance);
            if (run == null) problem = Problem.TooShort;
            return run;
        }

        /// <summary>A run from points (picked or from a polyline), cleaned up; null if fewer than two distinct points.</summary>
        public static HandrailRun FromPoints(IList<Point3d> points, bool closed, double tolerance)
        {
            if (points == null || points.Count < 2) return null;
            double z = points[0].Z;
            var clean = new List<Point3d>();
            foreach (Point3d p in points)
            {
                var q = new Point3d(p.X, p.Y, z);
                if (clean.Count == 0 || clean[clean.Count - 1].DistanceTo(q) > tolerance) clean.Add(q);
            }
            if (closed && clean.Count > 1 && clean[0].DistanceTo(clean[clean.Count - 1]) <= tolerance) clean.RemoveAt(clean.Count - 1);
            if (closed && clean.Count < 3) closed = false;
            // Nodes on a straight stretch are kept: a node is where the user wants a post.
            if (clean.Count < 2) return null;
            return new HandrailRun(clean, closed);
        }

        // ---- stored on a baked handrail ------------------------------------------------------------

        /// <summary>
        /// The runs as text: runs separated by "|", "c:" before a closed run, points "x,y,z" separated by ";" in model
        /// units (invariant culture, round-trip precision).
        /// </summary>
        public string ToLine()
        {
            var sb = new StringBuilder();
            foreach (HandrailRun run in Runs)
            {
                if (sb.Length > 0) sb.Append('|');
                if (run.Closed) sb.Append("c:");
                sb.Append(string.Join(";", run.Nodes.Select(p => string.Join(",",
                    p.X.ToString("R", CultureInfo.InvariantCulture),
                    p.Y.ToString("R", CultureInfo.InvariantCulture),
                    p.Z.ToString("R", CultureInfo.InvariantCulture)))));
            }
            return sb.ToString();
        }

        public static HandrailPath FromLine(string line, double tolerance)
        {
            var runs = new List<HandrailRun>();
            if (string.IsNullOrEmpty(line)) return new HandrailPath(runs);
            foreach (string part in line.Split('|'))
            {
                string text = part;
                bool closed = text.StartsWith("c:", StringComparison.Ordinal);
                if (closed) text = text.Substring(2);
                var points = new List<Point3d>();
                foreach (string p in text.Split(';'))
                {
                    string[] xyz = p.Split(',');
                    if (xyz.Length == 3 &&
                        double.TryParse(xyz[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) &&
                        double.TryParse(xyz[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) &&
                        double.TryParse(xyz[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double z))
                        points.Add(new Point3d(x, y, z));
                }
                HandrailRun run = FromPoints(points, closed, tolerance);
                if (run != null) runs.Add(run);
            }
            return new HandrailPath(runs);
        }

        public HandrailPath Transformed(Transform xform) => new HandrailPath(Runs.Select(r => r.Transformed(xform)));
    }
}
