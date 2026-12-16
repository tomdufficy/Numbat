namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>Every name nbHandrail shows to users or keeps in its settings and on its objects.</summary>
    internal static class HandrailInfo
    {
        /// <summary>Name used in command-line messages.</summary>
        public const string Name = "nbHandrail";

        /// <summary>Title bar text: command name and what it does.</summary>
        public const string Title = "nbHandrail – Handrail";

        public const string Copyright = "© 2026 Tom Dufficy";

        /// <summary>Prefix for nbHandrail's per-user plugin settings.</summary>
        public const string SettingsPrefix = "handrail.";

        /// <summary>Id under which the viewport preview registers with <see cref="Numbat.UI.KitPreview"/>.</summary>
        public const string PreviewId = "handrail";

        /// <summary>Prefix of the user strings stored on a baked handrail, so it can be edited later.</summary>
        public const string KeyPrefix = "numbat.handrail.";

        /// <summary>Parent layer of everything nbHandrail bakes.</summary>
        public const string Layer = "nbHandrail";
    }
}
