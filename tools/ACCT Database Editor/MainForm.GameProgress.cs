extern alias ProgressRenderer;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;
using GameProgressPreview = ProgressRenderer::AliceSoftCharacterCompletionTracker.GameProgressPreview;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm
    {
        private const string GameProgressFileName = GameProgressDefinition.FileName;
        private GameProgressDefinition gameProgress =
            new GameProgressDefinition();
        private string originalGameProgressJson;
        private readonly Dictionary<string, string> gameProgressCharacterRenames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private GameProgressLayoutDialog gameProgressLayout;
        private GameProgressContents gameProgressContents;
        private GameProgressPreview gameProgressPreview;
        private Timer gameProgressPreviewTimer;
        private readonly FlowLayoutPanel workspaceSaveNotice = new FlowLayoutPanel
        {
            AccessibleName = "Unsaved Game Progress changes", Dock = DockStyle.Top, AutoSize = true,
            Padding = new Padding(8, 3, 8, 3), BackColor = Color.FromArgb(251, 240, 212), Visible = false
        };

        private void EditGameProgressLayout()
        {
            if (gameProgressLayout != null)
            {
                gameProgressLayout.Activate();
                return;
            }
            StoreCurrent();
            // Work on a copy until the user applies the dialog.
            string originalDraft = serializer.Serialize(gameProgress.Tabs ?? new List<GameProgressTab>());
            var draft = serializer.Deserialize<List<GameProgressTab>>(originalDraft);
            bool WorkspaceChanged() => !ProfileFileVersion.JsonContentEquals(originalDraft, serializer.Serialize(draft));
            var dialog = new GameProgressLayoutDialog(draft)
            {
                ProjectRemoval = sections => ProjectProgressSectionRemoval(sections, draft)
            };
            gameProgressLayout = dialog;
            dialog.PreviewChanged += () =>
            {
                gameProgressContents?.FollowSelection(dialog.SelectedTab, dialog.SelectedSection);
                QueueGameProgressPreview();
            };
            dialog.SectionsRemoved += sections => RemoveProgressSectionContents(sections, draft);
            dialog.CorrectionRequested += (tab, section, row) =>
            {
                dialog.SelectSection(tab, section);
                var contentsWindow = gameProgressContents?.FindForm();
                if (contentsWindow != dialog) contentsWindow?.Activate();
                gameProgressContents?.SelectObjective(row);
            };
            dialog.FormClosing += (sender, args) =>
            {
                if ((args.CloseReason != CloseReason.UserClosing && args.CloseReason != CloseReason.FormOwnerClosing) ||
                    dialog.DialogResult == DialogResult.OK || dialog.CancelRequested || !WorkspaceChanged())
                    return;
                args.Cancel = EditorDialogs.Show(dialog, "Unsaved Game Progress changes",
                    "The Game Progress Workspace has unapplied changes. Keep editing to apply them, or discard the draft.",
                    SystemIcons.Question,
                    new Button { Text = "Keep editing", DialogResult = DialogResult.Cancel },
                    new Button { Text = "Discard workspace changes", DialogResult = DialogResult.Yes }) != DialogResult.Yes;
            };
            dialog.FormClosed += (sender, args) =>
            {
                gameProgressLayout = null;
                gameProgressPreviewTimer?.Stop();
                gameProgressPreview?.Dispose();
                gameProgressPreview = null;
                gameProgressContents = null;
                if (Disposing || IsDisposed) return;
                Enabled = true;
                if (dialog.DialogResult == DialogResult.OK)
                {
                    if (WorkspaceChanged())
                    {
                        gameProgress.Tabs = draft;
                        MarkDirty();
                        workspaceSaveNotice.Visible = true;
                    }
                }
            };
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            dialog.Size = new Size(Math.Min(dialog.Width, screen.Width), Math.Min(dialog.Height, screen.Height));
            CreateGameProgressContents(dialog, draft);
            CreateGameProgressPreview(dialog);
            dialog.Show(this);
            Enabled = false;
            dialog.Activate();
        }

        private List<GameProgressTab> ProjectProgressSectionRemoval(IReadOnlyList<GameProgressSection> sections,
            List<GameProgressTab> tabs)
        {
            var projectedTabs = serializer.Deserialize<List<GameProgressTab>>(serializer.Serialize(tabs));
            var removed = new List<GameProgressSection>();
            for (int i = 0; i < tabs.Count; i++)
                for (int j = tabs[i].Sections.Count - 1; j >= 0; j--)
                {
                    if (!sections.Contains(tabs[i].Sections[j])) continue;
                    removed.Add(projectedTabs[i].Sections[j]);
                    projectedTabs[i].Sections.RemoveAt(j);
                }
            RemoveProgressSectionContents(removed, projectedTabs);
            return projectedTabs;
        }

        private static void RemoveProgressSectionContents(IReadOnlyList<GameProgressSection> sections, List<GameProgressTab> tabs)
        {
            var objectives = sections.SelectMany(section => section.Objectives);
            var removedIds = new HashSet<string>(objectives.Select(row => row.Id), StringComparer.Ordinal);
            removedIds.UnionWith(sections.Where(section => section.Counter != null).Select(section => section.Counter.Id));
            if (removedIds.Count == 0) return;

            foreach (var row in tabs.SelectMany(tab => tab.Sections).SelectMany(item => item.Objectives))
            {
                if (removedIds.Contains(row.PrerequisiteObjectiveId)) row.PrerequisiteObjectiveId = null;
                if (removedIds.Contains(row.MirrorsObjectiveId)) row.MirrorsObjectiveId = null;
                if (removedIds.Contains(row.UnlocksEverObjectiveId)) row.UnlocksEverObjectiveId = null;
                if (removedIds.Contains(row.EarnedAtMilestoneId)) row.EarnedAtMilestoneId = null;
                if (removedIds.Contains(row.EarnedAtDungeonId))
                {
                    row.EarnedAtDungeonId = null;
                    row.EarnedAtFloor = 0;
                }
                row.CounterLinks = row.CounterLinks.Where(link => !removedIds.Contains(link.CounterId)).ToArray();
                if (row.SetupBlockedBy != null)
                    foreach (string id in removedIds) row.SetupBlockedBy.Remove(id);
                var rewards = row.ExclusiveReward;
                if (rewards == null) continue;
                rewards.RewardIds = rewards.RewardIds.Where(id => !removedIds.Contains(id)).ToArray();
                foreach (string id in removedIds)
                {
                    rewards.MenuOnlyOptions.Remove(id);
                    rewards.OptionLabels.Remove(id);
                    rewards.RecruitmentLinks.Remove(id);
                    rewards.ProfileLinks.Remove(id);
                }
            }
        }

        private void CreateGameProgressContents(GameProgressLayoutDialog layout, List<GameProgressTab> draft)
        {
            IEnumerable<SimpleProgressObjective> AuthoredRows() =>
                draft.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives);
            int LastLinkedFloor(string id) => AuthoredRows().Where(row => row.EarnedAtDungeonId == id)
                .Select(row => row.EarnedAtFloor)
                .Concat(AuthoredRows().Where(row => row.Id == id && row.ExclusiveReward != null).Select(row => row.ExclusiveReward.Floor))
                .Concat(AuthoredRows().Where(row => row.Id == id).SelectMany(row => row.FloorRecruitments).Select(link => link.Floor))
                .DefaultIfEmpty(0).Max();
            var contents = new GameProgressContents(draft,
                id => AuthoredRows().Any(row => row.EarnedAtMilestoneId == id),
                LastLinkedFloor,
                id => AuthoredRows().Any(row => row.ExclusiveReward?.RewardIds.Contains(id) == true),
                (owner, source) => EditProgressRewards(owner, source, draft, LastLinkedFloor(source.Id)));
            gameProgressContents = contents;
            layout.SetContents(contents);
            contents.FollowSelection(layout.SelectedTab, layout.SelectedSection);
            contents.DraftChanged += () =>
            {
                layout.RefreshActions();
                QueueGameProgressPreview();
            };
        }

        private void CreateGameProgressPreview(GameProgressLayoutDialog layout)
        {
            if (gameProgressPreviewTimer == null)
            {
                gameProgressPreviewTimer = new Timer { Interval = 120 };
                gameProgressPreviewTimer.Tick += (sender, args) =>
                {
                    gameProgressPreviewTimer.Stop();
                    RefreshGameProgressPreview();
                };
                Disposed += (sender, args) => gameProgressPreviewTimer.Dispose();
            }
            var preview = new GameProgressPreview
            {
                ShowDoneButton = false, TopLevel = false, FormBorderStyle = FormBorderStyle.None,
                MinimumSize = Size.Empty, Dock = DockStyle.Fill
            };
            gameProgressPreview = preview;
            layout.TogglePreviewRequested += () =>
            {
                if (preview.Parent is WorkspacePreviewWindow window) window.Close();
                else layout.KeepLayoutListsVisible(() => DetachGameProgressPreview(layout, preview));
            };
            DockGameProgressPreview(layout, preview);
            RefreshGameProgressPreview();
        }

        private static void DockGameProgressPreview(GameProgressLayoutDialog layout, GameProgressPreview preview,
            Bitmap transitionImage = null)
        {
            preview.SuspendLayout();
            try
            {
                layout.SetDockedPreview(preview, transitionImage);
                preview.Show();
            }
            finally { preview.ResumeLayout(true); }
            layout.RedrawDockedPreview();
        }

        private static void DetachGameProgressPreview(GameProgressLayoutDialog layout, GameProgressPreview preview)
        {
            Size contentSize = preview.ClientSize;
            var window = new WorkspacePreviewWindow();
            Rectangle screen = Screen.FromControl(layout).WorkingArea;
            int borderWidth = window.Width - window.ClientSize.Width;
            int borderHeight = window.Height - window.ClientSize.Height;
            window.MinimumSize = new Size(385 + borderWidth, 400);
            window.ClientSize = new Size(Math.Min(contentSize.Width, screen.Width - borderWidth),
                Math.Min(contentSize.Height, screen.Height - borderHeight));
            window.FormClosing += (sender, args) =>
            {
                if (args.CloseReason != CloseReason.UserClosing) return;
                layout.KeepLayoutListsVisible(() =>
                {
                    using (var snapshot = layout.WindowState == FormWindowState.Normal && preview.Width > 1 && preview.Height > 1
                        ? new Bitmap(preview.Width, preview.Height) : null)
                    {
                        if (snapshot != null) preview.DrawToBitmap(snapshot, new Rectangle(Point.Empty, snapshot.Size));
                        window.Hide();
                        DockGameProgressPreview(layout, preview, snapshot);
                    }
                });
            };
            layout.RedrawAfterPaneChange(() =>
            {
                preview.SuspendLayout();
                try
                {
                    window.Controls.Add(preview);
                    layout.SetDockedPreview(null);
                    window.Location = new Point(Math.Max(screen.Left, Math.Min(layout.Right + 8, screen.Right - window.Width)),
                        Math.Max(screen.Top, Math.Min(layout.Top, screen.Bottom - window.Height)));
                }
                finally { preview.ResumeLayout(true); }
            });
            window.Show(layout);
            window.Invalidate(true);
        }

        private sealed class WorkspacePreviewWindow : Form
        {
            public WorkspacePreviewWindow()
            {
                Text = "Game Progress — Preview";
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                DoubleBuffered = true;
            }

            protected override bool ShowWithoutActivation => true;
        }

        private void QueueGameProgressPreview()
        {
            if (gameProgressPreview == null) return;
            gameProgressPreviewTimer.Stop();
            gameProgressPreviewTimer.Start();
        }

        private void RefreshGameProgressPreview(bool preserveProgress = true)
        {
            if (gameProgressPreview == null || gameProgressPreview.IsDisposed) return;
            var tabs = gameProgressLayout?.PreviewTabs() ?? gameProgress.Tabs ?? new List<GameProgressTab>();
            if (tabs.Count == 0) tabs = new List<GameProgressTab> { new GameProgressTab { Id = "preview-empty", Title = "Objectives" } };
            string json = serializer.Serialize(new GameProgressDefinition
            {
                Tabs = tabs
            });
            gameProgressPreview.UpdateDefinition(json, gameProgressLayout?.SelectedTab?.Id,
                preserveProgress, gameProgressLayout?.SelectedSection?.Id, gameProgressLayout?.PreviewValidationNotice);
        }

        private void CommitCharacterRenames()
        {
            if (pendingCharacterRenames.Count == 0) return;
            var names = characters.Select(record =>
            {
                string current = GetString(record, "Name");
                return (Current: current, Previous: pendingCharacterRenames.TryGetValue(record, out string previous) ? previous : current);
            }).ToList();
            if (names.Any(name => string.IsNullOrWhiteSpace(name.Current)) ||
                names.Select(name => name.Current.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count) return;
            pendingCharacterRenames.Clear();
            if (gameProgress.Tabs == null) return;

            // Take all original names from the same snapshot so swaps never rename a link twice.
            var renames = names.Where(name => !string.IsNullOrWhiteSpace(name.Previous))
                .GroupBy(name => name.Previous, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1 && !string.Equals(group.First().Previous, group.First().Current, StringComparison.Ordinal))
                .ToDictionary(group => group.Key, group => group.First().Current, StringComparer.OrdinalIgnoreCase);
            foreach (var link in gameProgress.Tabs.SelectMany(tab => tab.Sections)
                .SelectMany(section => section.Objectives).SelectMany(GameProgressLayout.ProfileRewardLinks))
                if (link?.Character != null && renames.TryGetValue(link.Character, out string current))
                    link.Character = current;

            var alreadyRenamed = new HashSet<string>(gameProgressCharacterRenames.Values, StringComparer.OrdinalIgnoreCase);
            foreach (string original in gameProgressCharacterRenames.Keys.ToList())
                if (renames.TryGetValue(gameProgressCharacterRenames[original], out string current))
                    gameProgressCharacterRenames[original] = current;
            foreach (var rename in renames)
                if (!alreadyRenamed.Contains(rename.Key))
                    gameProgressCharacterRenames[rename.Key] = rename.Value;
        }

        private string SerializeGameProgress()
        {
            if (gameProgress.Tabs == null) return originalGameProgressJson;
            if (originalGameProgressJson == null) return PrettyJson(gameProgress);

            var originalDefinition = GameProgressDefinition.Read(originalGameProgressJson, serializer);
            string baseline = serializer.Serialize(originalDefinition);
            string edited = serializer.Serialize(gameProgress);
            if (ProfileFileVersion.JsonContentEquals(baseline, edited)) return originalGameProgressJson;

            // Compare against the typed baseline to recover fields the editor does not model.
            var result = serializer.DeserializeObject(edited);
            PreserveGameProgressFields(serializer.DeserializeObject(originalGameProgressJson),
                serializer.DeserializeObject(baseline), result);
            return PrettyJson(result);
        }

        private void PreserveGameProgressFields(object original, object baseline, object edited)
        {
            if (original is Dictionary<string, object> originalFields &&
                baseline is Dictionary<string, object> baselineFields && edited is Dictionary<string, object> editedFields)
            {
                foreach (var field in originalFields)
                {
                    bool inBaseline = TryGetInsensitive(baselineFields, field.Key, out object modeledValue);
                    bool inEdit = TryGetInsensitive(editedFields, field.Key, out object editedValue);
                    if (inBaseline && inEdit)
                        PreserveGameProgressFields(field.Value, modeledValue, editedValue);
                    else if (!inBaseline && !inEdit)
                        editedFields.Add(field.Key, field.Value);
                }
            }
            else if (original is object[] originalRows && baseline is object[] baselineRows && edited is object[] editedRows)
            {
                // Match existing records after a reorder. Removed records stay removed.
                var editedById = editedRows.OfType<Dictionary<string, object>>().ToLookup(row => GameProgressRowKey(row));
                for (int i = 0; i < Math.Min(originalRows.Length, baselineRows.Length); i++)
                {
                    if (!(baselineRows[i] is Dictionary<string, object> baselineRow)) continue;
                    string id = GameProgressRowKey(baselineRow, useRenamedCharacter: true);
                    if (id == null) continue;
                    var candidates = editedById[id].Take(2).ToArray();
                    if (candidates.Length == 1) PreserveGameProgressFields(originalRows[i], baselineRow, candidates[0]);
                }
            }
        }

        private string GameProgressRowKey(Dictionary<string, object> row, bool useRenamedCharacter = false)
        {
            foreach (string key in new[] { "Id", "CounterId" })
                if (row.TryGetValue(key, out object value) && value is string id)
                    return key + "\0" + id;
            if (!row.TryGetValue("Character", out object name) || !(name is string character)) return null;
            if (useRenamedCharacter && gameProgressCharacterRenames.TryGetValue(character, out string renamed))
                character = renamed;
            return serializer.Serialize(new
            {
                Character = character.ToUpperInvariant(), Floor = GetString(row, "Floor"),
                Capture = GetString(row, "CaptureStep"), Cg = GetString(row, "ProfileCg"),
                Clear = GetString(row, "ProfileClear")
            });
        }

        private void ValidateGameProgressLayout(GameProgressDefinition definition, List<string> problems)
        {
            try { ValidateGameProgressDefinition(definition); }
            catch (InvalidDataException ex)
            {
                problems.Add(ex.Message);
                return;
            }
            if (definition.Tabs == null) return;
            foreach (var issue in GameProgressLayout.InvalidMilestoneRewards(definition.Tabs))
                problems.Add($"Game Progress: {issue.Row.Title}. {issue.Message}");
            foreach (var source in definition.Tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives))
                foreach (var link in GameProgressLayout.ProfileRewardLinks(source))
                {
                    if (link == null) continue;
                    var profile = characters.FirstOrDefault(record =>
                        string.Equals(GetString(record, "Name"), link.Character, StringComparison.OrdinalIgnoreCase));
                    string description = link.ProfileCg ?? link.ProfileClear ?? link.CaptureStep;
                    string stepType = link.ProfileCg != null ? "CG" :
                        link.ProfileClear != null ? "character clear step" : "recruitment step";
                    var entries = profile == null ? Enumerable.Empty<Dictionary<string, object>>() :
                        link.ProfileCg != null ? GetCgEntries(profile) :
                        link.ProfileClear != null ? GetObjectList(profile, "Requirements") : RecruitmentEntries(profile);
                    if (description == null)
                    {
                        if (!entries.Any(RequirementDialog.IsCheckable))
                            problems.Add($"Game Progress: {source.Title} links to a missing {stepType} on {link.Character}.");
                        continue;
                    }
                    var matches = CheckableStepGroups(entries).FirstOrDefault(group => group.Key == description);
                    if (matches != null && matches.Count() > 1)
                        problems.Add($"Game Progress: {source.Title} links to an ambiguous {stepType} on {link.Character}. " +
                            $"More than one checkbox has the text \"{description}\". Give the checkboxes distinct text or change the reward link.");
                    else if (matches == null || (link.CaptureStep != null && !IsIndividualRecruitmentStep(matches.First())))
                        problems.Add($"Game Progress: {source.Title} links to a missing {stepType} on {link.Character}.");
                }
        }

        private static void ValidateGameProgressDefinition(GameProgressDefinition definition) =>
            definition.ValidateLayout();
    }
}
