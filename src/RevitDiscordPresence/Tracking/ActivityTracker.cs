using System;
using Autodesk.Revit.DB;

namespace RevitDiscordPresence.Tracking
{
    /// <summary>
    /// Which project / family / view is active, plus the session and project start times.
    /// Updated from Revit API events only (UI thread), read by the composer.
    /// </summary>
    internal sealed class ActivityTracker
    {
        private string? _closingKey;

        public DateTime SessionStartUtc { get; } = DateTime.UtcNow;

        /// <summary>Key of the active document (path, central path, or "family:Title").</summary>
        public string? CurrentDocKey { get; private set; }
        public bool HasDocument => CurrentDocKey != null;

        /// <summary>Last project (not family) document: stats key and timer owner. Never shown on Discord.</summary>
        public string? ProjectKey { get; private set; }
        public string? ProjectTitle { get; private set; }
        public DateTime ProjectStartUtc { get; private set; } = DateTime.UtcNow;
        private DateTime _docStartUtc = DateTime.UtcNow;

        public bool InFamily { get; private set; }
        public string? FamilyCategory { get; private set; }

        public string? ViewLabel { get; private set; }
        public string ViewIcon { get; private set; } = "floor_plan";

        /// <summary>Short-lived event to show ("Synced with central").</summary>
        public string? MomentText { get; private set; }
        public string? MomentIcon { get; private set; }
        public DateTime MomentUntilUtc { get; private set; }

        /// <summary>Start time of Discord's live timer: the current project, else the open document, else the session.</summary>
        public DateTime TimerStartUtc =>
            ProjectKey != null ? ProjectStartUtc : HasDocument ? _docStartUtc : SessionStartUtc;

        /// <summary>Handles ViewActivated. Returns true when a different project became active.</summary>
        public bool OnViewActivated(Document doc, View? view)
        {
            DateTime now = DateTime.UtcNow;
            string docKey = DocKey(doc);
            if (docKey != CurrentDocKey) _docStartUtc = now;
            CurrentDocKey = docKey;

            bool projectChanged = false;
            InFamily = doc.IsFamilyDocument;
            if (InFamily)
            {
                FamilyCategory = SafeFamilyCategory(doc);
            }
            else
            {
                FamilyCategory = null;
                if (docKey != ProjectKey)
                {
                    ProjectKey = docKey;
                    ProjectStartUtc = now;
                    projectChanged = true;
                }

                ProjectTitle = doc.Title;
            }

            if (view != null)
            {
                var (label, icon) = ViewKinds.Describe(view);
                ViewLabel = label;
                ViewIcon = icon;
            }

            return projectChanged;
        }

        public void OnDocumentClosing(Document doc) => _closingKey = DocKey(doc);

        public void OnDocumentClosed(bool succeeded)
        {
            if (succeeded && _closingKey != null)
            {
                if (_closingKey == CurrentDocKey)
                {
                    CurrentDocKey = null;
                    ViewLabel = null;
                    InFamily = false;
                }

                if (_closingKey == ProjectKey)
                {
                    ProjectKey = null;
                    ProjectTitle = null;
                }
            }

            _closingKey = null;
        }

        public void ShowMoment(string text, string icon, TimeSpan duration)
        {
            MomentText = text;
            MomentIcon = icon;
            MomentUntilUtc = DateTime.UtcNow + duration;
        }

        public static string DocKey(Document doc)
        {
            if (doc.IsFamilyDocument) return "family:" + doc.Title;
            try
            {
                if (doc.IsWorkshared)
                {
                    ModelPath central = doc.GetWorksharingCentralModelPath();
                    if (central != null)
                    {
                        string p = ModelPathUtils.ConvertModelPathToUserVisiblePath(central);
                        if (!string.IsNullOrEmpty(p)) return p;
                    }
                }
            }
            catch
            {
                // fall back to the local path
            }

            return string.IsNullOrEmpty(doc.PathName) ? "unsaved:" + doc.Title : doc.PathName;
        }

        private static string? SafeFamilyCategory(Document doc)
        {
            try { return doc.OwnerFamily?.FamilyCategory?.Name; }
            catch { return null; }
        }
    }
}
