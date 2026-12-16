using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Render;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// Adds a handrail to the document as one block on the nbHandrail layer. Inside it, each repeated piece (posts,
    /// bars, panes of one size) is a nested block placed many times, and pieces sit on sub-layers per kind (Posts,
    /// Rails, Infill, Glass). The block carries the style, settings and path as user strings, so running nbHandrail
    /// with it selected opens it again for editing. Layers are only created, never changed.
    /// </summary>
    internal static class HandrailBake
    {
        private const string KeyVersion = HandrailInfo.KeyPrefix + "version";
        private const string KeySettings = HandrailInfo.KeyPrefix + "settings";
        private const string KeyPath = HandrailInfo.KeyPrefix + "path";
        private const string KeyUnits = HandrailInfo.KeyPrefix + "units";

        /// <summary>Colours for layers nbHandrail creates (left alone if the layer exists).</summary>
        private static readonly Dictionary<HandrailPart, System.Drawing.Color> LayerColours = new Dictionary<HandrailPart, System.Drawing.Color>
        {
            [HandrailPart.Posts] = System.Drawing.Color.FromArgb(143, 97, 66),
            [HandrailPart.Rails] = System.Drawing.Color.FromArgb(108, 75, 51),
            [HandrailPart.Infill] = System.Drawing.Color.FromArgb(199, 156, 105),
            [HandrailPart.Glass] = System.Drawing.Color.FromArgb(138, 176, 160),
        };

        /// <summary>Bakes the handrail. Returns the new block instance's id, or Guid.Empty if nothing could be added.</summary>
        public static Guid Add(RhinoDoc doc, HandrailGeometry geometry, HandrailSettings settings, HandrailPath path, int layerIndex = -1)
        {
            if (geometry == null || geometry.IsEmpty || path == null || path.IsEmpty) return Guid.Empty;

            int parent = layerIndex >= 0 ? layerIndex : EnsureLayer(doc, HandrailInfo.Layer, Guid.Empty, System.Drawing.Color.FromArgb(108, 75, 51));
            if (parent < 0) parent = doc.Layers.CurrentLayerIndex;
            var layers = new Dictionary<HandrailPart, int>();
            foreach (HandrailPart part in geometry.Members.Select(m => m.Part).Distinct())
            {
                int index = EnsureLayer(doc, part.ToString(), doc.Layers[parent].Id, LayerColours[part]);
                layers[part] = index >= 0 ? index : parent;
            }

            // Everything is stored relative to the path's first point, where the block's base point goes.
            Point3d basePoint = path.Runs[0].Nodes[0];
            Transform toLocal = Transform.Translation(Point3d.Origin - basePoint);
            string name = UniqueName(doc, $"{HandrailInfo.Name} {HandrailStyles.Of(settings.Style).Name}");
            double mapping = 2000 * HandrailSettings.MmToModel(doc);

            var geom = new List<GeometryBase>();
            var attrs = new List<ObjectAttributes>();
            var nested = new List<InstanceDefinition>();
            var nestedByKey = new Dictionary<string, InstanceDefinition>();
            var labelCount = new Dictionary<string, int>();

            foreach (HandrailMember m in geometry.Members)
            {
                var a = new ObjectAttributes { LayerIndex = layers[m.Part] };
                if (m.Key == null)
                {
                    Brep b = m.Shape.DuplicateBrep();
                    b.Transform(toLocal);
                    geom.Add(b);
                    attrs.Add(a);
                    continue;
                }
                if (!nestedByKey.TryGetValue(m.Key, out InstanceDefinition def))
                {
                    labelCount.TryGetValue(m.Label, out int n);
                    labelCount[m.Label] = ++n;
                    string childName = UniqueName(doc, $"{name} · {m.Label}{(n > 1 ? " " + n : string.Empty)}");
                    int index = doc.InstanceDefinitions.Add(childName, $"Repeated piece of {name}", Point3d.Origin, m.Shape, a);
                    def = index >= 0 ? doc.InstanceDefinitions[index] : null;
                    nestedByKey[m.Key] = def;
                    if (def != null)
                    {
                        nested.Add(def);
                        Map(def, mapping);
                    }
                }
                if (def != null)
                {
                    geom.Add(new InstanceReferenceGeometry(def.Id, toLocal * m.Xform));
                    attrs.Add(a);
                }
                else
                {
                    // The nested block couldn't be made: the piece goes in as plain geometry instead.
                    Brep b = m.Shape.DuplicateBrep();
                    b.Transform(toLocal * m.Xform);
                    geom.Add(b);
                    attrs.Add(a);
                }
            }

            int defIndex = doc.InstanceDefinitions.Add(name, Description(settings), Point3d.Origin, geom, attrs);
            if (defIndex < 0)
            {
                Delete(doc, nested);
                return Guid.Empty;
            }
            InstanceDefinition parentDef = doc.InstanceDefinitions[defIndex];
            Map(parentDef, mapping);

            var instanceAttrs = new ObjectAttributes { LayerIndex = parent, Name = name };
            instanceAttrs.SetUserString(KeyVersion, "2");
            instanceAttrs.SetUserString(KeySettings, settings.ToLine());
            instanceAttrs.SetUserString(KeyPath, path.ToLine());
            instanceAttrs.SetUserString(KeyUnits, ((int)doc.ModelUnitSystem).ToString());
            Guid id = doc.Objects.AddInstanceObject(defIndex, Transform.Translation(basePoint - Point3d.Origin), instanceAttrs);
            if (id == Guid.Empty)
            {
                doc.InstanceDefinitions.Delete(defIndex, true, true);
                Delete(doc, nested);
            }
            return id;
        }

        /// <summary>True if the object is a handrail baked by this version or later (it can be edited).</summary>
        public static bool IsHandrail(RhinoObject obj) =>
            obj is InstanceObject && !string.IsNullOrEmpty(obj.Attributes.GetUserString(KeySettings)) &&
            !string.IsNullOrEmpty(obj.Attributes.GetUserString(KeyPath));

        /// <summary>
        /// Reads a baked handrail back: its settings and its path, moved with the block (if the block was moved or
        /// rotated since). False if it isn't one or can't be read.
        /// </summary>
        public static bool TryRead(RhinoDoc doc, RhinoObject obj, out HandrailSettings settings, out HandrailPath path)
        {
            settings = null;
            path = null;
            if (!(obj is InstanceObject io) || !IsHandrail(obj)) return false;
            settings = HandrailSettings.FromLine(obj.Attributes.GetUserString(KeySettings));
            if (settings == null) return false;
            HandrailPath stored = HandrailPath.FromLine(obj.Attributes.GetUserString(KeyPath), doc.ModelAbsoluteTolerance);
            if (stored.IsEmpty) return false;

            // The path was stored in world coordinates when the block was placed at its first point. The block's
            // transform since then (moved, rotated, or scaled with the model's units) moves the path the same way.
            Point3d storedBase = stored.Runs[0].Nodes[0];
            Transform undoThen = Transform.Translation(Point3d.Origin - storedBase);
            path = stored.Transformed(io.InstanceXform * undoThen);
            return true;
        }

        /// <summary>Deletes a baked handrail and, if no other instance uses them, its block definitions.</summary>
        public static void Remove(RhinoDoc doc, RhinoObject obj)
        {
            if (!(obj is InstanceObject io)) return;
            InstanceDefinition def = io.InstanceDefinition;
            doc.Objects.Delete(obj, true);
            if (def == null || def.IsDeleted || def.GetReferences(1).Length > 0) return;
            var children = def.GetObjects().OfType<InstanceObject>().Select(o => o.InstanceDefinition).Where(d => d != null).Distinct().ToList();
            doc.InstanceDefinitions.Delete(def.Index, true, true);
            foreach (InstanceDefinition child in children)
            {
                if (!child.IsDeleted && child.GetReferences(1).Length == 0) doc.InstanceDefinitions.Delete(child.Index, true, true);
            }
        }

        /// <summary>A layer by name under a parent, created if missing. An existing layer is used as it is.</summary>
        private static int EnsureLayer(RhinoDoc doc, string name, Guid parentId, System.Drawing.Color colour)
        {
            foreach (Layer layer in doc.Layers)
            {
                if (!layer.IsDeleted && layer.Name == name && layer.ParentLayerId == parentId) return layer.Index;
            }
            if (!ModelComponent.IsValidComponentName(name)) return -1;
            return doc.Layers.Add(new Layer { Name = name, ParentLayerId = parentId, Color = colour });
        }

        private static string UniqueName(RhinoDoc doc, string baseName)
        {
            string name = baseName;
            for (int i = 2; doc.InstanceDefinitions.Find(name) != null; i++) name = $"{baseName} {i}";
            return name;
        }

        private static string Description(HandrailSettings s) =>
            $"Made by {HandrailInfo.Name}: {HandrailStyles.Of(s.Style).Name}, {s.Height:0} mm high. " +
            "Select it and run nbHandrail to change it.";

        /// <summary>A 2 m box mapping on the definition's own objects, so textures have a sensible scale.</summary>
        private static void Map(InstanceDefinition def, double size)
        {
            TextureMapping mapping = TextureMapping.CreateBoxMapping(Plane.WorldXY, new Interval(0, size), new Interval(0, size), new Interval(0, size), true);
            if (mapping == null) return;
            foreach (RhinoObject o in def.GetObjects())
            {
                if (o != null && !(o is InstanceObject)) o.SetTextureMapping(1, mapping, Transform.Identity);
            }
        }

        private static void Delete(RhinoDoc doc, List<InstanceDefinition> defs)
        {
            for (int i = defs.Count - 1; i >= 0; i--) doc.InstanceDefinitions.Delete(defs[i].Index, true, true);
        }
    }
}
