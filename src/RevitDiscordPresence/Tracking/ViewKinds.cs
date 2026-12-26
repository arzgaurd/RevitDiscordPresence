using System;
using Autodesk.Revit.DB;

namespace RevitDiscordPresence.Tracking
{
    /// <summary>Turns a Revit view into a status line ("Floor Plan: Level 1") and an <see cref="RevitIcons.IconCatalog"/> key.</summary>
    internal static class ViewKinds
    {
        public static (string Label, string Icon) Describe(View view)
        {
            string name = Clean(view.Name);
            switch (view.ViewType)
            {
                case ViewType.FloorPlan: return ("Floor Plan: " + name, "floor_plan");
                case ViewType.EngineeringPlan: return ("Structural Plan: " + name, "structural_plan");
                case ViewType.AreaPlan: return ("Area Plan: " + name, "area_plan");
                case ViewType.CeilingPlan: return ("Ceiling Plan: " + name, "ceiling_plan");
                case ViewType.ThreeD:
                    if (view is View3D v3 && v3.IsPerspective) return ("Camera: " + name, "camera");
                    return (name == "3D" ? "3D View" : "3D View: " + name, "view_3d");
                case ViewType.Walkthrough: return ("Walkthrough: " + name, "walkthrough");
                case ViewType.Rendering: return ("Render: " + name, "render");
                case ViewType.Section: return ("Section: " + name, "section");
                case ViewType.Detail: return ("Detail: " + name, "callout");
                case ViewType.Elevation: return ("Elevation: " + name, "elevation");
                case ViewType.DrawingSheet:
                    if (view is ViewSheet sheet) return ("Sheet " + Clean(sheet.SheetNumber) + " - " + name, "sheet");
                    return ("Sheet: " + name, "sheet");
                case ViewType.Schedule:
                case ViewType.ColumnSchedule:
                case ViewType.PanelSchedule:
                    return ("Schedule: " + name, "schedule");
                case ViewType.DraftingView: return ("Drafting View: " + name, "drafting_view");
                case ViewType.Legend: return ("Legend: " + name, "legend");
                default: return (name, "floor_plan");
            }
        }

        private static string Clean(string? s) => (s ?? "").Trim().Trim('{', '}').Trim();
    }
}
