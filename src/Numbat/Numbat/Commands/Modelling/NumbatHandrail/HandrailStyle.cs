using System;
using System.Collections.Generic;
using System.Linq;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>The handrail styles offered in the picker. The order is the picker's order.</summary>
    internal enum HandrailStyle { Bars, Glass, Tube, Cable, Panel, ZigZag }

    internal enum PostShape { Square, Round }

    internal enum RailShape { None, Box, Round }

    /// <summary>
    /// How an open run ends. Post: an end post at each end. Wall: no end post, the rails run into a wall. WallTabs: the
    /// end post sits a tab length in from the wall and two short tabs fix it to the wall.
    /// </summary>
    internal enum EndStyle { Post, Wall, WallTabs }

    /// <summary>
    /// Where the posts start. Floor: on the floor. Raised: at the floor gap, so the railing floats (optionally on support
    /// feet). Embedded: a set depth below the floor, for cast-in or core-drilled posts.
    /// </summary>
    internal enum PostBase { Floor, Raised, Embedded }

    /// <summary>Names and descriptions of the styles, as shown in the picker and its tips.</summary>
    internal static class HandrailStyles
    {
        public sealed class Info
        {
            public HandrailStyle Style;

            /// <summary>Short id used in settings keys, presets, user strings and thumbnail file names.</summary>
            public string Id;

            public string Name;

            /// <summary>One line for the tile's tip.</summary>
            public string Description;
        }

        public static readonly IReadOnlyList<Info> All = new[]
        {
            new Info { Style = HandrailStyle.Bars, Id = "bars", Name = "Bars", Description = "Posts and rails with vertical bars between them" },
            new Info { Style = HandrailStyle.Glass, Id = "glass", Name = "Glass", Description = "Frameless glass panes in a base channel, with a cap rail" },
            new Info { Style = HandrailStyle.Tube, Id = "tube", Name = "Tube", Description = "Round posts and tube rails with open mid-rails" },
            new Info { Style = HandrailStyle.Cable, Id = "cable", Name = "Cable", Description = "Posts and a flat top rail with horizontal steel cables" },
            new Info { Style = HandrailStyle.Panel, Id = "panel", Name = "Panel", Description = "Posts and a top rail with a framed infill panel in each bay" },
            new Info { Style = HandrailStyle.ZigZag, Id = "zigzag", Name = "Zig-zag", Description = "Posts and rails with a zig-zag of round rods between them" },
        };

        public static Info Of(HandrailStyle style) => All.First(i => i.Style == style);

        public static bool TryParse(string id, out HandrailStyle style)
        {
            Info info = All.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase) ||
                                                string.Equals(i.Style.ToString(), id, StringComparison.OrdinalIgnoreCase));
            style = info?.Style ?? HandrailStyle.Bars;
            return info != null;
        }

        /// <summary>Glass stands in its channel: no posts, so post options don't apply.</summary>
        public static bool HasPosts(HandrailStyle style) => style != HandrailStyle.Glass;

        /// <summary>Styles that can have a separate bottom rail between the posts.</summary>
        public static bool CanHaveBottomRail(HandrailStyle style) =>
            style == HandrailStyle.Bars || style == HandrailStyle.ZigZag || style == HandrailStyle.Panel;
    }
}
