using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Numbat.UI;
using Rhino;
using Rhino.UI;
using OpenFileDialog = Eto.Forms.OpenFileDialog;
using SaveFileDialog = Eto.Forms.SaveFileDialog;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// The nbHandrail window. It stays open while the command runs (semi-modal, so the views can still be turned):
    /// pick a style and press Enter to bake, or open the options first. Each style remembers its own settings;
    /// Reset brings a style back to its defaults, and configurations can be saved as presets for all files.
    /// Baking happens in the command after the window closes, so the handrail is one undo step.
    /// </summary>
    internal sealed class HandrailWindow : KitDialog<bool>
    {
        private const int ContentWidth = 372;

        /// <summary>The eye's place among the header buttons (added third from the right).</summary>
        private const int EyeButton = 2;
        private const string KeyX = HandrailInfo.SettingsPrefix + "window.x";
        private const string KeyY = HandrailInfo.SettingsPrefix + "window.y";

        private readonly RhinoDoc _doc;
        private readonly Func<HandrailPath> _pickPoints, _pickObjects;
        private readonly bool _editing;
        private readonly Dictionary<HandrailStyle, HandrailSettings> _byStyle = new Dictionary<HandrailStyle, HandrailSettings>();
        private readonly HandrailPreviewConduit _conduit = new HandrailPreviewConduit();
        private readonly List<FieldRow> _rows = new List<FieldRow>();
        private readonly KitSections _sections = new KitSections(HandrailInfo.SettingsPrefix + "closed");

        private readonly KitHeaderBar _header;
        private readonly HandrailStylePicker _picker;
        private readonly Label _pathText, _status;
        private readonly KitSection _styleSection, _pathSection, _optionsSection, _detailsSection;
        private readonly StackLayout _content, _optionsStack, _detailsStack;
        private StackLayout _group; // the stack rows being created belong to
        private readonly Scrollable _scroll;
        private readonly KitButton _bake;

        private HandrailSettings _settings;
        private HandrailPath _path;
        private HandrailGeometry _geometry;
        private double _u = 1;
        private string _unit = "mm";
        private bool _loading;

        /// <summary>
        /// The user has chosen a style (clicked a tile, or is editing a baked handrail): the picker is compact, the
        /// options are open and the viewports show the real handrail. Before that, a ghosted stand-in.
        /// </summary>
        private bool _chosen;
        private readonly KitButton _selectButton;

        public HandrailWindow(RhinoDoc doc, HandrailPath path, HandrailSettings start, bool editing,
            Func<HandrailPath> pickPoints, Func<HandrailPath> pickObjects) : base(HandrailInfo.Title)
        {
            _doc = doc;
            _path = path;
            _editing = editing;
            _pickPoints = pickPoints;
            _pickObjects = pickObjects;
            _settings = start;
            _byStyle[start.Style] = start;
            _chosen = editing;
            _u = HandrailSettings.MmToModel(doc);
            _unit = doc.GetUnitSystemName(true, false, true, true);
            Resizable = true;
            int width = (int)(ContentWidth * Kit.Scale);

            // ---- path: the first step
            _pathText = KitForm.Body(string.Empty, width - (int)(16 * Kit.Scale), secondary: true);
            _selectButton = new KitButton("Select curves", ButtonKind.Secondary, KitIcon.Pick)
            {
                Tip = "Pick flat lines or polylines in the model (Enter when done). Each becomes a run; every point gets a post.",
            };
            _selectButton.Click += (s, e) => Repick(_pickObjects);
            var drawButton = new KitButton("Draw", ButtonKind.Secondary)
            {
                Tip = "Click the corners in the viewports: Enter finishes, Close goes all the way round, Undo takes back a point",
            };
            drawButton.Click += (s, e) => Repick(_pickPoints);
            _pathSection = new KitSection(_sections, "path", "Path", KitForm.VStack(8, _pathText, KitForm.HStack(_selectButton, drawButton)));

            // ---- style: large tiles while choosing, a compact strip once chosen
            _picker = new HandrailStylePicker(ContentWidth - 2 * KitSection.Inset, start.Style, compact: _chosen);
            _picker.SelectedChanged += (s, e) => ChooseStyle(_picker.Selected);
            _picker.Picked += (s, e) => OnPicked();
            _picker.LayoutChanged += (s, e) =>
            {
                if (!_picker.Compact) return;
                _optionsSection.SetOpen(true);
                _detailsSection.SetOpen(true);
                Application.Instance.AsyncInvoke(FitHeight);
            };
            _styleSection = new KitSection(_sections, "style", "Style", _picker);

            // ---- options and details
            var reset = new KitButton("Reset", ButtonKind.Ghost, KitIcon.Reset) { Tip = "Put this style's options back to their defaults" };
            reset.Click += (s, e) => ResetStyle(_settings.Style);
            // Each section's stack holds only the rows that apply to the style (hidden items would still take spacing).
            _optionsStack = KitForm.VStack(8);
            _group = _optionsStack;
            OptionRows().ToList();
            _detailsStack = KitForm.VStack(8);
            _group = _detailsStack;
            DetailRows().ToList();
            _optionsSection = new KitSection(_sections, "options", "Options", _optionsStack, reset);
            _detailsSection = new KitSection(_sections, "details", "Details", _detailsStack);

            foreach (KitSection section in new[] { _styleSection, _pathSection, _optionsSection, _detailsSection })
                section.Toggled += (s, e) => Application.Instance.AsyncInvoke(FitHeight);

            // ---- header, footer
            _header = new KitHeaderBar(HandrailInfo.Name)
                .Add(KitIcon.More, "More options", (bar, p) => ShowMainMenu(bar, p))
                .Add(KitIcon.Help, "How to use nbHandrail (F1)", HandrailHelp.Show)
                .Add(KitIcon.Eye, KitPreview.Tip(HandrailInfo.PreviewId, HandrailInfo.Name), () => KitPreview.Toggle(HandrailInfo.PreviewId));
            _header.HelpRequested += (s, e) => HandrailHelp.Show();

            var presets = new KitButton("Presets", ButtonKind.Ghost, KitIcon.ChevronDown) { Tip = "Save this configuration for all your files, or load one" };
            presets.Click += (s, e) => ShowPresetMenu(presets);
            var cancel = new KitButton("Cancel");
            cancel.Click += (s, e) => Close(false);
            _bake = new KitButton(editing ? "Update" : "Bake", ButtonKind.Primary)
            {
                Tip = editing ? "Replace the selected handrail with this one (Enter)" : "Add the handrail to the model (Enter)",
            };
            _bake.Click += (s, e) => Bake();
            AcceptButton = _bake;
            CancelButton = cancel;

            _status = KitForm.Caption(string.Empty, width - (int)(16 * Kit.Scale));
            var footer = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items = { presets, new StackLayoutItem(null, true), cancel, _bake },
            };

            _content = new StackLayout
            {
                Padding = new Padding(12, 12, 12, 8),
                Spacing = 12,
                BackgroundColor = Kit.Colours.Surface,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Items = { _pathSection, _styleSection, _optionsSection, _detailsSection },
            };
            Content = new StackLayout
            {
                BackgroundColor = Kit.Colours.Surface,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Items =
                {
                    _header,
                    new StackLayoutItem(_scroll = new Scrollable { Border = BorderType.None, BackgroundColor = Kit.Colours.Surface, Content = _content }, true),
                    KitForm.Divider(),
                    new Panel { Padding = new Padding(16, 10, 16, 4), BackgroundColor = Kit.Colours.Surface, Content = footer },
                    new Panel { Padding = new Padding(16, 2, 16, 2), BackgroundColor = Kit.Colours.Surface, Content = _status },
                    new Panel { Padding = new Padding(16, 0, 16, 10), BackgroundColor = Kit.Colours.Surface, Content = KitForm.Caption(HandrailInfo.Copyright) },
                },
            };

            // Content, its 12 px padding each side and room for a vertical scrollbar, so it never scrolls sideways.
            MinimumSize = new Size((int)((ContentWidth + 24 + 20) * Kit.Scale), (int)(320 * Kit.Scale));
            ClientSize = new Size(MinimumSize.Width, (int)(760 * Kit.Scale));
            RestoreLocation();

            // Each run starts at the first step that is still open: the path, then the style, then the options.
            bool hasPath = _path != null && !_path.IsEmpty;
            _pathSection.SetOpen(true);
            _styleSection.SetOpen(hasPath || _chosen);
            _optionsSection.SetOpen(_chosen);
            _detailsSection.SetOpen(_chosen);

            KitPreview.Changed += OnPreviewChanged;
            Shown += (s, e) =>
            {
                KitPreview.Opened(HandrailInfo.PreviewId);
                OnPreviewChanged(this, EventArgs.Empty);
                FitHeight();
                // With a path, Enter bakes the highlighted style straight away; without one, Enter starts Select curves.
                if (_path != null && !_path.IsEmpty) _picker.Focus();
                else _selectButton.Focus();
            };
            Closing += (s, e) => SaveLocation();
            Closed += (s, e) =>
            {
                KitPreview.Changed -= OnPreviewChanged;
                KitPreview.Closed(HandrailInfo.PreviewId);
                foreach (HandrailSettings remembered in _byStyle.Values) remembered.Save();
                HandrailSettings.LastStyle = _settings.Style;
                ClearPreview();
            };

            LoadControls();
            Rebuild();
        }

        /// <summary>The settings to bake with (the chosen style's).</summary>
        public HandrailSettings Settings => _settings;

        public HandrailPath Path => _path;

        /// <summary>The geometry shown in the preview, built from <see cref="Settings"/> and <see cref="Path"/>.</summary>
        public HandrailGeometry Geometry => _geometry;

        /// <summary>Turns the viewport preview off. Safe to call more than once.</summary>
        public void ClearPreview()
        {
            _conduit.Enabled = false;
            _conduit.Set(null);
            _doc.Views.Redraw();
        }

        // ---- choosing ---------------------------------------------------------------------------------

        private void ChooseStyle(HandrailStyle style)
        {
            if (style == _settings.Style) return;
            if (!_byStyle.TryGetValue(style, out HandrailSettings s))
            {
                s = HandrailSettings.Load(style);
                _byStyle[style] = s;
            }
            s.ShowDimensions = _settings.ShowDimensions;
            _settings = s;
            if (_picker.Selected != style) _picker.Selected = style;
            LoadControls();
            Rebuild();
        }

        private void Apply(HandrailSettings settings)
        {
            settings = settings.Clone();
            settings.ShowDimensions = _settings.ShowDimensions;
            _byStyle[settings.Style] = settings;
            _settings = settings;
            _picker.Selected = settings.Style;
            LoadControls();
            Rebuild();
        }

        private void ResetStyle(HandrailStyle style)
        {
            HandrailSettings.Forget(style);
            HandrailSettings fresh = HandrailSettings.Defaults(style);
            fresh.ShowDimensions = _settings.ShowDimensions;
            _byStyle[style] = fresh;
            if (style == _settings.Style)
            {
                _settings = fresh;
                LoadControls();
                Rebuild();
            }
        }

        /// <summary>A tile was clicked: the choice is made, so the tiles shrink and the options open.</summary>
        private void OnPicked()
        {
            if (_chosen) return;
            _chosen = true;
            _picker.Compact = true; // the options open when the tiles have slid up (LayoutChanged)
            Rebuild();
        }

        private void Repick(Func<HandrailPath> pick)
        {
            bool first = _path == null || _path.IsEmpty;
            // Hides the window while the user picks in the viewports, then brings it back.
            this.PushPickButton((s, e) =>
            {
                HandrailPath p = pick();
                if (p != null && !p.IsEmpty) _path = p;
            });
            Rebuild();
            if (first && _path != null && !_path.IsEmpty)
            {
                _styleSection.SetOpen(true); // next step: choose a style
                Application.Instance.AsyncInvoke(FitHeight);
                _picker.Focus();
            }
        }

        private void Bake()
        {
            if (_geometry == null || _geometry.IsEmpty) return;
            Close(true);
        }

        // ---- building and the preview -----------------------------------------------------------------

        private void Rebuild()
        {
            if (_loading) return;
            _settings.Clamp();
            if (_path == null || _path.IsEmpty)
            {
                _geometry = null;
                _conduit.Set(null);
            }
            else
            {
                try
                {
                    // Built even before a style is clicked, so Enter can bake the highlighted one straight away.
                    _geometry = HandrailBuilder.Build(_path, _settings, _u, _doc.ModelAbsoluteTolerance, _unit);
                }
                catch (Exception ex)
                {
                    _geometry = new HandrailGeometry();
                    _geometry.Notes.Add("Could not build the handrail: " + ex.Message);
                }
                if (_chosen) _conduit.Set(_geometry);
                else _conduit.SetGhost(_path, _settings, _u);
            }
            _conduit.Enabled = KitPreview.IsShown(HandrailInfo.PreviewId);
            _doc.Views.Redraw();
            UpdateVisibility();
            UpdateTexts();
        }

        private void OnPreviewChanged(object sender, EventArgs e)
        {
            _conduit.Enabled = KitPreview.IsShown(HandrailInfo.PreviewId);
            _doc.Views.Redraw();
            _header.SetIcon(EyeButton, KitPreview.IsShown(HandrailInfo.PreviewId) ? KitIcon.Eye : KitIcon.EyeClosed,
                KitPreview.Tip(HandrailInfo.PreviewId, HandrailInfo.Name));
        }

        private void UpdateTexts()
        {
            int runs = _path?.Runs.Count ?? 0;
            int corners = _path?.Runs.Sum(r => Math.Max(0, r.Nodes.Count - (r.Closed ? 0 : 2))) ?? 0;
            bool anyClosed = _path?.Runs.Any(r => r.Closed) ?? false;
            _pathText.Text = runs == 0
                ? "Select the lines or polylines to follow, or draw the path by clicking its corners."
                : $"{runs} run{(runs == 1 ? "" : "s")}{(anyClosed ? " (closed)" : "")} · {Len(_path.Length)} · {corners} corner{(corners == 1 ? "" : "s")}";
            _pathSection.Count = runs > 1 ? runs.ToString() : null;

            KitPalette c = Kit.Colours;
            if (_geometry == null || _geometry.IsEmpty)
            {
                _status.Text = runs == 0 ? "No path yet" : _geometry?.Notes.FirstOrDefault() ?? "Nothing to bake: the path is too short";
                _status.TextColor = runs == 0 ? c.Text3 : c.Warn;
                _status.ToolTip = null;
                _bake.Enabled = false;
                return;
            }
            _bake.Enabled = true;
            string what = HandrailStyles.HasPosts(_settings.Style) ? $"{_geometry.Posts} posts · {_geometry.Bays} bays" : $"{_geometry.Bays} panes";
            if (_geometry.Notes.Count > 0)
            {
                _status.Text = $"{what} · {_geometry.Notes.Count} warning{(_geometry.Notes.Count == 1 ? "" : "s")}";
                _status.TextColor = c.Warn;
                _status.ToolTip = string.Join("\n", _geometry.Notes);
            }
            else
            {
                _status.Text = $"{what} · {Len(_geometry.Length)}";
                _status.TextColor = c.Text3;
                _status.ToolTip = null;
            }
        }

        private string Len(double model)
        {
            int decimals = Math.Max(0, Math.Min(6, (int)Math.Ceiling(-Math.Log10(_u * 10) - 1e-9)));
            return model.ToString("F" + decimals) + " " + _unit;
        }

        // ---- rows ---------------------------------------------------------------------------------------

        /// <summary>One row of the options: its control(s), how it reads and writes the settings, when it shows.</summary>
        private sealed class FieldRow
        {
            public Control Row;
            public StackLayout Group;
            public Func<HandrailSettings, bool> Visible = s => true;
            public Action<HandrailSettings> Load;
        }

        private IEnumerable<Control> OptionRows()
        {
            yield return Length("Height", "Top of the handrail above the floor", s => s.Height, (s, v) => s.Height = v);
            yield return Length("Post spacing", "Largest distance between posts, centre to centre. Each straight stretch gets equal bays no longer than this.",
                s => s.Spacing, (s, v) => s.Spacing = v, s => s.Style != HandrailStyle.Glass);
            yield return Length("Pane width", "Largest width of a glass pane. Each straight stretch gets equal panes no wider than this.",
                s => s.Spacing, (s, v) => s.Spacing = v, s => s.Style == HandrailStyle.Glass);
            yield return Length("Bar gap", "Largest clear gap between bars (building codes often ask for 120 mm or less)",
                s => s.BarGap, (s, v) => s.BarGap = v, s => s.Style == HandrailStyle.Bars);
            yield return Length("Glass", "Thickness of the glass panes",
                s => s.GlassThickness, (s, v) => s.GlassThickness = v, s => s.Style == HandrailStyle.Glass);
            yield return Choice("Mid-rails", "How many rails run between the posts below the top rail",
                new[] { "0", "1", "2", "3", "4" }, s => Math.Min(4, s.MidRails), (s, i) => s.MidRails = i, s => s.Style == HandrailStyle.Tube);
            yield return Length("Cable gap", "Largest clear gap between cables",
                s => s.CableGap, (s, v) => s.CableGap = v, s => s.Style == HandrailStyle.Cable);
            yield return Length("Frame", "Width of the panel frame",
                s => s.FrameWidth, (s, v) => s.FrameWidth = v, s => s.Style == HandrailStyle.Panel);
            yield return Length("Rod pitch", "Distance along the handrail for each diagonal of the zig-zag",
                s => s.RodPitch, (s, v) => s.RodPitch = v, s => s.Style == HandrailStyle.ZigZag);
        }

        private IEnumerable<Control> DetailRows()
        {
            Func<HandrailSettings, bool> posts = s => HandrailStyles.HasPosts(s.Style);
            yield return Choice("Posts", "Square or round posts", new[] { "Square", "Round" },
                s => (int)s.PostShape, (s, i) => s.PostShape = (PostShape)i, posts);
            yield return Length("Post size", "Square posts: side. Round posts: diameter.", s => s.PostSize, (s, v) => s.PostSize = v, posts);
            yield return Choice("Top rail", "The rail on top (on glass: the cap)", new[] { "None", "Box", "Round" },
                s => (int)s.TopRail, (s, i) => s.TopRail = (RailShape)i);
            yield return Length("Rail width", "Width of the box top rail", s => s.TopRailWidth, (s, v) => s.TopRailWidth = v, s => s.TopRail == RailShape.Box);
            yield return Length("Rail height", "Height of the box top rail", s => s.TopRailHeight, (s, v) => s.TopRailHeight = v, s => s.TopRail == RailShape.Box);
            yield return Length("Rail diameter", "Diameter of the round top rail", s => s.TopRailDiameter, (s, v) => s.TopRailDiameter = v, s => s.TopRail == RailShape.Round);
            yield return Switch("Bottom rail", "A rail between the posts, the floor gap above the floor, carrying the infill",
                s => s.BottomRail, (s, v) => s.BottomRail = v, s => HandrailStyles.CanHaveBottomRail(s.Style));
            yield return Length("Bottom width", "Width of the bottom rail", s => s.BottomRailWidth, (s, v) => s.BottomRailWidth = v,
                s => s.BottomRail && HandrailStyles.CanHaveBottomRail(s.Style));
            yield return Length("Bottom height", "Height of the bottom rail", s => s.BottomRailHeight, (s, v) => s.BottomRailHeight = v,
                s => s.BottomRail && HandrailStyles.CanHaveBottomRail(s.Style));
            yield return Length("Floor gap", "Clear space between the floor and the lowest bar, rail, cable or panel",
                s => s.FloorGap, (s, v) => s.FloorGap = v, s => s.Style != HandrailStyle.Glass);
            yield return Length("Bar size", "Side of the square bars", s => s.BarSize, (s, v) => s.BarSize = v, s => s.Style == HandrailStyle.Bars);
            yield return Length("Pane gap", "Joint between neighbouring panes", s => s.PaneGap, (s, v) => s.PaneGap = v, s => s.Style == HandrailStyle.Glass);
            yield return Length("Channel width", "Width of the base channel the glass stands in", s => s.ChannelWidth, (s, v) => s.ChannelWidth = v, s => s.Style == HandrailStyle.Glass);
            yield return Length("Channel height", "Height of the base channel", s => s.ChannelHeight, (s, v) => s.ChannelHeight = v, s => s.Style == HandrailStyle.Glass);
            yield return Length("Mid-rail size", "Diameter of the mid-rails", s => s.MidRailDiameter, (s, v) => s.MidRailDiameter = v, s => s.Style == HandrailStyle.Tube);
            yield return Length("Cable size", "Diameter of the cables", s => s.CableDiameter, (s, v) => s.CableDiameter = v, s => s.Style == HandrailStyle.Cable);
            yield return Length("Frame depth", "Depth of the panel frame, across the handrail", s => s.FrameDepth, (s, v) => s.FrameDepth = v, s => s.Style == HandrailStyle.Panel);
            yield return Length("Sheet", "Thickness of the infill sheet", s => s.SheetThickness, (s, v) => s.SheetThickness = v, s => s.Style == HandrailStyle.Panel);
            yield return Length("Side gap", "Clear space between a panel and the posts (bridged by clips)", s => s.PanelSideGap, (s, v) => s.PanelSideGap = v, s => s.Style == HandrailStyle.Panel);
            yield return Length("Top gap", "Clear space between a panel and the top rail", s => s.PanelTopGap, (s, v) => s.PanelTopGap = v, s => s.Style == HandrailStyle.Panel);
            yield return Switch("Mitred frame", "Four mitred frame members (off: one solid frame)", s => s.MitredFrame, (s, v) => s.MitredFrame = v, s => s.Style == HandrailStyle.Panel);
            yield return Length("Rod size", "Diameter of the zig-zag rods", s => s.RodDiameter, (s, v) => s.RodDiameter = v, s => s.Style == HandrailStyle.ZigZag);
            yield return Choice("Ends", "How an open run meets the building. Post: an end post. Wall: no end post, the rails run into the wall. " +
                                        "Wall tabs: the end post sits a tab length in from the wall, with two tabs fixing it to the wall.",
                new[] { "Post", "Wall", "Wall tabs" }, s => (int)s.Ends, (s, i) => s.Ends = (EndStyle)i, posts);
            yield return Length("Tab length", "From the wall to the centre of the end post", s => s.TabLength, (s, v) => s.TabLength = v,
                s => HandrailStyles.HasPosts(s.Style) && s.Ends == EndStyle.WallTabs);
            yield return Length("Tab size", "Side of the square wall tabs", s => s.TabSize, (s, v) => s.TabSize = v,
                s => HandrailStyles.HasPosts(s.Style) && s.Ends == EndStyle.WallTabs);
            yield return Choice("Post base", "Floor: posts stand on the floor. Raised: the railing floats at the floor gap. " +
                                             "Embedded: posts continue below the floor, for cast-in or core-drilled fixing.",
                new[] { "Floor", "Raised", "Embedded" }, s => (int)s.PostBase, (s, i) => s.PostBase = (PostBase)i, posts);
            yield return Switch("Support feet", "A foot with a base plate under each post, down to the floor",
                s => s.SupportFeet, (s, v) => s.SupportFeet = v, s => HandrailStyles.HasPosts(s.Style) && s.PostBase == PostBase.Raised);
            yield return Length("Embed depth", "How far the posts continue below the floor", s => s.EmbedDepth, (s, v) => s.EmbedDepth = v,
                s => HandrailStyles.HasPosts(s.Style) && s.PostBase == PostBase.Embedded);
        }

        private Control Row(string label, string tip, Control control, Control after = null)
        {
            Label l = KitForm.Label(label);
            l.Width = (int)(Kit.LabelColumn * Kit.Scale);
            l.ToolTip = tip;
            control.ToolTip = tip;
            var row = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8, VerticalContentAlignment = VerticalAlignment.Center };
            row.Items.Add(l);
            row.Items.Add(control);
            if (after != null) row.Items.Add(after);
            return row;
        }

        /// <summary>A length in the model's units; stored in mm.</summary>
        private Control Length(string label, string tip, Func<HandrailSettings, double> get, Action<HandrailSettings, double> set,
            Func<HandrailSettings, bool> visible = null)
        {
            int decimals = _u < 0.01 ? 3 : _u < 1 ? 1 : 0;
            var stepper = new NumericStepper
            {
                MinValue = 0,
                DecimalPlaces = decimals,
                MaximumDecimalPlaces = Math.Max(3, decimals),
                Increment = 10 * _u, // 10 mm in the model's units
                Width = (int)(84 * Kit.Scale),
            };
            stepper.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                set(_settings, stepper.Value / _u);
                Rebuild();
            };
            var field = new FieldRow
            {
                Group = _group,
                Row = Row(label, tip, stepper, KitForm.Caption(_unit)),
                Load = s => stepper.Value = Math.Round(get(s) * _u, decimals + 3),
            };
            if (visible != null) field.Visible = visible;
            _rows.Add(field);
            return field.Row;
        }

        private Control Choice(string label, string tip, string[] options, Func<HandrailSettings, int> get, Action<HandrailSettings, int> set,
            Func<HandrailSettings, bool> visible = null)
        {
            var seg = new KitSegmented(options, 0);
            seg.SelectedIndexChanged += (s, e) =>
            {
                if (_loading) return;
                set(_settings, seg.SelectedIndex);
                Rebuild();
            };
            var field = new FieldRow { Group = _group, Row = Row(label, tip, seg), Load = s => seg.SelectedIndex = get(s) };
            if (visible != null) field.Visible = visible;
            _rows.Add(field);
            return field.Row;
        }

        private Control Switch(string label, string tip, Func<HandrailSettings, bool> get, Action<HandrailSettings, bool> set,
            Func<HandrailSettings, bool> visible = null)
        {
            var sw = new KitSwitch(string.Empty);
            sw.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                set(_settings, sw.Checked);
                Rebuild();
            };
            var field = new FieldRow { Group = _group, Row = Row(label, tip, sw), Load = s => sw.Checked = get(s) };
            if (visible != null) field.Visible = visible;
            _rows.Add(field);
            return field.Row;
        }

        private void LoadControls()
        {
            _loading = true;
            try
            {
                foreach (FieldRow r in _rows) r.Load(_settings);
            }
            finally
            {
                _loading = false;
            }
        }

        private void UpdateVisibility()
        {
            bool changed = false;
            foreach (StackLayout group in new[] { _optionsStack, _detailsStack })
            {
                List<Control> wanted = _rows.Where(r => r.Group == group && r.Visible(_settings)).Select(r => r.Row).ToList();
                if (wanted.SequenceEqual(group.Items.Select(i => i.Control))) continue;
                group.Items.Clear();
                foreach (Control c in wanted) group.Items.Add(c);
                changed = true;
            }
            if (changed && Loaded) Application.Instance.AsyncInvoke(FitHeight);
        }

        // ---- menus --------------------------------------------------------------------------------------

        private void ShowMainMenu(Control owner, PointF location)
        {
            var menu = new ContextMenu();
            var help = new ButtonMenuItem { Text = "How to use nbHandrail" };
            help.Click += (s, e) => HandrailHelp.Show();
            menu.Items.Add(help);
            menu.Items.Add(new SeparatorMenuItem());
            var dims = new CheckMenuItem { Text = "Show dimensions", Checked = _settings.ShowDimensions };
            dims.Click += (s, e) =>
            {
                _settings.ShowDimensions = !_settings.ShowDimensions;
                Rebuild();
            };
            menu.Items.Add(dims);
            menu.Items.Add(new SeparatorMenuItem());
            var reset = new ButtonMenuItem { Text = $"Reset {HandrailStyles.Of(_settings.Style).Name} to defaults" };
            reset.Click += (s, e) => ResetStyle(_settings.Style);
            menu.Items.Add(reset);
            var resetAll = new ButtonMenuItem { Text = "Reset all styles to defaults" };
            resetAll.Click += (s, e) =>
            {
                foreach (HandrailStyles.Info i in HandrailStyles.All) ResetStyle(i.Style);
            };
            menu.Items.Add(resetAll);
            menu.Items.Add(new SeparatorMenuItem());
            Display.AddMenuItems(menu, () => RhinoApp.WriteLine($"{HandrailInfo.Name}: the new interface size applies the next time the window opens."));
            menu.Show(owner, location);
        }

        private void ShowPresetMenu(Control owner)
        {
            var menu = new ContextMenu();
            List<HandrailPresets.Preset> all = HandrailPresets.All();
            if (all.Count == 0) menu.Items.Add(new ButtonMenuItem { Text = "No presets saved yet", Enabled = false });
            foreach (HandrailPresets.Preset p in all)
            {
                var item = new ButtonMenuItem { Text = $"{p.Name}  ({HandrailStyles.Of(p.Settings.Style).Name})" };
                item.Click += (s, e) => Apply(p.Settings);
                menu.Items.Add(item);
            }
            menu.Items.Add(new SeparatorMenuItem());
            var save = new ButtonMenuItem { Text = "Save as preset…" };
            save.Click += (s, e) => SavePreset();
            menu.Items.Add(save);
            if (all.Count > 0)
            {
                var delete = new SubMenuItem { Text = "Delete preset" };
                foreach (HandrailPresets.Preset p in all)
                {
                    var item = new ButtonMenuItem { Text = p.Name };
                    item.Click += (s, e) =>
                    {
                        if (MessageBox.Show(this, $"Delete the preset \"{p.Name}\"? This can't be undone.", HandrailInfo.Title,
                                MessageBoxButtons.YesNo, MessageBoxType.Question) == DialogResult.Yes)
                            HandrailPresets.Delete(p);
                    };
                    delete.Items.Add(item);
                }
                menu.Items.Add(delete);
            }
            menu.Items.Add(new SeparatorMenuItem());
            var import = new ButtonMenuItem { Text = "Import…" };
            import.Click += (s, e) => ImportPreset();
            menu.Items.Add(import);
            var export = new ButtonMenuItem { Text = "Export current…" };
            export.Click += (s, e) => ExportPreset();
            menu.Items.Add(export);
            var folder = new ButtonMenuItem { Text = "Open presets folder" };
            folder.Click += (s, e) => OpenFolder();
            menu.Items.Add(folder);
            menu.Show(owner, new PointF(0, owner.Height));
        }

        private void SavePreset()
        {
            string name = PresetNameDialog.Ask(this, HandrailStyles.Of(_settings.Style).Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            if (HandrailPresets.Exists(name) && MessageBox.Show(this, $"A preset called \"{name}\" already exists. Replace it?", HandrailInfo.Title,
                    MessageBoxButtons.YesNo, MessageBoxType.Question) != DialogResult.Yes)
                return;
            try
            {
                HandrailPresets.Save(name, _settings);
                RhinoApp.WriteLine($"{HandrailInfo.Name}: saved the preset \"{name}\".");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save the preset: " + ex.Message, HandrailInfo.Title, MessageBoxType.Error);
            }
        }

        private void ImportPreset()
        {
            var dialog = new OpenFileDialog { Title = "Import handrail preset", MultiSelect = false };
            dialog.Filters.Add(new FileFilter("nbHandrail preset", HandrailPresets.Extension));
            if (dialog.ShowDialog(this) != DialogResult.Ok) return;
            HandrailPresets.Preset p = HandrailPresets.Import(dialog.FileName);
            if (p == null)
            {
                MessageBox.Show(this, "That file isn't an nbHandrail preset.", HandrailInfo.Title, MessageBoxType.Warning);
                return;
            }
            Apply(p.Settings);
            RhinoApp.WriteLine($"{HandrailInfo.Name}: imported the preset \"{p.Name}\".");
        }

        private void ExportPreset()
        {
            string name = HandrailStyles.Of(_settings.Style).Name;
            var dialog = new SaveFileDialog { Title = "Export handrail preset", FileName = $"nbHandrail {name}{HandrailPresets.Extension}" };
            dialog.Filters.Add(new FileFilter("nbHandrail preset", HandrailPresets.Extension));
            if (dialog.ShowDialog(this) != DialogResult.Ok) return;
            try
            {
                HandrailPresets.Write(dialog.FileName, System.IO.Path.GetFileNameWithoutExtension(dialog.FileName), _settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not export the preset: " + ex.Message, HandrailInfo.Title, MessageBoxType.Error);
            }
        }

        private static void OpenFolder()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(HandrailPresets.Folder) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine($"{HandrailInfo.Name}: could not open the presets folder ({ex.Message}). It is {HandrailPresets.Folder}");
            }
        }

        // ---- size and place ---------------------------------------------------------------------------

        /// <summary>Just tall enough for the content, as far as the screen allows; the content scrolls beyond that.</summary>
        private void FitHeight()
        {
            if (!Loaded || _scroll.ClientSize.Height <= 0) return;
            UpdateLayout();
            float content = _content.GetPreferredSize(new SizeF(_scroll.ClientSize.Width, float.PositiveInfinity)).Height;
            int wanted = ClientSize.Height + (int)Math.Ceiling(content) - _scroll.ClientSize.Height;
            RectangleF area = (Screen ?? Screen.PrimaryScreen).WorkingArea;
            int room = (int)(area.Bottom - Math.Max(area.Top, Location.Y) - 48 * Kit.Scale);
            int height = Math.Max(MinimumSize.Height, Math.Min(wanted, Math.Max(room, MinimumSize.Height)));
            if (height != ClientSize.Height) ClientSize = new Size(ClientSize.Width, height);
        }

        private void RestoreLocation()
        {
            var s = NumbatPlugin.Instance.Settings;
            int x = s.GetInteger(KeyX, int.MinValue), y = s.GetInteger(KeyY, int.MinValue);
            if (x != int.MinValue && y != int.MinValue && Screen.Screens.Any(sc => sc.WorkingArea.Contains(new PointF(x + 40, y + 10))))
                Location = new Point(x, y);
        }

        private void SaveLocation()
        {
            var s = NumbatPlugin.Instance.Settings;
            s.SetInteger(KeyX, Location.X);
            s.SetInteger(KeyY, Location.Y);
        }
    }

    /// <summary>Asks for a preset name.</summary>
    internal sealed class PresetNameDialog : KitDialog<string>
    {
        private PresetNameDialog(string suggestion) : base("nbHandrail – Save preset")
        {
            var box = new TextBox { Text = suggestion, Width = (int)(240 * Kit.Scale) };
            (KitButton ok, KitButton cancel) = StandardButtons("Save");
            ok.Click += (s, e) => Close(box.Text?.Trim());
            cancel.Click += (s, e) => Close(null);
            SetContent(KitForm.Rows(KitForm.Row("Name", box)), new Control[] { cancel, ok });
            Shown += (s, e) =>
            {
                box.Focus();
                box.SelectAll();
            };
        }

        public static string Ask(Window owner, string suggestion) => new PresetNameDialog(suggestion).ShowModal(owner);
    }

    /// <summary>Shows docs/nbHandrail.md in the kit's guide window.</summary>
    internal static class HandrailHelp
    {
        public static void Show() => KitHelpWindow.Show($"{HandrailInfo.Title} · Guide", "nbHandrail.md", HandrailInfo.Copyright);
    }
}
