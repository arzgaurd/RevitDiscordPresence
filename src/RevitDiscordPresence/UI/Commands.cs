using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitDiscordPresence.UI
{
    /// <summary>Lets the ribbon buttons work with no document open.</summary>
    public sealed class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication app, CategorySet selectedCategories) => true;
    }

    [Transaction(TransactionMode.ReadOnly)]
    public sealed class TogglePresenceCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try { App.Instance?.TogglePresence(); }
            catch (Exception ex) { Log.Error("TogglePresence", ex); }
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public sealed class StatsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try { App.Instance?.ShowStats(); }
            catch (Exception ex) { Log.Error("ShowStats", ex); }
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public sealed class ExportIconsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try { App.Instance?.ExportIcons(); }
            catch (Exception ex) { Log.Error("ExportIcons", ex); }
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public sealed class SettingsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try { App.Instance?.ShowSettings(data.Application.MainWindowHandle); }
            catch (Exception ex) { Log.Error("ShowSettings", ex); }
            return Result.Succeeded;
        }
    }
}
