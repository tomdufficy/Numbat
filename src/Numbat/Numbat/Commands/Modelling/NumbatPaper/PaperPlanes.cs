using System.Collections.Generic;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace Numbat.Commands.Modelling.NumbatPaper
{
    /// <summary>
    /// The planes a sheet can be placed on: World Top, the active viewport's construction plane, a named
    /// construction plane or a named view. Each has a key that is remembered in the settings.
    /// </summary>
    internal static class PaperPlanes
    {
        public const string Top = "top";
        public const string ActiveCPlane = "cplane";
        private const string NamedCPlane = "cplane:";
        private const string NamedView = "view:";

        /// <summary>Every choice for this document: key and text for the popup.</summary>
        public static List<(string key, string text)> Choices(RhinoDoc doc)
        {
            var list = new List<(string, string)> { (Top, "Top"), (ActiveCPlane, "Active construction plane") };
            foreach (var c in doc.NamedConstructionPlanes)
                if (!string.IsNullOrEmpty(c.Name)) list.Add((NamedCPlane + c.Name, "Construction plane: " + c.Name));
            foreach (var v in doc.NamedViews)
                if (!string.IsNullOrEmpty(v.Name) && v.Viewport.IsParallelProjection) list.Add((NamedView + v.Name, "Named view: " + v.Name));
            return list;
        }

        /// <summary>True when the key names a plane that exists in the document.</summary>
        public static bool Exists(RhinoDoc doc, string key) => key == Top || key == ActiveCPlane || Resolve(doc, key, null).HasValue;

        /// <summary>
        /// The plane for a key. The active construction plane comes from <paramref name="viewport"/> (the viewport
        /// the mouse is in); null when that is missing or a named plane or view no longer exists.
        /// </summary>
        public static Plane? Resolve(RhinoDoc doc, string key, RhinoViewport viewport)
        {
            key = key ?? Top;
            if (key == Top) return Plane.WorldXY;
            if (key == ActiveCPlane) return viewport?.ConstructionPlane();

            if (key.StartsWith(NamedCPlane))
            {
                int i = doc.NamedConstructionPlanes.Find(key.Substring(NamedCPlane.Length));
                return i >= 0 ? doc.NamedConstructionPlanes[i].Plane : (Plane?)null;
            }
            if (key.StartsWith(NamedView))
            {
                int i = doc.NamedViews.FindByName(key.Substring(NamedView.Length));
                if (i < 0) return null;
                var vp = doc.NamedViews[i].Viewport;
                // Looking down the view: Z towards the camera, Y up on screen.
                Vector3d z = -vp.CameraDirection, y = vp.CameraUp;
                if (!z.Unitize()) return null;
                y -= (y * z) * z;
                if (!y.Unitize()) return null;
                return new Plane(vp.TargetPoint, Vector3d.CrossProduct(y, z), y);
            }
            return null;
        }

        /// <summary>Short text for prompts: "Top", "construction plane Site", "named view North".</summary>
        public static string Describe(string key)
        {
            if (key == null || key == Top) return "Top";
            if (key == ActiveCPlane) return "the active construction plane";
            if (key.StartsWith(NamedCPlane)) return "construction plane " + key.Substring(NamedCPlane.Length);
            if (key.StartsWith(NamedView)) return "named view " + key.Substring(NamedView.Length);
            return key;
        }
    }
}
