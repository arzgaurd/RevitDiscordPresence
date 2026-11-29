using System;
using Autodesk.Revit.DB;

namespace RevitDiscordPresence.Tracking
{
    /// <summary>Turns a Revit view into a status line ("Floor Plan: Level 1") and a Discord icon key.</summary>
    internal static class ViewKinds
    {
        public static (string Label, string Icon) Describe(View view)
        {
            string name = Clean(view.Name);
            switch (view.ViewType)
            {
                case ViewType.FloorPlan: return ("Floor Plan: " + name, "view_plan");
                case ViewType.EngineeringPlan: return ("Structural Plan: " + name, "view_plan");
                case ViewType.AreaPlan: return ("Area Plan: " + name, "view_plan");
                case ViewType.CeilingPlan: return ("Ceiling Plan: " + name, "view_rcp");
                case ViewType.ThreeD:
                    if (view is View3D v3 && v3.IsPerspective) return ("Camera: " + name, "view_3d");
                    return (name == "3D" ? "3D View" : "3D View: " + name, "view_3d");
                case ViewType.Walkthrough: return ("Walkthrough: " + name, "view_3d");
                case ViewType.Rendering: return ("Render: " + name, "view_3d");
                case ViewType.Section: return ("Section: " + name, "view_section");
                case ViewType.Detail: return ("Detail: " + name, "view_section");
                case ViewType.Elevation: return ("Elevation: " + name, "view_elevation");
                case ViewType.DrawingSheet:
                    if (view is ViewSheet sheet) return ("Sheet " + Clean(sheet.SheetNumber) + " - " + name, "view_sheet");
                    return ("Sheet: " + name, "view_sheet");
                case ViewType.Schedule:
                case ViewType.ColumnSchedule:
                case ViewType.PanelSchedule:
                    return ("Schedule: " + name, "view_schedule");
                case ViewType.DraftingView: return ("Drafting View: " + name, "view_drafting");
                case ViewType.Legend: return ("Legend: " + name, "view_legend");
                default: return (name, "view_plan");
            }
        }

        private static string Clean(string? s) => (s ?? "").Trim().Trim('{', '}').Trim();
    }
}
