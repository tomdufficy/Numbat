using System;
using System.Collections.Generic;
using System.Linq;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>A post position on the floor, and the direction its faces line up with.</summary>
    internal sealed class HandrailPost
    {
        public Point3d Point;
        public Vector3d Along;
    }

    /// <summary>
    /// The stretch between two neighbouring stations (posts, pane joints or a wall end) of one segment. Infill fills the
    /// clear span from <see cref="ClearStart"/> to <see cref="ClearEnd"/>.
    /// </summary>
    internal sealed class HandrailBay
    {
        public Point3d Start, End;

        /// <summary>Unit direction from start to end, horizontal.</summary>
        public Vector3d Dir;

        /// <summary>Distances along the bay from its start to where the clear span begins and ends.</summary>
        public double ClearStart, ClearEnd;

        public double Length => Start.DistanceTo(End);

        public double ClearLength => ClearEnd - ClearStart;

        public Point3d At(double distance, double z) => new Point3d(Start.X + Dir.X * distance, Start.Y + Dir.Y * distance, z);
    }

    /// <summary>Where everything goes, in model units: posts, bays and the polylines the continuous rails follow.</summary>
    internal sealed class HandrailLayout
    {
        public readonly List<HandrailPost> Posts = new List<HandrailPost>();
        public readonly List<HandrailBay> Bays = new List<HandrailBay>();

        /// <summary>Per run: the rail line on the floor, open ends extended to cover the end posts.</summary>
        public readonly List<(Polyline line, bool closed)> RailLines = new List<(Polyline, bool)>();

        /// <summary>Per run and per segment between nodes: start, end and number of bays, for the preview dimensions.</summary>
        public readonly List<(Point3d a, Point3d b, int bays)> Segments = new List<(Point3d, Point3d, int)>();

        /// <summary>Wall tabs: from the end post (on the floor) to the wall point, one per tabbed end.</summary>
        public readonly List<(Point3d post, Point3d wall)> Tabs = new List<(Point3d, Point3d)>();

        /// <summary>What the layout couldn't do as asked, for the window's status line.</summary>
        public readonly List<string> Notes = new List<string>();
    }

    /// <summary>
    /// Lays out a handrail along its path. Pure maths, no geometry: every node gets a post (except wall ends), each
    /// segment between nodes is split into the fewest equal bays no longer than the spacing.
    /// </summary>
    internal static class HandrailSolver
    {
        /// <param name="u">Millimetres to model units.</param>
        public static HandrailLayout Solve(HandrailPath path, HandrailSettings s, double u)
        {
            var layout = new HandrailLayout();
            bool posts = HandrailStyles.HasPosts(s.Style);
            bool glass = s.Style == HandrailStyle.Glass;
            double spacing = s.Spacing * u;
            double half = s.PostSize * u / 2;

            int tabsSkipped = 0;
            foreach (HandrailRun original in path.Runs)
            {
                HandrailRun run = original;
                if (!run.Closed && posts && s.Ends == EndStyle.WallTabs)
                {
                    HandrailRun moved = WithTabs(run, s.TabLength * u, half);
                    if (moved != null)
                    {
                        layout.Tabs.Add((moved.Nodes[0], run.Nodes[0]));
                        layout.Tabs.Add((moved.Nodes[moved.Nodes.Count - 1], run.Nodes[run.Nodes.Count - 1]));
                        run = moved;
                    }
                    else tabsSkipped++;
                }
                int nodes = run.Nodes.Count;
                bool wallStart = !run.Closed && s.Ends == EndStyle.Wall && posts;
                bool wallEnd = wallStart;

                // Post at each node, faces lined up with the segment arriving there (the first: the one leaving).
                var nodeAlong = new Vector3d[nodes];
                for (int i = 0; i < nodes; i++)
                {
                    int seg = i > 0 ? i - 1 : run.Closed ? run.SegmentCount - 1 : 0;
                    nodeAlong[i] = Direction(run.Segment(seg));
                }

                for (int i = 0; i < run.SegmentCount; i++)
                {
                    Line seg = run.Segment(i);
                    Vector3d dir = Direction(seg);
                    double len = seg.Length;
                    int n = Math.Max(1, (int)Math.Ceiling(len / spacing - 1e-9));
                    layout.Segments.Add((seg.From, seg.To, n));
                    int startNode = i, endNode = (i + 1) % nodes;
                    bool firstSeg = i == 0, lastSeg = i == run.SegmentCount - 1;

                    for (int k = 0; k < n; k++)
                    {
                        double a = len * k / n, b = len * (k + 1) / n;
                        var bay = new HandrailBay { Start = seg.PointAt(a / len), End = seg.PointAt(b / len), Dir = dir };

                        // How far the clear span starts in from each end of the bay.
                        if (glass)
                        {
                            bay.ClearStart = PaneInset(s, u, k == 0, k == 0 && firstSeg && !run.Closed);
                            bay.ClearEnd = bay.Length - PaneInset(s, u, k == n - 1, k == n - 1 && lastSeg && !run.Closed);
                        }
                        else
                        {
                            bool wallA = k == 0 && firstSeg && wallStart;
                            bool wallB = k == n - 1 && lastSeg && wallEnd;
                            Vector3d alongA = k == 0 ? nodeAlong[startNode] : dir;
                            Vector3d alongB = k == n - 1 ? nodeAlong[endNode] : dir;
                            bay.ClearStart = wallA ? 0 : PostExtent(s, half, alongA, dir);
                            bay.ClearEnd = bay.Length - (wallB ? 0 : PostExtent(s, half, alongB, dir));
                        }
                        layout.Bays.Add(bay);

                        // Posts between nodes.
                        if (posts && k > 0) layout.Posts.Add(new HandrailPost { Point = bay.Start, Along = dir });
                    }
                }

                if (posts)
                {
                    for (int i = 0; i < nodes; i++)
                    {
                        if ((i == 0 && wallStart) || (i == nodes - 1 && wallEnd)) continue;
                        layout.Posts.Add(new HandrailPost { Point = run.Nodes[i], Along = nodeAlong[i] });
                    }
                }

                // The continuous rails: open ends stretched over the end posts (not into a wall, not for glass).
                Polyline line = run.ToPolyline();
                if (!run.Closed && posts)
                {
                    if (!wallStart) line[0] = line[0] - Direction(run.Segment(0)) * half;
                    if (!wallEnd) line[line.Count - 1] = line[line.Count - 1] + Direction(run.Segment(run.SegmentCount - 1)) * half;
                }
                layout.RailLines.Add((line, run.Closed));
            }
            if (tabsSkipped > 0)
                layout.Notes.Add($"No wall tabs on {tabsSkipped} run(s): the end stretch is shorter than the tab length and a post");
            return layout;
        }

        /// <summary>
        /// The run with its two end nodes moved in by the tab length, where the end posts go; the rails stop there and
        /// tabs reach on to the wall. Null if an end stretch is too short for that.
        /// </summary>
        private static HandrailRun WithTabs(HandrailRun run, double tab, double half)
        {
            var nodes = run.Nodes.ToList();
            int last = nodes.Count - 1;
            Line first = run.Segment(0), end = run.Segment(run.SegmentCount - 1);
            double need = tab + 2 * half;
            if (run.SegmentCount == 1 ? first.Length <= 2 * need : first.Length <= need || end.Length <= need) return null;
            nodes[0] = nodes[0] + Direction(first) * tab;
            nodes[last] = nodes[last] - Direction(end) * tab;
            return new HandrailRun(nodes, false);
        }

        /// <summary>
        /// Glass: half the joint between panes; at a corner also half the glass thickness, so the two panes meeting there
        /// don't overlap; nothing at the open end of a run.
        /// </summary>
        private static double PaneInset(HandrailSettings s, double u, bool atNode, bool atRunEnd)
        {
            if (atRunEnd) return 0;
            double inset = s.PaneGap * u / 2;
            if (atNode) inset += s.GlassThickness * u / 2;
            return inset;
        }

        /// <summary>How far a post reaches along <paramref name="dir"/> from its centre, for a post lined up with <paramref name="along"/>.</summary>
        private static double PostExtent(HandrailSettings s, double half, Vector3d along, Vector3d dir)
        {
            if (s.PostShape == PostShape.Round) return half;
            Vector3d side = Vector3d.CrossProduct(Vector3d.ZAxis, along);
            return half * (Math.Abs(dir * along) + Math.Abs(dir * side));
        }

        public static Vector3d Direction(Line line)
        {
            Vector3d d = line.Direction;
            d.Z = 0;
            if (!d.Unitize()) d = Vector3d.XAxis;
            return d;
        }
    }
}
