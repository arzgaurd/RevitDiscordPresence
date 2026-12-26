using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RevitDiscordPresence.RevitIcons
{
    /// <summary>One Revit icon the add-in can show on Discord.</summary>
    internal sealed class IconEntry
    {
        public IconEntry(string key, string commands, string texts = "", string words = "", string? legacy = null)
        {
            Key = key;
            Commands = Split(commands);
            Texts = Split(texts);
            Words = Split(words).Select(IconCatalog.Normalize).ToArray();
            Legacy = legacy;
        }

        public string Key { get; }

        /// <summary>PostableCommand names whose ribbon button carries this icon, best first.</summary>
        public string[] Commands { get; }

        /// <summary>Ribbon button captions to try when no command matches.</summary>
        public string[] Texts { get; }

        /// <summary>Words in a contextual tab title or category name that mean this icon.</summary>
        public string[] Words { get; }

        /// <summary>The hand-drawn asset to use while Revit's own icons are off.</summary>
        public string? Legacy { get; }

        private static string[] Split(string s) =>
            s.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>
    /// Which Revit icon stands for which tool, category or view. <see cref="IconExporter"/> uses the command
    /// names to find the picture on Revit's ribbon; <see cref="Match"/> turns "Place Wall" or "Walls" into a key.
    /// </summary>
    internal static class IconCatalog
    {
        /// <summary>Discord asset names are this plus the key, so they can't clash with the hand-drawn set.</summary>
        public const string AssetPrefix = "rvt_";

        /// <summary>The Revit program icon, full size and shrunk to fit Discord's round corner badge.</summary>
        public const string Logo = "logo";
        public const string LogoBadge = "logo_badge";

        /// <summary>Shown for tools and selections that have no icon of their own.</summary>
        public const string Modify = "modify";

        public static readonly IconEntry[] Entries =
        {
            // Views
            new IconEntry("floor_plan", "FloorPlan", "Floor Plan|Plan Views", legacy: "view_plan"),
            new IconEntry("structural_plan", "StructuralPlan", "Structural Plan", legacy: "view_plan"),
            new IconEntry("area_plan", "AreaPlan", "Area Plan", legacy: "view_plan"),
            new IconEntry("ceiling_plan", "ReflectedCeilingPlan", "Reflected Ceiling Plan", legacy: "view_rcp"),
            new IconEntry("view_3d", "Default3DView", "Default 3D View|3D View", legacy: "view_3d"),
            new IconEntry("camera", "Camera", "Camera", "camera", "view_3d"),
            new IconEntry("walkthrough", "Walkthrough", "Walkthrough", "walkthrough", "view_3d"),
            new IconEntry("render", "Render", "Render", legacy: "view_3d"),
            new IconEntry("section", "Section", "Section", "section", "view_section"),
            new IconEntry("callout", "Callout", "Callout", "callout", "view_section"),
            new IconEntry("elevation", "BuildingElevation", "Elevation", "elevation", "view_elevation"),
            new IconEntry("sheet", "NewSheet", "Sheet", "sheet|title block", "view_sheet"),
            new IconEntry("schedule", "ScheduleOrQuantities", "Schedule/Quantities|Schedules", "schedule|schedule graphic", "view_schedule"),
            new IconEntry("drafting_view", "DraftingView", "Drafting View", legacy: "view_drafting"),
            new IconEntry("legend", "Legend", "Legend|Legends", "legend|legend component", "view_legend"),
            new IconEntry("place_view", "PlaceView", "Place View", "viewport"),

            // Architecture
            new IconEntry("wall", "ArchitecturalWall|StructuralWall", "Wall: Architectural|Wall", "wall|wall sweep|wall reveal"),
            new IconEntry("door", "Door", "Door", "door"),
            new IconEntry("window", "Window", "Window", "window"),
            new IconEntry("component", "PlaceAComponent", "Place a Component|Component",
                "component|generic model|furniture|furniture system|casework|specialty equipment|planting|entourage"),
            new IconEntry("model_in_place", "ModelInPlace", "Model In-Place", "in-place model"),
            new IconEntry("column", "ArchitecturalColumn", "Column: Architectural|Column", "column"),
            new IconEntry("structural_column", "StructuralColumn", "Structural Column|Column", "structural column"),
            new IconEntry("roof", "RoofByFootprint|RoofByExtrusion", "Roof by Footprint|Roof", "roof|fascia|gutter|roof soffit"),
            new IconEntry("ceiling", "AutomaticCeiling", "Ceiling|Automatic Ceiling", "ceiling"),
            new IconEntry("floor", "ArchitecturalFloor|StructuralFloor", "Floor: Architectural|Floor", "floor|slab edge"),
            new IconEntry("curtain_system", "CurtainSystemByFace", "Curtain System", "curtain system|curtain panel|curtain wall"),
            new IconEntry("curtain_grid", "CurtainGrid", "Curtain Grid", "curtain grid|curtain wall grid"),
            new IconEntry("mullion", "CurtainWallMullion", "Mullion", "mullion"),
            new IconEntry("railing", "Railing", "Railing", "railing|top rail|handrail|baluster"),
            new IconEntry("ramp", "Ramp", "Ramp", "ramp"),
            new IconEntry("stair", "Stair", "Stair", "stair|stair run|run|landing"),
            new IconEntry("opening", "ShaftOpening|WallOpening|VerticalOpening|OpeningByFace", "Shaft|Shaft Opening|Wall Opening", "opening|shaft"),
            new IconEntry("room", "Room", "Room", "room"),
            new IconEntry("room_separator", "RoomSeparator", "Room Separator", "room separator|room separation"),
            new IconEntry("area", "Area", "Area", "area"),
            new IconEntry("area_boundary", "AreaBoundary", "Area Boundary", "area boundary"),
            new IconEntry("space", "Space", "Space", "space"),
            new IconEntry("level", "Level", "Level", "level"),
            new IconEntry("grid", "Grid", "Grid", "grid|multi-segmented grid"),
            new IconEntry("reference_plane", "ReferencePlane", "Reference Plane|Ref Plane", "reference plane"),
            new IconEntry("model_line", "ModelLine", "Model Line", "line|model line"),
            new IconEntry("model_text", "ModelText", "Model Text", "model text"),
            new IconEntry("group", "CreateGroup", "Create Group|Model Group", "group"),
            new IconEntry("assembly", "CreateAssembly", "Create Assembly", "assembly"),
            new IconEntry("part", "CreateParts", "Create Parts", "part"),
            new IconEntry("mass", "InPlaceMass|PlaceMass", "In-Place Mass|Place Mass", "mass"),
            new IconEntry("toposolid", "Toposolid", "Toposolid", "toposolid|topography"),
            new IconEntry("site_component", "SiteComponent", "Site Component", "site|site component"),
            new IconEntry("parking", "ParkingComponent", "Parking Component", "parking|parking component"),
            new IconEntry("property_line", "PropertyLine", "Property Line", "property line"),

            // Structure
            new IconEntry("beam", "Beam", "Beam", "beam|structural framing|framing"),
            new IconEntry("beam_system", "AutomaticBeamSystem", "Beam System", "beam system"),
            new IconEntry("brace", "Brace", "Brace", "brace"),
            new IconEntry("truss", "StructuralTrusses", "Truss", "truss"),
            new IconEntry("foundation", "Isolated", "Isolated|Structural Foundation: Isolated", "foundation|structural foundation|isolated foundation"),
            new IconEntry("foundation_wall", "Wall", "Structural Foundation: Wall", "wall foundation"),
            new IconEntry("foundation_slab", "Slab", "Structural Foundation: Slab", "foundation slab"),
            new IconEntry("rebar", "ShapeDrivenRebar|PathFreeFormRebar", "Rebar", "rebar|reinforcement"),
            new IconEntry("area_reinforcement", "StructuralAreaReinforcement", "Structural Area Reinforcement|Area Reinforcement", "area reinforcement"),
            new IconEntry("path_reinforcement", "StructuralPathReinforcement", "Structural Path Reinforcement|Path Reinforcement", "path reinforcement"),
            new IconEntry("fabric", "StructuralFabricArea", "Fabric Area", "fabric|fabric area|fabric sheet|fabric reinforcement"),
            new IconEntry("connection", "StructuralConnection", "Connection", "connection"),

            // Systems
            new IconEntry("duct", "Duct", "Duct", "duct"),
            new IconEntry("flex_duct", "FlexDuct", "Flex Duct", "flex duct"),
            new IconEntry("duct_fitting", "DuctFitting", "Duct Fitting", "duct fitting"),
            new IconEntry("duct_accessory", "DuctAccessory", "Duct Accessory", "duct accessory"),
            new IconEntry("air_terminal", "AirTerminal", "Air Terminal", "air terminal"),
            new IconEntry("mechanical_equipment", "MechanicalEquipment", "Mechanical Equipment", "mechanical equipment"),
            new IconEntry("pipe", "Pipe", "Pipe", "pipe"),
            new IconEntry("flex_pipe", "FlexPipe", "Flex Pipe", "flex pipe"),
            new IconEntry("pipe_fitting", "PipeFitting", "Pipe Fitting", "pipe fitting"),
            new IconEntry("pipe_accessory", "PipeAccessory", "Pipe Accessory", "pipe accessory"),
            new IconEntry("plumbing_fixture", "PlumbingFixture", "Plumbing Fixture", "plumbing fixture"),
            new IconEntry("plumbing_equipment", "PlumbingEquipment", "Plumbing Equipment", "plumbing equipment"),
            new IconEntry("sprinkler", "Sprinkler", "Sprinkler", "sprinkler"),
            new IconEntry("cable_tray", "CableTray", "Cable Tray", "cable tray"),
            new IconEntry("cable_tray_fitting", "CableTrayFitting", "Cable Tray Fitting", "cable tray fitting"),
            new IconEntry("conduit", "Conduit", "Conduit", "conduit"),
            new IconEntry("conduit_fitting", "ConduitFitting", "Conduit Fitting", "conduit fitting"),
            new IconEntry("wire", "ArcWire|ChamferedWire|SplineWire", "Arc Wire|Wire", "wire"),
            new IconEntry("electrical_equipment", "ElectricalEquipment", "Electrical Equipment", "electrical equipment"),
            new IconEntry("electrical_fixture", "ElectricalFixture", "Electrical Fixture|Device", "electrical fixture|device"),
            new IconEntry("lighting_fixture", "LightingFixture", "Lighting Fixture", "lighting fixture"),

            // Annotate
            new IconEntry("dimension", "AlignedDimension|LinearDimension", "Aligned|Aligned Dimension", "dimension"),
            new IconEntry("spot_elevation", "SpotElevation", "Spot Elevation", "spot elevation"),
            new IconEntry("spot_coordinate", "SpotCoordinate", "Spot Coordinate", "spot coordinate"),
            new IconEntry("spot_slope", "SpotSlope", "Spot Slope", "spot slope"),
            new IconEntry("text", "Text", "Text", "text|text note"),
            new IconEntry("tag", "TagByCategory", "Tag by Category", "tag"),
            new IconEntry("room_tag", "RoomTag", "Tag Room|Room Tag", "room tag"),
            new IconEntry("area_tag", "AreaTag", "Tag Area|Area Tag", "area tag"),
            new IconEntry("keynote", "ElementKeynote", "Element Keynote|Keynote", "keynote"),
            new IconEntry("detail_line", "DetailLine", "Detail Line", "detail line"),
            new IconEntry("detail_component", "DetailComponent", "Detail Component", "detail component|detail item"),
            new IconEntry("filled_region", "FilledRegion", "Filled Region", "filled region|region"),
            new IconEntry("masking_region", "MaskingRegion", "Masking Region", "masking region"),
            new IconEntry("revision_cloud", "RevisionCloud", "Revision Cloud", "revision cloud"),
            new IconEntry("symbol", "Symbol", "Symbol", "symbol|generic annotation"),
            new IconEntry("insulation", "Insulation", "Insulation", "insulation"),
            new IconEntry("matchline", "Matchline", "Matchline", "matchline"),
            new IconEntry("scope_box", "ScopeBox", "Scope Box", "scope box"),

            // Modify
            new IconEntry(Modify, "", "Modify"),
            new IconEntry("align", "Align", "Align"),
            new IconEntry("move", "Move", "Move"),
            new IconEntry("copy", "Copy", "Copy"),
            new IconEntry("rotate", "Rotate", "Rotate"),
            new IconEntry("mirror_pick", "MirrorPickAxis", "Mirror - Pick Axis"),
            new IconEntry("mirror_draw", "MirrorDrawAxis", "Mirror - Draw Axis"),
            new IconEntry("offset", "Offset", "Offset"),
            new IconEntry("trim_corner", "TrimOrExtendToCorner", "Trim/Extend to Corner"),
            new IconEntry("trim_single", "TrimOrExtendSingleElement", "Trim/Extend Single Element"),
            new IconEntry("trim_multiple", "TrimOrExtendMultipleElements", "Trim/Extend Multiple Elements"),
            new IconEntry("split", "SplitElement", "Split Element"),
            new IconEntry("split_gap", "SplitWithGap", "Split with Gap"),
            new IconEntry("array", "Array", "Array"),
            new IconEntry("scale", "Scale", "Scale"),
            new IconEntry("measure", "MeasureBetweenTwoReferences|MeasureAlongAnElement", "Measure Between Two References|Measure"),
            new IconEntry("match_type", "MatchTypeProperties", "Match Type Properties|Match Type"),

            // Links and imports
            new IconEntry("link_revit", "LinkRevit", "Link Revit", "rvt link|link"),
            new IconEntry("import_cad", "ImportCAD|LinkCAD", "Import CAD|Link CAD", "import symbol"),
            new IconEntry("image", "ImportImage", "Import Image|Image", "image|raster image"),
            new IconEntry("point_cloud", "PointCloud", "Point Cloud", "point cloud"),

            // Family editor
            new IconEntry("family", "FamilyTypes|LoadAutodeskFamily|NewFamily", "Edit Family|Load Family|Family Types", legacy: "family"),
            new IconEntry("extrusion", "SolidExtrusion|VoidExtrusion", "Extrusion", "extrusion"),
            new IconEntry("blend", "SolidBlend|VoidBlend", "Blend", "blend"),
            new IconEntry("revolve", "SolidRevolve|VoidRevolve", "Revolve", "revolve"),
            new IconEntry("sweep", "SolidSweep|VoidSweep", "Sweep", "sweep"),
            new IconEntry("swept_blend", "SolidSweptBlend|VoidSweptBlend", "Swept Blend", "swept blend"),
            new IconEntry("symbolic_line", "SymbolicLine", "Symbolic Line", "symbolic line"),
            new IconEntry("reference_line", "ReferenceLine", "Reference Line", "reference line"),

            // Short events
            new IconEntry("save", "Save", "Save"),
            new IconEntry("sync", "SynchronizeNow|SynchronizeAndModifySettings", "Synchronize Now|Synchronize with Central"),
            new IconEntry("export", "ExportPDF|PDF|ExportCADFormatsDWG", "PDF|Export"),
            new IconEntry("print", "Print", "Print"),
        };

        private static readonly Dictionary<string, IconEntry> ByKey =
            Entries.ToDictionary(e => e.Key, StringComparer.Ordinal);

        private static readonly (string Phrase, string Key)[] Phrases =
            Entries.SelectMany(e => e.Words.Select(w => (w, e.Key))).ToArray();

        /// <summary>The hand-drawn asset for a key, or null.</summary>
        public static string? LegacyFor(string? key) =>
            key != null && ByKey.TryGetValue(key, out var e) ? e.Legacy : null;

        /// <summary>
        /// "Place Wall" → wall, "Door Tags" → tag, "Roof Footprint" → roof. The phrase that ends last wins
        /// (the main noun comes last in English), then the longest one. Null when nothing fits.
        /// </summary>
        public static string? Match(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string padded = " " + Normalize(text) + " ";
            string? best = null;
            int bestEnd = -1, bestLength = 0;
            foreach (var (phrase, key) in Phrases)
            {
                int at = padded.LastIndexOf(" " + phrase + " ", StringComparison.Ordinal);
                if (at < 0) continue;
                int end = at + phrase.Length;
                if (end < bestEnd || (end == bestEnd && phrase.Length <= bestLength)) continue;
                best = key;
                bestEnd = end;
                bestLength = phrase.Length;
            }

            return best;
        }

        /// <summary>Lower case, single spaces, each word singular.</summary>
        internal static string Normalize(string s)
        {
            var words = s.ToLower(CultureInfo.InvariantCulture)
                .Split(new[] { ' ', '\t', '\r', '\n', '<', '>', '(', ')', ':', '/', ',' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", words.Select(Singular));
        }

        private static string Singular(string w)
        {
            if (w.Length < 4 || !w.EndsWith('s') || w.EndsWith("ss")) return w;
            if (w.EndsWith("ies")) return w.Substring(0, w.Length - 3) + "y";
            if (w.EndsWith("sses") || w.EndsWith("ches") || w.EndsWith("shes") || w.EndsWith("xes")) return w.Substring(0, w.Length - 2);
            return w.Substring(0, w.Length - 1);
        }
    }
}
