using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;
using AliceSoftCharacterCompletionTracker.Validation;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm : Form
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, string text);

        internal static void SetSearchHint(TextBox field, string hint) =>
            field.HandleCreated += (sender, args) => SendMessage(field.Handle, EM_SETCUEBANNER, (IntPtr)1, hint);

        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
        private readonly List<Dictionary<string, object>> characters = new List<Dictionary<string, object>>();
        private readonly List<int> rosterIndices = new List<int>();
        private readonly ListBox roster = new ListBox();
        private readonly TextBox search = new TextBox();
        private readonly Label fileStatus = new Label();
        private readonly Label checklistStatus = new Label();
        private readonly Label cgStatus = new Label();
        private readonly Label skillStatus = new Label();
        private readonly Dictionary<string, TextBox> fields = new Dictionary<string, TextBox>();
        private readonly ComboBox imageBackground = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private static readonly KeyValuePair<string, string>[] backgroundChoices =
        {
            new KeyValuePair<string, string>("", "Default (white)"),
            new KeyValuePair<string, string>("blueGrid", "Blue grid"),
            new KeyValuePair<string, string>("greenGradient", "Green gradient")
        };
        private readonly Dictionary<string, CheckBox> booleanFields = new Dictionary<string, CheckBox>();
        private readonly NumericUpDown cropX = NumberBox(), cropY = NumberBox(), cropSize = NumberBox();
        private readonly TextBox rawJson = new TextBox();
        private readonly Dictionary<Dictionary<string, object>, (string Original, string Text)> rawJsonDrafts =
            new Dictionary<Dictionary<string, object>, (string, string)>();
        private readonly Dictionary<Dictionary<string, object>, string> pendingCharacterRenames =
            new Dictionary<Dictionary<string, object>, string>();
        private string rawJsonOriginalText = "";
        private readonly ComboBox labelLanguage = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Dictionary<Label, string> metadataLabels = new Dictionary<Label, string>();
        private readonly TextBox alternateNameIconPath = new TextBox();
        private readonly ComboBox tooltipFontCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox interfaceFontCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
            AccessibleName = "ACCT interface font", DisplayMember = "Value"
        };
        private string[] installedTooltipFonts;
        private readonly CheckBox showSkillsOnCharacterCard = new CheckBox
        {
            Text = "Show skills on character card", AutoSize = true, Anchor = AnchorStyles.Left, Checked = true
        };
        private readonly Label uiStatus = new Label();
        private readonly DataGridView uiTranslations = new EditorDataGridView();
        private static readonly KeyValuePair<string, string>[] translationLanguages =
        {
            new KeyValuePair<string, string>("default", "Default"),
            new KeyValuePair<string, string>("en", "English"),
            new KeyValuePair<string, string>("it", "Italian"),
            new KeyValuePair<string, string>("es", "Spanish"),
            new KeyValuePair<string, string>("zh", "Chinese"),
            new KeyValuePair<string, string>("ja", "Japanese")
        };
        private readonly Dictionary<string, object> uiSettings = new Dictionary<string, object>();
        private readonly HashSet<string> editedUiGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly TabControl tabs = new TabControl();
        private string filePath;
        private string uiFilePath;
        private Dictionary<string, string> loadedFileVersions;
        private int currentIndex = -1;
        private bool loading;
        private bool loadingUi;
        private bool dirty;
        private bool firstSavePending;
        private readonly FlowLayoutPanel firstSaveNotice = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(5), Visible = false
        };
        private readonly Label openProfileHint = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        private string editingUiGroupBefore;

        public MainForm(string initialPath)
        {
            Icon = new Icon(typeof(MainForm), "Program.ico");
            Text = "ACCT Database Editor";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(920, 640);
            Size = new Size(1180, 780);

            var menu = BuildMenu();
            var main = new SplitContainer { Dock = DockStyle.Fill, Size = ClientSize, FixedPanel = FixedPanel.Panel1, Padding = new Padding(8) };
            var left = new Panel { Dock = DockStyle.Fill };
            search.Dock = DockStyle.Top;
            bool italianSearchHint = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "it";
            search.AccessibleName = italianSearchHint ? "Cerca personaggi" : "Search characters";
            string searchHint = italianSearchHint ? "Cerca..." : "Search...";
            SetSearchHint(search, searchHint);
            search.TextChanged += (s, e) =>
            {
                StoreCurrent();
                RefreshRoster(renderUnchangedSelection: false);
            };
            roster.Dock = DockStyle.Fill; roster.IntegralHeight = false; roster.SelectedIndexChanged += Roster_SelectedIndexChanged;
            var rosterButtons = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 78, ColumnCount = 3, RowCount = 2, Padding = new Padding(2) };
            for (int i = 0; i < 3; i++) rosterButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            rosterButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); rosterButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            AddRosterButton(rosterButtons, "Add character", AddCharacter, 0, 0);
            AddRosterButton(rosterButtons, "Duplicate", DuplicateCharacter, 1, 0);
            AddRosterButton(rosterButtons, "Delete", DeleteCharacter, 2, 0);
            AddRosterButton(rosterButtons, "Move up", () => MoveCharacter(-1), 0, 1);
            AddRosterButton(rosterButtons, "Move down", () => MoveCharacter(1), 1, 1);
            int cellWidth = rosterButtons.Controls.Cast<Button>().Max(button => button.PreferredSize.Width + button.Margin.Horizontal);
            main.Panel1MinSize = 3 * cellWidth + rosterButtons.Padding.Horizontal + main.Padding.Horizontal;
            main.SplitterDistance = Math.Max(275, main.Panel1MinSize);
            left.Controls.Add(roster); left.Controls.Add(search); left.Controls.Add(rosterButtons);
            main.Panel1.Controls.Add(left);

            tabs.Dock = DockStyle.Fill;
            tabs.TabPages.Add(BuildBasicsTab());
            tabs.TabPages.Add(BuildMetadataTab());
            tabs.TabPages.Add(BuildChecklistTab());
            tabs.TabPages.Add(BuildBiographyTab());
            tabs.TabPages.Add(BuildMediaTab());
            tabs.TabPages.Add(BuildAdvancedTab());
            tabs.TabPages.Add(BuildUiSettingsTab());
            tabs.TabPages.Add(BuildRoutesTab());
            main.Panel2.Controls.Add(tabs);

            fileStatus.Dock = DockStyle.Bottom; fileStatus.Height = 26; fileStatus.TextAlign = ContentAlignment.MiddleLeft;
            var root = new Panel { Dock = DockStyle.Fill };
            firstSaveNotice.Controls.Add(openProfileHint);
            AddButton(firstSaveNotice, "Open profile folder", OpenProfileFolder);
            AddButton(firstSaveNotice, "Dismiss", () => firstSaveNotice.Visible = false);
            root.Controls.Add(main); root.Controls.Add(firstSaveNotice); root.Controls.Add(fileStatus);
            workspaceSaveNotice.Controls.Add(new Label
            {
                Text = "Game Progress changes applied in the editor. Use Save profile to write them to disk.",
                AutoSize = true, Anchor = AnchorStyles.Left
            });
            AddButton(workspaceSaveNotice, "Save profile", Save);
            root.Controls.Add(workspaceSaveNotice);
            Controls.Add(root); Controls.Add(menu);
            MainMenuStrip = menu;
            FormClosing += MainForm_FormClosing;

            if (!string.IsNullOrWhiteSpace(initialPath) && File.Exists(initialPath)) OpenFile(initialPath);
        }

        private MenuStrip BuildMenu()
        {
            var menu = new MenuStrip();
            var file = new ToolStripMenuItem("File");
            file.DropDownItems.Add("New custom game…", null, (s, e) => NewCustomGame());
            file.DropDownItems.Add("Open game profile…", null, (s, e) => ChooseAndOpen());
            file.DropDownItems.Add("Save profile", null, (s, e) => Save());
            file.DropDownItems.Add("Save profile as…", null, (s, e) => SaveAs());
            file.DropDownItems.Add("Game Progress Workspace…", null, (s, e) => EditGameProgressLayout());
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("Validate profile", null, (s, e) => ValidateDatabase());
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("Exit", null, (s, e) => Close());
            menu.Items.Add(file);
            var help = new ToolStripMenuItem("Help");
            help.DropDownItems.Add("About this editor", null, (s, e) => EditorDialogs.About(this));
            menu.Items.Add(help);
            return menu;
        }

        private TabPage BuildBasicsTab()
        {
            var page = new TabPage("Character data");
            var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };
            var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(4) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddField(table, "Name (required)", "Name", 34);
            int hintRow = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = "Only Name is required. Fill in the other fields your game uses.", AutoSize = true }, 1, hintRow);
            var skillsButton = new Button { Text = "Edit skill names + tooltips…", AutoSize = true, Height = 30 };
            skillsButton.Click += (s, e) => EditSkills();
            int skillsRow = table.RowCount++; table.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            table.Controls.Add(skillsButton, 1, skillsRow);
            skillStatus.Text = "Skill names and tooltip descriptions are stored in the Skills list.";
            skillStatus.AutoSize = true;
            int skillsHelpRow = table.RowCount++; table.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            table.Controls.Add(skillStatus, 1, skillsHelpRow);
            AddBooleanField(table, "StartsRecruited", "Starts recruited (no recruitment checklist needed)");
            AddBooleanField(table, "StartsCompleted", "Starts fully completed");
            AddBooleanField(table, "AllowManualCompletion", "Allow manual completion without a character-clear checklist");
            panel.Controls.Add(table); page.Controls.Add(panel); return page;
        }

        private TabPage BuildBiographyTab()
        {
            var page = new TabPage("Biography");
            var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            var help = new Label
            {
                Text = "Select text and use B or I to format it. The biography appears in the last collapsible section.",
                Dock = DockStyle.Top, Height = 30,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var biography = AddFieldControl("Biography", true);
            biography.Dock = DockStyle.Fill;
            biography.ScrollBars = ScrollBars.Vertical;
            var formatting = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            TextEmphasisToolbar.AddButtons(formatting, biography);
            panel.Controls.Add(biography);
            panel.Controls.Add(formatting);
            panel.Controls.Add(help);
            page.Controls.Add(panel);
            return page;
        }

        private TabPage BuildChecklistTab()
        {
            var page = new TabPage("Checklists, notes & CGs");
            var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1, RowCount = 9, Padding = new Padding(14)
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int row = 0; row < panel.RowCount; row++)
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var howToObtain = AddFieldControl("HowToObtain", true);
            howToObtain.Dock = DockStyle.Top;
            howToObtain.Height = 72;
            var recruitmentIntro = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            recruitmentIntro.Controls.Add(new Label
            {
                Text = "How to obtain (no checkbox) · Select text before using B or I.",
                AutoSize = true,
                Margin = new Padding(3, 9, 4, 0)
            });
            TextEmphasisToolbar.AddButtons(recruitmentIntro, howToObtain);
            panel.Controls.Add(recruitmentIntro, 0, 0);
            panel.Controls.Add(howToObtain, 0, 1);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var capture = new Button { Text = "Edit recruitment…", AutoSize = true };
            capture.Click += (s, e) => EditRequirements("CaptureRequirements", "Recruitment / capture steps");
            var clear = new Button { Text = "Edit character-clear steps…", AutoSize = true };
            clear.Click += (s, e) => EditRequirements("Requirements", "Character-clear steps");
            var statistics = new Button { Text = "Edit statistics…", AutoSize = true };
            statistics.Click += (s, e) => EditStatisticsContent();
            checklistStatus.AutoSize = true;
            actions.Controls.AddRange(new Control[] { capture, clear, statistics });
            panel.Controls.Add(actions, 0, 2);
            panel.Controls.Add(checklistStatus, 0, 3);
            panel.Controls.Add(new Label { Text = "Other notes · Select text and use B or I to format it.", AutoSize = true, Margin = new Padding(3, 12, 3, 0) }, 0, 4);
            var notes = AddFieldControl("OtherNotes", true);
            notes.Dock = DockStyle.Top;
            notes.Height = 144;
            var bullets = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            TextEmphasisToolbar.AddButtons(bullets, notes);
            var addBullet = new Button { Text = "• Add bullet", Size = new Size(100, 26) };
            addBullet.Click += (s, e) => EditNoteBullets(notes, add: true);
            var removeBullet = new Button { Text = "Remove bullets", Size = new Size(112, 26) };
            removeBullet.Click += (s, e) => EditNoteBullets(notes, add: false);
            bullets.Controls.AddRange(new Control[] { addBullet, removeBullet });
            panel.Controls.Add(bullets, 0, 5);
            panel.Controls.Add(notes, 0, 6);
            panel.Controls.Add(new Label { Text = "Events and CG list", AutoSize = true, Margin = new Padding(3, 12, 3, 0) }, 0, 7);
            var cgActions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var editCg = new Button { Text = "Edit CG entries…", Size = new Size(180, 34) };
            editCg.Click += (s, e) => EditCgEntries();
            cgStatus.AutoSize = true;
            cgStatus.Anchor = AnchorStyles.Left;
            cgActions.Controls.AddRange(new Control[] { editCg, cgStatus });
            panel.Controls.Add(cgActions, 0, 8);
            viewport.Controls.Add(panel);
            page.Controls.Add(viewport);
            return page;
        }

        private static void EditNoteBullets(TextBox notes, bool add)
        {
            if (notes == null || notes.TextLength == 0)
            {
                if (add && notes != null)
                {
                    notes.AppendText((notes.TextLength > 0 && !notes.Text.EndsWith(Environment.NewLine, StringComparison.Ordinal)
                        ? Environment.NewLine : "") + "• ");
                    notes.Focus();
                }
                return;
            }

            int selectionStart = notes.SelectionStart;
            int selectionLength = notes.SelectionLength;
            int start = selectionLength == 0
                ? notes.Text.LastIndexOf('\n', Math.Max(0, selectionStart - 1)) + 1
                : notes.Text.LastIndexOf('\n', Math.Max(0, selectionStart - 1)) + 1;
            int end;
            if (selectionLength == 0)
            {
                int nextBreak = notes.Text.IndexOf('\n', selectionStart);
                end = nextBreak < 0 ? notes.TextLength : nextBreak;
            }
            else
            {
                int selectedEnd = Math.Min(notes.TextLength, selectionStart + selectionLength);
                int nextBreak = notes.Text.IndexOf('\n', Math.Max(0, selectedEnd - 1));
                end = nextBreak < 0 ? notes.TextLength : nextBreak;
            }

            string selectedLines = notes.Text.Substring(start, Math.Max(0, end - start));
            string[] lines = selectedLines.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string ending = lines[i].EndsWith("\r", StringComparison.Ordinal) ? "\r" : "";
                string line = ending.Length > 0 ? lines[i].Substring(0, lines[i].Length - 1) : lines[i];
                if (add)
                {
                    if (selectionLength == 0 && string.IsNullOrWhiteSpace(line))
                        line = "• ";
                    else if (!string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith("• ", StringComparison.Ordinal))
                        line = "• " + line.TrimStart();
                }
                else if (line.TrimStart().StartsWith("• ", StringComparison.Ordinal))
                {
                    int indent = line.Length - line.TrimStart().Length;
                    line = line.Substring(0, indent) + line.TrimStart().Substring(2);
                }
                lines[i] = line + ending;
            }

            string replacement = string.Join("\n", lines);
            notes.Text = notes.Text.Substring(0, start) + replacement + notes.Text.Substring(end);
            notes.SelectionStart = Math.Min(start + replacement.Length, notes.TextLength);
            notes.SelectionLength = 0;
            notes.Focus();
        }

        private TabPage BuildMediaTab()
        {
            var page = new TabPage("Images & extras");
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4, RowCount = 4 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            AddPathRow(table, 0, "Gallery image", "ImagePath"); AddPathRow(table, 1, "Details image", "DetailImagePath");
            AddPathRow(table, 2, "Thumbnail", "ThumbnailPath");
            AddBackgroundRow(table, 3);
            panel.Controls.Add(table, 0, 0);
            var mediaHelp = new Label
            {
                Text = "Gallery image appears in the character list and is used for the details portrait unless a Details image is set. Details image must be an image file, not a folder.\r\nImageBackground options: blueGrid (blue grid), greenGradient (soft green gradient), or blank (white). These built-in styles appear behind transparent pixels at runtime; no image file is generated.",
                AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false, Margin = new Padding(3, 8, 3, 12)
            };
            panel.Controls.Add(mediaHelp, 0, 1);
            var cropLabel = new Label { Text = "Thumbnail crop (optional)", AutoSize = true, Font = new Font(Font, FontStyle.Bold) };
            panel.Controls.Add(cropLabel, 0, 2);
            var cropOptions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            panel.Controls.Add(cropOptions, 0, 3);
            AddNumber(cropOptions, "Offset X", "CropOffsetX", cropX);
            AddNumber(cropOptions, "Offset Y", "CropOffsetY", cropY);
            AddNumber(cropOptions, "Crop size", "CropSize", cropSize);
            page.Controls.Add(panel); return page;
        }

        private TabPage BuildAdvancedTab()
        {
            var page = new TabPage("Character JSON");
            var apply = new Button { Text = "Apply JSON to selected character", Dock = DockStyle.Top, Height = 34 };
            apply.Click += (s, e) => ApplyRawJson();
            rawJson.Multiline = true; rawJson.AcceptsTab = true; rawJson.WordWrap = false; rawJson.ScrollBars = ScrollBars.Both;
            rawJson.Font = new Font("Consolas", 10); rawJson.Dock = DockStyle.Fill;
            rawJson.TextChanged += (s, e) =>
            {
                var record = GetEditableCharacter();
                if (record == null) return;
                string original = rawJsonDrafts.TryGetValue(record, out var draft) ? draft.Original : rawJsonOriginalText;
                if (rawJson.Text == original) rawJsonDrafts.Remove(record);
                else rawJsonDrafts[record] = (original, rawJson.Text);
            };
            page.Enter += (s, e) =>
            {
                var record = GetEditableCharacter();
                if (record != null && !rawJsonDrafts.ContainsKey(record)) RefreshRawCharacterJson(record);
            };
            var hint = new Label
            {
                Text = "Drafts stay in this editor session. Apply a draft before saving it to the profile.",
                Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleLeft
            };
            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(rawJson);
            panel.Controls.Add(hint);
            panel.Controls.Add(apply);
            page.Controls.Add(panel); return page;
        }

        private TabPage BuildUiSettingsTab()
        {
            var page = new TabPage("Game settings (ui.json)");
            var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 324, ColumnCount = 2, RowCount = 9, Padding = new Padding(0, 4, 0, 4) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140)); top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "Alternate-name icon", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            alternateNameIconPath.Dock = DockStyle.Fill;
            alternateNameIconPath.TextChanged += (s, e) =>
            {
                if (loadingUi) return;
                string path = alternateNameIconPath.Text.Trim();
                if (path.Length == 0) RemoveInsensitive(uiSettings, "AlternateNameIconPath");
                else SetInsensitive(uiSettings, "AlternateNameIconPath", path);
                MarkDirty();
                uiStatus.Text = "Unsaved ui.json edits";
            };
            top.Controls.Add(alternateNameIconPath, 1, 0);
            var browseIcon = new Button { Text = "Browse…", AutoSize = true, Height = 27 };
            browseIcon.Click += (s, e) => BrowseUiIcon();
            var importIcon = new Button { Text = "Import image…", AutoSize = true, Height = 27 };
            importIcon.Click += (s, e) => ImportImage(alternateNameIconPath, Path.Combine("images", "icons"));
            var iconActions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            iconActions.Controls.Add(browseIcon);
            iconActions.Controls.Add(importIcon);
            top.Controls.Add(iconActions, 1, 1);
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "Character card", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            var hiddenFields = new Button { Text = "Edit field visibility and filters…", AutoSize = true, Anchor = AnchorStyles.Left };
            hiddenFields.Click += (s, e) => EditMetadataDefinitions();
            top.Controls.Add(hiddenFields, 1, 2);
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            showSkillsOnCharacterCard.CheckedChanged += (sender, args) =>
            {
                if (loadingUi) return;
                if (showSkillsOnCharacterCard.Checked) RemoveInsensitive(uiSettings, "ShowSkillsOnCharacterCard");
                else SetInsensitive(uiSettings, "ShowSkillsOnCharacterCard", false);
                MarkDirty();
                uiStatus.Text = "Unsaved ui.json edits";
            };
            top.Controls.Add(showSkillsOnCharacterCard, 1, 3);
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "Editor labels language", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
            labelLanguage.DisplayMember = "Value";
            labelLanguage.ValueMember = "Key";
            labelLanguage.DataSource = new Dictionary<string, string> {
                ["en"] = "English", ["default"] = "Default", ["it"] = "Italiano",
                ["es"] = "Español", ["zh"] = "中文", ["ja"] = "日本語"
            }.ToArray();
            labelLanguage.SelectedIndexChanged += (sender, args) =>
            {
                RefreshMetadataLabels();
                PopulateAffiliationFieldChoices();
            };
            top.Controls.Add(labelLanguage, 1, 4);
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "Gallery markers", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
            var markerButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            var badges = new Button { Text = "Edit badges…", AutoSize = true };
            var overlays = new Button { Text = "Edit thumbnail markers…", AutoSize = true };
            badges.Click += (sender, args) => EditGalleryMarkers("GalleryMarkers", "Badges below or beside the thumbnail");
            overlays.Click += (sender, args) => EditGalleryMarkers("OverlayMarkers", "Markers on the thumbnail");
            markerButtons.Controls.Add(badges);
            markerButtons.Controls.Add(overlays);
            top.Controls.Add(markerButtons, 1, 5);
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "Tooltip font", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 6);
            tooltipFontCombo.AccessibleName = "Tooltip font";
            tooltipFontCombo.DisplayMember = "Value";
            tooltipFontCombo.SelectionChangeCommitted += (sender, args) =>
            {
                if (loadingUi || !(tooltipFontCombo.SelectedItem is KeyValuePair<string, string> choice)) return;
                ApplyTooltipFontChoice(choice.Key);
            };
            top.Controls.Add(BuildTooltipFontControls(), 1, 6);
            PopulateTooltipFonts();
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "Affiliations field", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 7);
            top.Controls.Add(affiliationFieldCombo, 1, 7);
            affiliationFieldCombo.SelectionChangeCommitted += (sender, args) =>
            {
                if (loadingUi || !(affiliationFieldCombo.SelectedItem is KeyValuePair<string, string> choice)) return;
                if (choice.Key.Length == 0) RemoveInsensitive(uiSettings, "AffiliationFieldKey");
                else SetInsensitive(uiSettings, "AffiliationFieldKey", choice.Key);
                MarkDirty();
                uiStatus.Text = "Unsaved ui.json edits";
            };
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            top.Controls.Add(new Label { Text = "ACCT interface font", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 8);
            var interfaceFontRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            interfaceFontRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            interfaceFontRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var importInterfaceFont = new Button { Text = "Import font…", AutoSize = true };
            importInterfaceFont.Click += (sender, args) => ImportProfileFont(forInterface: true);
            interfaceFontRow.Controls.Add(interfaceFontCombo, 0, 0);
            interfaceFontRow.Controls.Add(importInterfaceFont, 1, 0);
            top.Controls.Add(interfaceFontRow, 1, 8);
            interfaceFontCombo.SelectionChangeCommitted += (sender, args) =>
            {
                if (loadingUi || !(interfaceFontCombo.SelectedItem is KeyValuePair<string, string> choice)) return;
                if (choice.Key == TooltipFontFileChoice) return;
                RemoveInsensitive(uiSettings, "InterfaceFontPath");
                if (choice.Key.Length == 0) RemoveInsensitive(uiSettings, "InterfaceFontFamily");
                else SetInsensitive(uiSettings, "InterfaceFontFamily", choice.Key);
                PopulateInterfaceFonts();
                MarkDirty();
                uiStatus.Text = "Unsaved ui.json edits";
            };
            PopulateInterfaceFonts();

            uiTranslations.Dock = DockStyle.Fill;
            uiTranslations.AllowUserToAddRows = false; uiTranslations.AllowUserToDeleteRows = false;
            uiTranslations.RowHeadersVisible = false; uiTranslations.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            uiTranslations.SelectionMode = DataGridViewSelectionMode.FullRowSelect; uiTranslations.MultiSelect = false;
            var groupColumn = new DataGridViewComboBoxColumn { Name = "Group", HeaderText = "Setting", FillWeight = 27, FlatStyle = FlatStyle.Flat };
            groupColumn.Items.AddRange("Game name", "Section label", "Character field label", "Affiliation filter label");
            uiTranslations.Columns.Add(groupColumn);
            uiTranslations.Columns.Add(new DataGridViewTextBoxColumn { Name = "FieldKey", HeaderText = "Label to rename", FillWeight = 28 });
            uiTranslations.Columns.Add(new DataGridViewTextBoxColumn { Name = "Language", HeaderText = "Language", FillWeight = 18 });
            uiTranslations.Columns.Add(new DataGridViewTextBoxColumn { Name = "Text", HeaderText = "Text", FillWeight = 45 });
            uiTranslations.CellMouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex < 0) return;
                var cell = uiTranslations.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if (!(cell is DataGridViewComboBoxCell) || cell.ReadOnly || cell != uiTranslations.CurrentCell) return;
                if (!uiTranslations.IsCurrentCellInEditMode && !uiTranslations.BeginEdit(false)) return;
                if (uiTranslations.EditingControl is ComboBox combo) combo.DroppedDown = true;
            };
            uiTranslations.CellValueChanged += UiTranslationCellValueChanged;
            uiTranslations.CellBeginEdit += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < uiTranslations.Rows.Count)
                    editingUiGroupBefore = Convert.ToString(uiTranslations.Rows[e.RowIndex].Cells["Group"].Value);
            };
            uiTranslations.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (uiTranslations.IsCurrentCellDirty && uiTranslations.CurrentCell is DataGridViewComboBoxCell)
                    uiTranslations.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
            var add = new Button { Text = "Add translation", AutoSize = true, Height = 28 };
            add.Click += (s, e) => AddUiTranslationRow();
            var remove = new Button { Text = "Remove selected", AutoSize = true, Height = 28 };
            remove.Click += (s, e) => RemoveUiTranslationRow();
            var skillMetadata = new Button { Text = "Edit skill metadata fields…", AutoSize = true, Height = 28 };
            skillMetadata.Click += (s, e) => EditSkillMetadataSettings();
            var editUiJson = new Button { Text = "Edit ui.json…", AutoSize = true, Height = 28 };
            editUiJson.Click += (s, e) => EditUiJson();
            buttons.Controls.Add(add); buttons.Controls.Add(remove); buttons.Controls.Add(skillMetadata); buttons.Controls.Add(editUiJson);
            uiStatus.Dock = DockStyle.Bottom; uiStatus.Height = 24; uiStatus.TextAlign = ContentAlignment.MiddleLeft;
            var translationHint = new Label
            {
                Text = "Double-click Text to edit a saved translation. To choose a different label or language, use Add translation.",
                Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.MiddleLeft
            };
            panel.Controls.Add(uiTranslations); panel.Controls.Add(buttons); panel.Controls.Add(uiStatus);
            panel.Controls.Add(translationHint); panel.Controls.Add(top);
            page.Controls.Add(panel); return page;
        }

        private void PopulateUiEditor()
        {
            LoadMetadataDefinitions();
            RefreshMetadataLabels();
            loadingUi = true;
            uiTranslations.Rows.Clear();
            editedUiGroups.Clear();
            alternateNameIconPath.Text = TryGetInsensitive(uiSettings, "AlternateNameIconPath", out object iconPath)
                && iconPath is string icon ? icon : "";
            showSkillsOnCharacterCard.Checked =
                !TryGetInsensitive(uiSettings, "ShowSkillsOnCharacterCard", out object showSkills) || !Equals(showSkills, false);
            PopulateTooltipFonts();
            PopulateInterfaceFonts();
            AddTranslations("GameName", "Game name", nested: false);
            AddTranslations("SectionLabels", "Section label", nested: true);
            AddTranslations("CharacterFieldLabels", "Character field label", nested: true);
            AddTranslations("AffiliationFilterLabels", "Affiliation filter label", nested: true);
            SortUiTranslations();
            loadingUi = false;
        }

        private void PopulateTooltipFonts()
        {
            if (installedTooltipFonts == null)
            {
                using (var installed = new System.Drawing.Text.InstalledFontCollection())
                    installedTooltipFonts = installed.Families.Select(family => family.Name)
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            }

            string saved = TryGetInsensitive(uiSettings, "TooltipFontFamily", out object value) && value is string familyName
                ? familyName.Trim()
                : "";
            var choices = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("", "GoNotoKurrent (default)"),
                new KeyValuePair<string, string>("system", "Windows interface font")
            };
            choices.AddRange(installedTooltipFonts.Where(name => !name.Equals("system", StringComparison.OrdinalIgnoreCase))
                .Select(name => new KeyValuePair<string, string>(name, name)));
            int selected = choices.FindIndex(choice => choice.Key.Equals(saved, StringComparison.OrdinalIgnoreCase));
            if (TryGetInsensitive(uiSettings, "TooltipFontPath", out object imported) && imported is string relative && !string.IsNullOrWhiteSpace(relative))
            {
                selected = choices.Count;
                choices.Add(new KeyValuePair<string, string>(TooltipFontFileChoice, "Imported — " + relative));
            }
            if (selected < 0)
            {
                selected = choices.Count;
                choices.Add(new KeyValuePair<string, string>(saved, saved + " (not installed)"));
            }

            tooltipFontCombo.Items.Clear();
            tooltipFontCombo.Items.AddRange(choices.Cast<object>().ToArray());
            tooltipFontCombo.SelectedIndex = selected;
        }

        private void PopulateInterfaceFonts()
        {
            string saved = TryGetInsensitive(uiSettings, "InterfaceFontFamily", out object value)
                ? (value as string)?.Trim() ?? "" : "";
            var choices = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("", "ACCT default")
            };
            choices.AddRange(installedTooltipFonts.Select(name => new KeyValuePair<string, string>(name, name)));
            int selected = choices.FindIndex(choice => choice.Key.Equals(saved, StringComparison.OrdinalIgnoreCase));
            if (TryGetInsensitive(uiSettings, "InterfaceFontPath", out object imported) &&
                imported is string relative && !string.IsNullOrWhiteSpace(relative))
            {
                selected = choices.Count;
                choices.Add(new KeyValuePair<string, string>(TooltipFontFileChoice, "Imported — " + relative));
            }
            if (selected < 0)
            {
                selected = choices.Count;
                choices.Add(new KeyValuePair<string, string>(saved, saved + " (not installed)"));
            }
            interfaceFontCombo.Items.Clear();
            interfaceFontCombo.Items.AddRange(choices.Cast<object>().ToArray());
            interfaceFontCombo.SelectedIndex = selected;
        }

        private void AddTranslations(string property, string displayGroup, bool nested)
        {
            if (!TryGetInsensitive(uiSettings, property, out object value) || value == null) return;
            var map = value as Dictionary<string, object>;
            if (map == null) { uiStatus.Text = property + " is not a translation object. Use Edit ui.json… to review it."; return; }
            foreach (var pair in map)
            {
                if (!nested)
                {
                    if (pair.Value is string text) AddUiRow(displayGroup, "", pair.Key, text, lockTarget: true);
                    else uiStatus.Text = property + "." + pair.Key + " is not text. Use Edit ui.json… to review it.";
                    continue;
                }
                var languages = pair.Value as Dictionary<string, object>;
                if (languages == null) { uiStatus.Text = property + "." + pair.Key + " is not a language-to-text object. Use Edit ui.json… to review it."; continue; }
                foreach (var language in languages)
                    if (language.Value is string text) AddUiRow(displayGroup, pair.Key, language.Key, text, lockTarget: true);
                    else uiStatus.Text = property + "." + pair.Key + "." + language.Key + " is not text. Use Edit ui.json… to review it.";
            }
        }

        private int AddUiRow(string group, string key, string language, string text, bool lockTarget = false)
        {
            int index = uiTranslations.Rows.Add(group, null, null, text);
            var row = uiTranslations.Rows[index];
            SetLabelChoices(row, key);
            var languages = translationLanguages.Any(choice => choice.Key == language)
                ? translationLanguages
                : translationLanguages.Concat(new[] { new KeyValuePair<string, string>(language, language) }).ToArray();
            var languageCell = new DataGridViewComboBoxCell
            {
                DisplayMember = "Value", ValueMember = "Key", FlatStyle = FlatStyle.Flat,
                DataSource = languages
            };
            row.Cells["Language"] = languageCell;
            languageCell.Value = language;
            if (lockTarget) LockUiTranslationTarget(row);
            return index;
        }

        private static void LockUiTranslationTarget(DataGridViewRow row)
        {
            foreach (string column in new[] { "Group", "FieldKey", "Language" })
            {
                var cell = row.Cells[column];
                cell.ReadOnly = true;
                if (cell is DataGridViewComboBoxCell combo) combo.DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing;
            }
        }

        private void SortUiTranslations()
        {
            if (uiTranslations.Rows.Count < 2) return;
            var groups = ((DataGridViewComboBoxColumn)uiTranslations.Columns["Group"]).Items;
            var languageOrder = translationLanguages.Select((choice, index) => new { choice.Key, Index = index })
                .ToDictionary(choice => choice.Key, choice => choice.Index, StringComparer.OrdinalIgnoreCase);
            var ordered = uiTranslations.Rows.Cast<DataGridViewRow>()
                .OrderBy(row => row.Cells["Group"].ReadOnly ? groups.IndexOf(row.Cells["Group"].Value) : groups.Count)
                .ThenBy(row => row.Cells["Group"].ReadOnly ? Convert.ToString(row.Cells["FieldKey"].Value) : "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Cells["Group"].ReadOnly && languageOrder.TryGetValue(Convert.ToString(row.Cells["Language"].Value), out int index)
                    ? index : languageOrder.Count)
                .ThenBy(row => row.Cells["Group"].ReadOnly ? Convert.ToString(row.Cells["Language"].Value) : "", StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (ordered.Select((row, index) => row.Index == index).All(inOrder => inOrder)) return;

            var positions = ordered.Select((row, index) => new { Row = row, Index = index })
                .ToDictionary(entry => entry.Row, entry => entry.Index);
            var currentCell = uiTranslations.CurrentCell;
            uiTranslations.Sort(Comparer<DataGridViewRow>.Create((left, right) => positions[left].CompareTo(positions[right])));
            if (currentCell != null) uiTranslations.CurrentCell = currentCell;
        }

        private static void SetLabelChoices(DataGridViewRow row, string key)
        {
            var choices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            switch (Convert.ToString(row.Cells["Group"].Value))
            {
                case "Section label":
                    choices.Add("howToObtain", "Recruitment (How to obtain)");
                    choices.Add("characterClear", "Character clear");
                    choices.Add("cgList", "CG list / Events");
                    choices.Add("statistics", "Statistics");
                    choices.Add("otherNotes", "Other notes");
                    choices.Add("biography", "Biography");
                    break;
                case "Character field label":
                    choices.Add("name", "Name");
                    choices.Add("skill", "Skill");
                    break;
                case "Affiliation filter label":
                    choices.Add("all", "All affiliations");
                    choices.Add("selected", "Selected affiliations ({count})");
                    break;
                default:
                    row.Cells["FieldKey"] = new DataGridViewTextBoxCell();
                    row.Cells["FieldKey"].ReadOnly = true;
                    return;
            }
            if (!string.IsNullOrEmpty(key) && !choices.ContainsKey(key))
                choices.Add(key, key);
            var cell = new DataGridViewComboBoxCell
            {
                FlatStyle = FlatStyle.Flat, DisplayMember = "Value", ValueMember = "Key",
                DataSource = choices.ToArray()
            };
            row.Cells["FieldKey"] = cell;
            cell.ReadOnly = false;
            cell.Value = choices.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) ?? choices.Keys.First();
        }

        private void AddUiTranslationRow()
        {
            int row = AddUiRow("Section label", "howToObtain", "default", "");
            uiTranslations.CurrentCell = uiTranslations.Rows[row].Cells["Group"];
            uiTranslations.BeginEdit(true);
        }

        private void RemoveUiTranslationRow()
        {
            if (uiTranslations.CurrentRow == null || uiTranslations.CurrentRow.IsNewRow) return;
            MarkUiGroupEdited(Convert.ToString(uiTranslations.CurrentRow.Cells["Group"].Value));
            uiTranslations.Rows.Remove(uiTranslations.CurrentRow);
            MarkDirty();
        }

        private void UiTranslationCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (loadingUi || e.ColumnIndex < 0 || e.RowIndex < 0 || e.RowIndex >= uiTranslations.Rows.Count) return;
            MarkUiGroupEdited(editingUiGroupBefore);
            MarkUiGroupEdited(Convert.ToString(uiTranslations.Rows[e.RowIndex].Cells["Group"].Value));
            editingUiGroupBefore = null;
            if (uiTranslations.Columns[e.ColumnIndex].Name == "Group")
            {
                loadingUi = true;
                try { SetLabelChoices(uiTranslations.Rows[e.RowIndex], null); }
                finally { loadingUi = false; }
            }
            StoreUiEditor();
            RefreshMetadataLabels();
            MarkDirty();
        }

        private void MarkUiGroupEdited(string displayGroup)
        {
            string property = PropertyForUiGroup(displayGroup);
            if (!string.IsNullOrEmpty(property)) editedUiGroups.Add(property);
        }

        private static string PropertyForUiGroup(string displayGroup)
        {
            if (string.Equals(displayGroup, "Game name", StringComparison.OrdinalIgnoreCase)) return "GameName";
            if (string.Equals(displayGroup, "Section label", StringComparison.OrdinalIgnoreCase)) return "SectionLabels";
            if (string.Equals(displayGroup, "Character field label", StringComparison.OrdinalIgnoreCase)) return "CharacterFieldLabels";
            if (string.Equals(displayGroup, "Affiliation filter label", StringComparison.OrdinalIgnoreCase)) return "AffiliationFilterLabels";
            return null;
        }

        private static string UiGroupForProperty(string property)
        {
            if (string.Equals(property, "GameName", StringComparison.OrdinalIgnoreCase)) return "Game name";
            if (string.Equals(property, "SectionLabels", StringComparison.OrdinalIgnoreCase)) return "Section label";
            if (string.Equals(property, "CharacterFieldLabels", StringComparison.OrdinalIgnoreCase)) return "Character field label";
            if (string.Equals(property, "AffiliationFilterLabels", StringComparison.OrdinalIgnoreCase)) return "Affiliation filter label";
            return null;
        }

        private void StoreUiEditor(List<string> problems = null)
        {
            uiTranslations.EndEdit();
            foreach (string property in new[] { "GameName", "SectionLabels", "CharacterFieldLabels", "AffiliationFilterLabels" })
            {
                bool edited = editedUiGroups.Contains(property);
                if (!edited && problems == null) continue;
                string group = UiGroupForProperty(property);
                bool gameName = property == "GameName";
                var rows = uiTranslations.Rows.Cast<DataGridViewRow>()
                    .Where(row => string.Equals(Convert.ToString(row.Cells["Group"].Value), group, StringComparison.OrdinalIgnoreCase))
                    .Select(row => new
                    {
                        Number = row.Index + 1,
                        Key = gameName ? "" : Convert.ToString(row.Cells["FieldKey"].Value).Trim(),
                        Language = Convert.ToString(row.Cells["Language"].Value).Trim(),
                        Text = Convert.ToString(row.Cells["Text"].Value)
                    })
                    .Where(row => (gameName || row.Key.Length > 0) && row.Language.Length > 0 && row.Text.Length > 0);
                var map = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                bool hasDuplicates = false;
                foreach (var label in rows.GroupBy(row => row.Key, StringComparer.OrdinalIgnoreCase))
                {
                    var languages = gameName ? map : new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    foreach (var translation in label.GroupBy(row => row.Language, StringComparer.OrdinalIgnoreCase))
                    {
                        var first = translation.First();
                        languages.Add(first.Language, first.Text);
                        foreach (var duplicate in translation.Skip(1))
                        {
                            hasDuplicates = true;
                            string field = gameName ? property : property + "." + label.Key;
                            problems?.Add("ui.json " + field + "." + first.Language +
                                " has duplicate translations in rows " + first.Number + " and " + duplicate.Number +
                                " of the Game settings table. Keep one translation for this language.");
                        }
                    }
                    if (!gameName) map.Add(label.Key, languages);
                }
                if (!edited || hasDuplicates) continue;
                if (map.Count == 0) RemoveInsensitive(uiSettings, property);
                else SetInsensitive(uiSettings, property, map);
            }
        }

        private static void SetInsensitive(Dictionary<string, object> dictionary, string key, object value)
        {
            string existing = dictionary.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (existing != null) { dictionary[existing] = value; return; }
            dictionary[key] = value;
        }

        private static void RemoveInsensitive(Dictionary<string, object> dictionary, string key)
        {
            string existing = dictionary.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (existing != null) dictionary.Remove(existing);
        }

        private void BrowseUiIcon()
        {
            using (var dialog = new OpenFileDialog { Title = "Choose the alternate-name icon", Filter = "Image files (*.png; *.jpg; *.jpeg; *.webp; *.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp" })
                if (EditorDialogs.ChooseFile(this, dialog, requireFile: true) == DialogResult.OK)
                {
                    string baseFolder = string.IsNullOrWhiteSpace(filePath) ? dialog.InitialDirectory : Path.GetDirectoryName(filePath);
                    alternateNameIconPath.Text = MakeRelativePath(baseFolder, dialog.FileName);
                }
        }

        private static string MakeRelativePath(string baseFolder, string targetPath)
        {
            if (string.IsNullOrWhiteSpace(baseFolder)) return targetPath;
            try
            {
                Uri baseUri = new Uri(Path.GetFullPath(baseFolder) + Path.DirectorySeparatorChar);
                Uri target = new Uri(Path.GetFullPath(targetPath));
                return Uri.UnescapeDataString(baseUri.MakeRelativeUri(target).ToString()).Replace('/', Path.DirectorySeparatorChar);
            }
            catch { return targetPath; }
        }

        private void EditUiJson()
        {
            var problems = new List<string>();
            StoreUiEditor(problems);
            if (problems.Count > 0)
            {
                EditorDialogs.Notice(this, FormatValidationProblems(problems), "Duplicate translations", SystemIcons.Warning);
                return;
            }
            using (var dialog = new UiJsonDialog(PrettyJson(uiSettings)))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var edited = serializer.Deserialize<Dictionary<string, object>>(dialog.JsonText);
                if (edited == null) throw new InvalidDataException("The ui.json root must be a JSON object.");
                // The editor and tracker read the canonical key when resolving metadata definitions.
                if (!TryGetInsensitive(edited, "MetadataFields", out object metadataFields))
                    metadataFields = new List<object>();
                RemoveInsensitive(edited, "MetadataFields");
                uiSettings.Clear();
                uiSettings["MetadataFields"] = metadataFields;
                foreach (var pair in edited) uiSettings[pair.Key] = pair.Value;
                PopulateUiEditor();
                uiStatus.Text = "ui.json edits applied. Save the profile to write the file.";
                dirty = true; UpdateDirtyStatus();
            }
        }

        private void EditSkillMetadataSettings()
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                EditorDialogs.Notice(this, "Open a game profile first.", "No profile open");
                return;
            }
            StoreUiEditor();
            var definitions = new List<Dictionary<string, object>>();
            var originalKeys = new Dictionary<Dictionary<string, object>, string>();
            if (TryGetInsensitive(uiSettings, "SkillMetadataFields", out object value))
            {
                var entries = AsObjectList(value);
                if (entries != null)
                    foreach (object entry in entries)
                        if (entry is Dictionary<string, object> definition)
                        {
                            var editable = new Dictionary<string, object>(definition);
                            definitions.Add(editable);
                            originalKeys.Add(editable, GetString(definition, "Key"));
                        }
            }
            using (var dialog = new SkillMetadataSettingsDialog(definitions))
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var renames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var definition in definitions)
            {
                string newKey = GetString(definition, "Key");
                if (originalKeys.TryGetValue(definition, out string oldKey) &&
                    !string.IsNullOrWhiteSpace(oldKey) && !string.Equals(oldKey, newKey, StringComparison.Ordinal))
                {
                    if (originalKeys.Values.Count(key => string.Equals(key, oldKey, StringComparison.Ordinal)) > 1)
                    {
                        EditorDialogs.Notice(this, "The original key '" + oldKey + "' was defined more than once. Remove the duplicate definition before renaming.",
                            "Could not rename skill metadata", SystemIcons.Warning);
                        return;
                    }
                    renames.Add(oldKey, newKey);
                }
            }
            StoreCurrent();
            string conflict = RenameSkillMetadataValues(renames);
            if (conflict != null)
            {
                EditorDialogs.Notice(this, conflict, "Could not rename skill metadata", SystemIcons.Warning);
                return;
            }
            SetInsensitive(uiSettings, "SkillMetadataFields", definitions.Cast<object>().ToList());
            uiStatus.Text = "Skill metadata fields updated. Save the profile to write ui.json.";
            MarkDirty();
            RenderCurrent();
        }

        private string RenameSkillMetadataValues(Dictionary<string, string> renames)
        {
            if (renames.Count == 0) return null;
            var updates = new Dictionary<Dictionary<string, object>, Dictionary<string, object>>();
            foreach (var character in characters)
            {
                if (!character.TryGetValue("Skills", out object rawSkills)) continue;
                var skills = AsObjectList(rawSkills);
                if (skills == null) continue;
                foreach (var skill in skills.OfType<Dictionary<string, object>>())
                {
                    if (!skill.TryGetValue("Metadata", out object rawMetadata) ||
                        !(rawMetadata is Dictionary<string, object> metadata) || !metadata.Keys.Any(renames.ContainsKey)) continue;
                    var updated = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var entry in metadata)
                    {
                        string key = renames.TryGetValue(entry.Key, out string replacement) ? replacement : entry.Key;
                        if (updated.ContainsKey(key))
                            return GetString(character, "Name") + " — " + GetString(skill, "Name") +
                                " already has a value for '" + key + "'. Choose a different key to preserve both values.";
                        updated.Add(key, entry.Value);
                    }
                    updates.Add(skill, updated);
                }
            }
            // Apply only after checking every character, so a conflict cannot leave a partial rename.
            foreach (var update in updates)
                update.Key["Metadata"] = update.Value;
            return null;
        }

        private void AddField(TableLayoutPanel table, string label, string key, int height, bool multiline = false)
        {

            int row = table.RowCount++; table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            var fieldLabel = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft };
            metadataLabels[fieldLabel] = key;
            fieldLabel.Tag = label;
            table.Controls.Add(fieldLabel, 0, row);
            var box = AddFieldControl(key, multiline); box.Dock = DockStyle.Fill; table.Controls.Add(box, 1, row);
        }
        private string ResolveMetadataLabel(string key, string fallback)
        {
            string language = labelLanguage.SelectedItem is KeyValuePair<string, string> selectedLanguage ? selectedLanguage.Key : "en";
            if (TryGetInsensitive(uiSettings, "CharacterFieldLabels", out object labels) &&
                labels is Dictionary<string, object> map &&
                TryGetInsensitive(map, key, out object entry) &&
                entry is Dictionary<string, object> translations)
            {
                foreach (string candidate in new[] { language, "default" }.Distinct())
                    if (TryGetInsensitive(translations, candidate, out object value) &&
                        value is string text && !string.IsNullOrWhiteSpace(text))
                        return text;
            }
            return fallback;
        }

        private void RefreshMetadataLabels()
        {
            foreach (var pair in metadataLabels)
                pair.Key.Text = ResolveMetadataLabel(pair.Value, Convert.ToString(pair.Key.Tag));
        }

        private void AddBooleanField(TableLayoutPanel table, string key, string text)
        {
            int row = table.RowCount++; table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            var box = new CheckBox { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
            box.CheckedChanged += (s, e) =>
            {
                var record = GetEditableCharacter();
                if (record == null) return;
                SetBoolean(record, key, box.Checked);
                MarkDirty();
            };
            booleanFields[key] = box;
            table.Controls.Add(box, 1, row);
        }
        private TextBox AddFieldControl(string key, bool multiline)
        {
            var box = new TextBox { Multiline = multiline, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None, AcceptsReturn = multiline, Dock = DockStyle.Fill };
            box.TextChanged += (s, e) =>
            {
                var record = GetEditableCharacter();
                if (record == null) return;
                if (key == "Name" && !pendingCharacterRenames.ContainsKey(record))
                    pendingCharacterRenames.Add(record, GetString(record, "Name"));
                SetString(record, key, ToStoredLineEndings(box.Text));
                MarkDirty();
            };
            if (key == "Name")
                box.Validated += (s, e) => CommitCharacterRenames();
            fields[key] = box;
            return box;
        }
        private void AddPathRow(TableLayoutPanel table, int row, string label, string key)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            var box = AddFieldControl(key, false); table.Controls.Add(box, 1, row);
            var browse = new Button { Text = "Browse…", Dock = DockStyle.Fill, Tag = key };
            browse.Click += (s, e) => BrowseImage((string)((Button)s).Tag); table.Controls.Add(browse, 2, row);
            var import = new Button { Text = "Import image…", AutoSize = true, Dock = DockStyle.Fill };
            import.Click += (s, e) => ImportImage(box, key == "ThumbnailPath" ? Path.Combine("images", "thumbnails") : "images");
            table.Controls.Add(import, 3, row);
        }
        private void AddBackgroundRow(TableLayoutPanel table, int row)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            table.Controls.Add(new Label { Text = "Image background", AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            imageBackground.Dock = DockStyle.Top;
            imageBackground.DisplayMember = "Value";
            foreach (var choice in backgroundChoices) imageBackground.Items.Add(choice);
            imageBackground.SelectedIndex = 0;
            imageBackground.Enabled = false;
            imageBackground.SelectedIndexChanged += (s, e) =>
            {
                if (loading || currentIndex < 0 || imageBackground.SelectedIndex < 0) return;
                var choice = (KeyValuePair<string, string>)imageBackground.SelectedItem;
                SetString(characters[currentIndex], "ImageBackground", choice.Key);
                MarkDirty();
            };
            table.Controls.Add(imageBackground, 1, row);
            table.SetColumnSpan(imageBackground, 3);
        }

        private void ShowImageBackground(Dictionary<string, object> record)
        {
            if (imageBackground.Items.Count > backgroundChoices.Length)
                imageBackground.Items.RemoveAt(backgroundChoices.Length);
            string value = record == null ? "" : GetString(record, "ImageBackground");
            int index = Array.FindIndex(backgroundChoices, choice => string.Equals(choice.Key, value, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                index = imageBackground.Items.Add(new KeyValuePair<string, string>(value, "Unrecognized value (" + value + ")"));
            imageBackground.SelectedIndex = index;
            imageBackground.Enabled = record != null;
        }
        private void AddNumber(FlowLayoutPanel parent, string label, string key, NumericUpDown box)
        {
            var pair = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
            pair.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
            box.Width = 100; box.Minimum = -10000; box.Maximum = 10000;
            box.ValueChanged += (s, e) =>
            {
                var record = GetEditableCharacter();
                if (record == null) return;
                var thumbnail = record.TryGetValue("Thumbnail", out object value)
                    ? value as Dictionary<string, object> : null;
                if (thumbnail == null)
                {
                    thumbnail = new Dictionary<string, object>();
                    record["Thumbnail"] = thumbnail;
                }
                thumbnail[key] = (int)box.Value;
                MarkDirty();
            };
            pair.Controls.Add(box);
            parent.Controls.Add(pair);
        }
        private static NumericUpDown NumberBox() { return new NumericUpDown { DecimalPlaces = 0, ThousandsSeparator = false }; }
        private static void AddButton(FlowLayoutPanel panel, string label, Action action)
        { var button = new Button { Text = label, AutoSize = true, Height = 29 }; button.Click += (s, e) => action(); panel.Controls.Add(button); }

        private void ChooseAndOpen()
        {
            using (var dialog = new OpenFileDialog { Title = "Open a game profile", Filter = "JSON files|*.json|Standard profile files|characters.json;ui.json;routes.json;game_progress.json" })
                if (EditorDialogs.ChooseFile(this, dialog, requireFile: true) == DialogResult.OK) OpenFile(dialog.FileName);
        }
        private void NewCustomGame()
        {
            using (var dialog = new Form { Text = "New custom game", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(490, 182), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var name = new TextBox { Left = 14, Top = 32, Width = 458 };
                var folder = new TextBox { Left = 14, Top = 91, Width = 370, ReadOnly = true };
                var browse = new Button { Text = "Browse…", Left = 390, Top = 89, Width = 82 };
                var create = new Button { Text = "Create game", Left = 284, Top = 138, Width = 99, Enabled = false };
                var cancel = new Button { Text = "Cancel", Left = 390, Top = 138, Width = 82, DialogResult = DialogResult.Cancel };
                EventHandler update = (s, e) => create.Enabled = !string.IsNullOrWhiteSpace(name.Text) && folder.TextLength > 0;
                name.TextChanged += update;
                folder.TextChanged += update;
                browse.Click += (s, e) =>
                {
                    using (var picker = new FolderBrowserDialog { Description = "Choose or create the folder for this game's files.", SelectedPath = folder.Text })
                        if (picker.ShowDialog(dialog) == DialogResult.OK) folder.Text = picker.SelectedPath;
                };
                create.Click += (s, e) =>
                {
                    try
                    {
                        if (!ConfirmDiscard()) return;
                        string path = CreateGameFiles(name.Text.Trim(), folder.Text);
                        LoadProfile(path);
                        firstSavePending = true;
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex) { EditorDialogs.Notice(dialog, ex.Message, "Could not create the game", SystemIcons.Warning); }
                };
                dialog.Controls.AddRange(new Control[] { name, new Label { Text = "Game name", Left = 14, Top = 12, AutoSize = true },
                    folder, new Label { Text = "Game folder (characters.json and ui.json will be created here)", Left = 14, Top = 71, AutoSize = true },
                    browse, create, cancel });
                dialog.AcceptButton = create;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }
            tabs.SelectedIndex = 0;
            fields["Name"].Focus();
            fields["Name"].SelectAll();
        }

        private string CreateGameFiles(string name, string folder)
        {
            string database = Path.Combine(folder, "characters.json");
            string ui = Path.Combine(folder, "ui.json");
            foreach (string path in new[] { database, ui, Path.Combine(folder, "routes.json"), Path.Combine(folder, GameProgressFileName) })
                if (File.Exists(path) || Directory.Exists(path))
                    throw new IOException("This folder already contains " + Path.GetFileName(path) + ". Choose another game folder.");
            var created = new List<string>();
            try
            {
                var gameUi = new { GameName = new Dictionary<string, string> { ["default"] = name }, MetadataFields = new object[0] };
                foreach (var item in new[] { new { Path = database, Json = PrettyJson(new[] { NewCharacterRecord() }) },
                    new { Path = ui, Json = PrettyJson(gameUi) } })
                {
                    using (var stream = new FileStream(item.Path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        created.Add(item.Path);
                        using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.WriteLine(item.Json);
                    }
                }
            }
            catch { foreach (var path in created) File.Delete(path); throw; }
            return database;
        }

        private void OpenFile(string path)
        {
            if (!ConfirmDiscard()) return;
            try { LoadProfile(path); }
            catch (Exception ex)
            {
                ShowSaveMessage("Open failed", "Could not open the game profile.\r\n\r\n" + ex.Message,
                    SystemIcons.Error, new Button { Text = "OK", DialogResult = DialogResult.OK });
            }
        }

        private void LoadProfile(string path)
        {
                string selectedPath = Path.GetFullPath(path);
                string selectedName = Path.GetFileName(selectedPath);
                string pairedCharactersPath = IsCompanionFile(selectedName)
                    ? Path.Combine(Path.GetDirectoryName(selectedPath), "characters.json") : selectedPath;
                string pairedUiPath = Path.Combine(Path.GetDirectoryName(pairedCharactersPath), "ui.json");
                string pairedRoutesPath = Path.Combine(Path.GetDirectoryName(pairedCharactersPath), "routes.json");
                string pairedProgressPath = Path.Combine(Path.GetDirectoryName(pairedCharactersPath), GameProgressFileName);
                var versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string loadedCharactersText = ProfileFileVersion.ReadText(pairedCharactersPath, versions);
                if (loadedCharactersText == null)
                    throw new FileNotFoundException("Missing character database: " + pairedCharactersPath, pairedCharactersPath);

                JsonDuplicateKeyValidation.RejectDuplicateProperties(loadedCharactersText, pairedCharactersPath);
                object root = serializer.DeserializeObject(loadedCharactersText); var array = root as object[];
                if (array == null) throw new InvalidDataException("The JSON root must be a character list.");
                var loadedCharacters = new List<Dictionary<string, object>>();
                foreach (object entry in array)
                {
                    var record = entry as Dictionary<string, object>;
                    if (record == null) throw new InvalidDataException("Every character entry must be an object.");
                    loadedCharacters.Add(record);
                }
                string loadedUiText = ProfileFileVersion.ReadText(pairedUiPath, versions) ?? "{}";
                JsonDuplicateKeyValidation.RejectDuplicateProperties(loadedUiText, pairedUiPath);
                var uiRoot = serializer.DeserializeObject(loadedUiText) as Dictionary<string, object>;
                if (uiRoot == null) throw new InvalidDataException("The ui.json root must be a JSON object.");

                var loadedRoutes = ReadRoutes(pairedRoutesPath, ProfileFileVersion.ReadText(pairedRoutesPath, versions));
                string loadedProgressText = ProfileFileVersion.ReadText(pairedProgressPath, versions);
                if (loadedProgressText != null)
                    JsonDuplicateKeyValidation.RejectDuplicateProperties(loadedProgressText, pairedProgressPath);
                var loadedProgress = GameProgressDefinition.Read(loadedProgressText, serializer);
                ValidateGameProgressDefinition(loadedProgress);
                search.Clear();
                currentIndex = -1;
                LoadRouteList(loadedRoutes);
                gameProgress = loadedProgress;
                originalGameProgressJson = loadedProgressText;
                rawJsonDrafts.Clear();
                pendingCharacterRenames.Clear();
                gameProgressCharacterRenames.Clear();
                upgradedProgressTargets.Clear();
                characters.Clear(); characters.AddRange(loadedCharacters);
                bool upgradedLinks = UpgradeLegacyProgressLinks(gameProgress.Tabs);
                uiSettings.Clear(); foreach (var pair in uiRoot) uiSettings[pair.Key] = pair.Value;
                filePath = pairedCharactersPath; uiFilePath = pairedUiPath; dirty = false;
                loadedFileVersions = versions;
                firstSavePending = false;
                firstSaveNotice.Visible = false;
                workspaceSaveNotice.Visible = false;
                Text = "ACCT Database Editor — " + Path.GetFileName(Path.GetDirectoryName(filePath));
                fileStatus.Text = filePath; RefreshRoster(); if (characters.Count > 0) roster.SelectedIndex = 0; else RenderCurrent();
                PopulateUiEditor();
                uiStatus.Text = (File.Exists(uiFilePath) ? uiFilePath : uiFilePath + " (will be created on save)");
                if (upgradedLinks) MarkDirty();
                RefreshGameProgressPreview(preserveProgress: false);
        }
        private void RefreshRoster(bool renderUnchangedSelection = true)
        {
            int previousIndex = currentIndex;
            loading = true;
            roster.BeginUpdate(); roster.Items.Clear(); rosterIndices.Clear();
            for (int i = 0; i < characters.Count; i++)
            {
                string name = GetString(characters[i], "Name");
                if (name.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)
                { rosterIndices.Add(i); roster.Items.Add(name.Length == 0 ? "(unnamed character)" : name); }
            }
            roster.EndUpdate();
            int visibleIndex = rosterIndices.IndexOf(currentIndex);
            if (visibleIndex >= 0) roster.SelectedIndex = visibleIndex;
            else if (roster.Items.Count > 0) { roster.SelectedIndex = 0; currentIndex = rosterIndices[0]; }
            else { currentIndex = -1; }
            loading = false;
            if (renderUnchangedSelection || currentIndex != previousIndex)
                RenderCurrent();
        }
        private void Roster_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            StoreCurrent();
            int visibleIndex = roster.SelectedIndex;
            currentIndex = visibleIndex < 0 || visibleIndex >= rosterIndices.Count ? -1 : rosterIndices[visibleIndex];
            RenderCurrent();
        }
        private void RenderCurrent()
        {
            RefreshMetadataLabels();
            loading = true;
            var record = currentIndex >= 0 && currentIndex < characters.Count ? characters[currentIndex] : null;
            foreach (var pair in fields) pair.Value.Text = record == null ? "" : ToWindowsLineEndings(GetString(record, pair.Key));
            ShowImageBackground(record);
            ShowAvailableRoutes(record);
            foreach (var pair in booleanFields) pair.Value.Checked = record != null && GetBoolean(record, pair.Key);
            cgStatus.Text = record == null ? "No character selected." : "CG entries: " + CountArray(record, "CGList");
            ShowMetadataValues();
            var thumbnail = record != null && record.TryGetValue("Thumbnail", out object tn) ? tn as Dictionary<string, object> : null;
            cropX.Value = ClampNumber(thumbnail, "CropOffsetX"); cropY.Value = ClampNumber(thumbnail, "CropOffsetY"); cropSize.Value = ClampNumber(thumbnail, "CropSize");
            checklistStatus.Text = record == null ? "No character selected." :
                "Recruitment steps: " + CountArray(record, "CaptureRequirements") + "    Character-clear steps: " + CountArray(record, "Requirements");
            RefreshRawCharacterJson(record);
            loading = false;
        }
        private void RefreshRawCharacterJson(Dictionary<string, object> record)
        {
            bool wasLoading = loading;
            loading = true;
            try
            {
                if (record != null && rawJsonDrafts.TryGetValue(record, out var draft))
                {
                    rawJsonOriginalText = draft.Original;
                    rawJson.Text = draft.Text;
                }
                else
                {
                    rawJsonOriginalText = record == null ? "" : PrettyJson(record);
                    rawJson.Text = rawJsonOriginalText;
                }
            }
            finally { loading = wasLoading; }
        }
        private Dictionary<string, object> GetEditableCharacter()
        {
            return !loading && currentIndex >= 0 && currentIndex < characters.Count ? characters[currentIndex] : null;
        }
        // The other character fields update the record as they change. The metadata grid
        // can still have a pending cell edit when the user searches, switches or saves.
        private void StoreCurrent()
        {
            if (GetEditableCharacter() != null) metadataValues.EndEdit();
            CommitCharacterRenames();
        }

        // WinForms edit controls require CRLF to render a JSON LF as a visible line break.
        private static string ToWindowsLineEndings(string value)
        {
            return (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }

        // Store a canonical LF in JSON-backed text; this remains a real newline after serialization.
        private static string ToStoredLineEndings(string value)
        {
            return (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        }
        private void EditCgEntries() => EditRequirements("CGList", "Events and CG entries");
        private static List<Dictionary<string, object>> GetCgEntries(Dictionary<string, object> record)
        {
            var result = new List<Dictionary<string, object>>();
            if (!record.TryGetValue("CGList", out object value)) return result;
            var entries = AsObjectList(value);
            if (entries == null) return result;
            foreach (object entry in entries)
            {
                if (entry is string text)
                {
                    result.Add(new Dictionary<string, object> { ["Description"] = text, ["IsDone"] = false, ["IsNote"] = false, ["IsAlternative"] = false, ["SubNotes"] = new List<object>() });
                }
                else if (entry is Dictionary<string, object> structured)
                    result.Add(structured);
            }
            return result;
        }
        private void EditStatisticsContent()
        {
            if (currentIndex < 0) return;
            StoreCurrent();
            var record = characters[currentIndex];
            var blocks = CopyRecords(GetObjectList(record, "StatisticsContent"));
            using (var dialog = new StatisticsContentDialog(blocks))
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            record["StatisticsContent"] = blocks.Cast<object>().ToList();
            MarkDirty();
            RenderCurrent();
        }

        private List<Dictionary<string, object>> CopyRecords(List<Dictionary<string, object>> entries)
        {
            // Copy nested data so pending edits cannot mutate the current profile.
            return serializer.Deserialize<List<Dictionary<string, object>>>(serializer.Serialize(entries));
        }

        private void EditSkills()
        {
            if (currentIndex < 0) return;
            StoreCurrent();
            var record = characters[currentIndex];
            var skills = GetSkills(record);
            using (var dialog = new SkillsDialog(skills, LoadSkillMetadataDefinitions()))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }
            record["Skills"] = skills.Cast<object>().ToList();
            dirty = true;
            RenderCurrent();
        }

        private List<Dictionary<string, object>> LoadSkillMetadataDefinitions()
        {
            var result = new List<Dictionary<string, object>>();
            StoreUiEditor();
            if (TryGetInsensitive(uiSettings, "SkillMetadataFields", out object value))
            {
                var entries = AsObjectList(value);
                if (entries != null)
                    foreach (object entry in entries)
                        if (entry is Dictionary<string, object> definition && !string.IsNullOrWhiteSpace(GetString(definition, "Key")))
                            result.Add(new Dictionary<string, object>(definition));
            }
            return result;
        }

        private static List<Dictionary<string, object>> GetSkills(Dictionary<string, object> record)
        {
            var result = new List<Dictionary<string, object>>();
            if (!record.TryGetValue("Skills", out object value)) return result;
            var entries = AsObjectList(value);
            if (entries == null) return result;
            foreach (object entry in entries)
            {
                var item = entry as Dictionary<string, object>;
                if (item != null) result.Add(new Dictionary<string, object>(item));
            }
            return result;
        }
        private void AddCharacter()
        {
            StoreCurrent(); search.Clear();
            var record = NewCharacterRecord();
            characters.Add(record); currentIndex = characters.Count - 1; dirty = true; RefreshRoster();
        }
        private static Dictionary<string, object> NewCharacterRecord()
        {
            return new Dictionary<string, object> { ["Name"] = "New character", ["HowToObtain"] = "", ["OtherNotes"] = "", ["Biography"] = "", ["Skills"] = new List<object>(), ["CGList"] = new List<object>(), ["CaptureRequirements"] = new List<object>(), ["Requirements"] = new List<object>() };
        }
        private void DuplicateCharacter()
        {
            if (currentIndex < 0) return;
            StoreCurrent();
            var clone = serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(characters[currentIndex]));
            foreach (var section in checklistSections)
                foreach (var step in GetObjectList(clone, section.Key))
                {
                    RemoveInsensitive(step, "Id");
                    RemoveInsensitive(step, "SharedStepId");
                }
            string originalName = GetString(clone, "Name");
            var existingNames = new HashSet<string>(
                characters.Select(character => GetString(character, "Name").Trim()), StringComparer.OrdinalIgnoreCase);
            string copyName = originalName + " (copy)";
            for (int number = 2; existingNames.Contains(copyName); number++)
                copyName = $"{originalName} (copy {number})";
            clone["Name"] = copyName;
            // Clear the search before inserting and selecting the new record.
            search.Clear();
            characters.Insert(currentIndex + 1, clone);
            currentIndex++;
            MarkDirty();
            RefreshRoster();
        }
        private void DeleteCharacter()
        {
            if (currentIndex < 0) return;
            var record = characters[currentIndex];
            bool hasDraft = rawJsonDrafts.ContainsKey(record);
            string message = hasDraft
                ? "Delete this character record and discard its unapplied Character JSON draft?"
                : "Delete this character record?";
            if (!EditorDialogs.Confirm(this, message, "Confirm delete", SystemIcons.Warning, defaultNo: hasDraft)) return;
            rawJsonDrafts.Remove(record);
            pendingCharacterRenames.Remove(record);
            characters.RemoveAt(currentIndex); currentIndex = Math.Min(currentIndex, characters.Count - 1); dirty = true; RefreshRoster();
        }
        private void MoveCharacter(int delta)
        {
            if (currentIndex < 0) return; int dest = currentIndex + delta; if (dest < 0 || dest >= characters.Count) return;
            StoreCurrent(); var item = characters[currentIndex]; characters.RemoveAt(currentIndex); characters.Insert(dest, item); currentIndex = dest; dirty = true; RefreshRoster();
        }
        private void ApplyRawJson()
        {
            if (currentIndex < 0) return;
            try
            {
                StoreCurrent();
                var current = characters[currentIndex];
                JsonDuplicateKeyValidation.RejectDuplicateProperties(rawJson.Text, "Character JSON");
                var edited = serializer.DeserializeObject(rawJson.Text) as Dictionary<string, object>;
                if (edited == null) throw new InvalidDataException("The selected value must be one JSON object.");
                if (!edited.TryGetValue("Name", out object name) || !(name is string))
                    throw new InvalidDataException("The character object must contain a text Name field.");

                string original = rawJsonDrafts.TryGetValue(current, out var draft) ? draft.Original : rawJsonOriginalText;
                var baseline = serializer.Deserialize<Dictionary<string, object>>(original);
                var record = new Dictionary<string, object>(current);
                var conflicts = new List<string>();
                foreach (string key in baseline.Keys.Union(edited.Keys, StringComparer.Ordinal))
                {
                    if (SameJsonField(baseline, edited, key)) continue;
                    if (!SameJsonField(baseline, current, key) && !SameJsonField(current, edited, key))
                        conflicts.Add(key);
                    if (edited.TryGetValue(key, out object value)) record[key] = value;
                    else record.Remove(key);
                }
                JsonDuplicateKeyValidation.RejectDuplicateProperties(serializer.Serialize(record), "Merged character JSON");
                if (conflicts.Count > 0 && !EditorDialogs.Confirm(this,
                    "These fields changed in both the editor and the JSON draft:\r\n" + string.Join(", ", conflicts) +
                    "\r\n\r\nContinue to use the JSON draft for these fields, or cancel to keep editing.",
                    "Conflicting character edits", SystemIcons.Warning, defaultNo: true)) return;

                string previousName = pendingCharacterRenames.TryGetValue(current, out var pendingName) ? pendingName : GetString(current, "Name");
                rawJsonDrafts.Remove(current);
                pendingCharacterRenames.Remove(current);
                characters[currentIndex] = record;
                if (!string.Equals(previousName, GetString(record, "Name"), StringComparison.Ordinal))
                {
                    pendingCharacterRenames[record] = previousName;
                    CommitCharacterRenames();
                }
                dirty = true; RenderCurrent(); RefreshRoster();
                EditorDialogs.Notice(this, "JSON applied to this character. Save the database to write the file.", "Applied");
            }
            catch (Exception ex)
            {
                ShowSaveMessage("Invalid character JSON", ex.Message, SystemIcons.Error,
                    new Button { Text = "OK", DialogResult = DialogResult.OK });
            }
        }
        private bool SameJsonField(Dictionary<string, object> left, Dictionary<string, object> right, string key)
        {
            bool hasLeft = left.TryGetValue(key, out object leftValue);
            bool hasRight = right.TryGetValue(key, out object rightValue);
            return hasLeft == hasRight && (!hasLeft ||
                ProfileFileVersion.JsonContentEquals(serializer.Serialize(leftValue), serializer.Serialize(rightValue)));
        }
        private void ValidateDatabase()
        {
            var problems = CollectValidationProblems(filePath, fullValidation: true);
            if (problems.Count == 0)
                EditorDialogs.CompactNotice(this, "Database structure looks good.", "Validation passed");
            else
                EditorDialogs.Notice(this, FormatValidationProblems(problems), "Validation found issues", SystemIcons.Warning);
        }

        private List<string> CollectValidationProblems(string profilePath, bool fullValidation)
        {
            StoreCurrent();
            var problems = new List<string>();
            // Only Validate profile reads assets. Reuse image results within this pass.
            var imageStatuses = fullValidation
                ? new Dictionary<string, ProfileImageStatus>(StringComparer.OrdinalIgnoreCase) : null;
            StoreUiEditor(problems);
            var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < characters.Count; i++)
            {
                if (!characters[i].TryGetValue("Name", out object rawName) || rawName == null)
                    problems.Add("[" + i + "].Name is missing or empty.");
                else if (!(rawName is string name)) problems.Add("[" + i + "].Name must be text.");
                else if (string.IsNullOrWhiteSpace(name)) problems.Add("[" + i + "].Name is missing or empty.");
                else if (names.TryGetValue(name.Trim(), out int first)) problems.Add("[" + i + "].Name duplicates [" + first + "] ('" + name + "')."); else names[name.Trim()] = i;
                ValidateCharacterRecord(characters[i], i, problems, profilePath, imageStatuses);
            }
            string uiJson = serializer.Serialize(uiSettings);
            ValidateUiJson(uiJson, problems, profilePath, imageStatuses);
            problems.AddRange(StructuredMetadataValidation.Check(serializer.Serialize(characters), uiJson));
            ValidateCharacterRoutes(problems);
            foreach (var issue in ChecklistIdValidation.Check(characters, key => key))
                problems.Add(issue.Path + " — " + issue.Message);
            ValidateGameProgressLayout(gameProgress, problems);
            if (fullValidation && !string.IsNullOrEmpty(profilePath))
            {
                string folder = Path.GetDirectoryName(profilePath);
                ValidateSavedJsonKeys(profilePath, problems);
                ValidateSavedJsonKeys(Path.Combine(folder, "ui.json"), problems);
                ValidateSavedJsonKeys(Path.Combine(folder, "routes.json"), problems);
                ValidateSavedJsonKeys(Path.Combine(folder, GameProgressFileName), problems);
            }
            return problems.Distinct(StringComparer.Ordinal).ToList();
        }

        private static void ValidateSavedJsonKeys(string path, List<string> problems)
        {
            if (!File.Exists(path)) return;
            try
            {
                JsonDuplicateKeyValidation.RejectDuplicateProperties(File.ReadAllText(path), path);
            }
            catch (InvalidDataException ex) { problems.Add(ex.Message); }
            catch (IOException ex) { problems.Add(path + Environment.NewLine + ex.Message); }
            catch (UnauthorizedAccessException ex) { problems.Add(path + Environment.NewLine + ex.Message); }
        }

        private static string FormatValidationProblems(List<string> problems)
        {
            return string.Join(Environment.NewLine, problems.OrderBy(problem => problem.StartsWith("WARNING:", StringComparison.Ordinal)).Take(100)) +
                (problems.Count > 100 ? Environment.NewLine + "…and " + (problems.Count - 100) + " more issue(s)." : "");
        }

        private void ValidateGalleryMarkers(Dictionary<string, object> settings, string property, List<string> problems,
            string profilePath, Dictionary<string, ProfileImageStatus> imageStatuses)
        {
            if (!TryGetInsensitive(settings, property, out object value)) return;
            var markers = value as Dictionary<string, object>;
            if (markers == null) { problems.Add("ui.json " + property + " must be an object."); return; }
            var keys = new HashSet<string>(new[] { "Recruitment", "CharacterClear", "CG", "Complete" }, StringComparer.OrdinalIgnoreCase);
            var imageFields = property == "GalleryMarkers" ? new[] { "ImagePath", "DarkImagePath" } : new[] { "ImagePath" };
            foreach (var pair in markers)
            {
                string location = "ui.json " + property + "." + pair.Key;
                if (!keys.Contains(pair.Key)) problems.Add("WARNING: " + location + " is an unknown category and will be ignored.");
                var marker = pair.Value as Dictionary<string, object>;
                if (marker == null) { problems.Add(location + " must be an object."); continue; }
                foreach (string field in marker.Keys)
                    if (!string.Equals(field, "Text", StringComparison.OrdinalIgnoreCase) && !imageFields.Contains(field, StringComparer.OrdinalIgnoreCase))
                        problems.Add("WARNING: " + location + "." + field + " is unknown and will be ignored.");
                if (TryGetInsensitive(marker, "Text", out object text))
                {
                    if (!(text is string)) problems.Add(location + ".Text must be text.");
                    else if (((string)text).Trim().Length > 2) problems.Add(location + ".Text must contain at most 2 characters.");
                }
                if (imageFields.Any(field => !string.IsNullOrWhiteSpace(GetString(marker, field))) && string.IsNullOrWhiteSpace(text as string))
                    problems.Add("WARNING: " + location + " — Add an acronym of up to 2 characters for menus and image fallback. ACCT uses the default acronym until one is set.");
                foreach (string field in imageFields)
                {
                    if (!TryGetInsensitive(marker, field, out object valuePath)) continue;
                    string imageLocation = location + "." + field;
                    if (!(valuePath is string path)) { problems.Add(imageLocation + " must be text."); continue; }
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    if (!TryResolveProfileAssetPath(profilePath, path, out string fullPath))
                        problems.Add(imageLocation + " is invalid.");
                    else if (imageStatuses != null)
                    {
                        string fallback = field == "DarkImagePath" ? "The default badge will be used instead. " : "Text will be used instead. ";
                        ProfileImageStatus status = GetImageStatus(fullPath, imageStatuses);
                        if (status == ProfileImageStatus.Missing)
                            problems.Add("WARNING: " + imageLocation + " file not found (this may be intentional). " + fallback + fullPath);
                        else if (status == ProfileImageStatus.Unreadable)
                            problems.Add("WARNING: " + imageLocation + " image cannot be read or has an unsupported format. " + fallback + fullPath);
                    }
                }
            }
        }


        private void ValidateUiJson(string json, List<string> problems, string profilePath,
            Dictionary<string, ProfileImageStatus> imageStatuses)
        {
            Dictionary<string, object> settings;
            try { settings = serializer.Deserialize<Dictionary<string, object>>(json); }
            catch (Exception ex) { problems.Add("ui.json has invalid JSON: " + ex.Message); return; }
            if (settings == null) { problems.Add("ui.json root must be a JSON object."); return; }
            ValidateGalleryMarkers(settings, "GalleryMarkers", problems, profilePath, imageStatuses);
            ValidateGalleryMarkers(settings, "OverlayMarkers", problems, profilePath, imageStatuses);
            if (TryGetInsensitive(settings, "SkillMetadataFields", out object iconFields))
                foreach (var field in (AsObjectList(iconFields) ?? new List<object>()).OfType<Dictionary<string, object>>())
                    if (field.TryGetValue("Icon", out object icon) &&
                        (!(icon is string iconName) || !new[] { "info", "none", "lock", "star", "warning", "dungeon" }.Contains(iconName)))
                        problems.Add("ui.json SkillMetadataFields.Icon must be info, none, lock, star, warning or dungeon.");
            ValidateUiTranslations(settings, "gameName", false, problems);
            ValidateUiTranslations(settings, "sectionLabels", true, problems);
            ValidateUiTranslations(settings, "characterFieldLabels", true, problems);
            if (TryGetInsensitive(settings, "ShowSkillsOnCharacterCard", out object showSkills) && !(showSkills is bool))
                problems.Add("ui.json ShowSkillsOnCharacterCard must be true or false.");
            if (TryGetInsensitive(settings, "TooltipFontFamily", out object fontFamily) &&
                (!(fontFamily is string family) || string.IsNullOrWhiteSpace(family)))
                problems.Add("ui.json TooltipFontFamily must be non-empty text.");
            if (TryGetInsensitive(settings, "InterfaceFontFamily", out object interfaceFont) &&
                (!(interfaceFont is string interfaceFamily) || string.IsNullOrWhiteSpace(interfaceFamily)))
                problems.Add("ui.json InterfaceFontFamily must be non-empty text.");
            if (TryGetInsensitive(settings, "InterfaceFontPath", out object interfacePath))
            {
                string resolved = PrototypeFont.ResolveProfileFontPath(profilePath, (interfacePath as string)?.Trim());
                if (resolved == null)
                    problems.Add("ui.json InterfaceFontPath must be a relative .ttf or .otf path inside the game folder.");
                else if (imageStatuses != null)
                    using (var profileFont = PrototypeFont.ProfileFont.TryOpen(resolved))
                        if (profileFont == null)
                            problems.Add("WARNING: ui.json InterfaceFontPath cannot be loaded. ACCT will use the fallback font. " + resolved);
            }
            if (TryGetInsensitive(settings, "TooltipFontPath", out object tooltipPath))
            {
                string resolved = AliceSoftCharacterCompletionTracker.PrototypeFont.ResolveProfileFontPath(profilePath, tooltipPath as string);
                if (resolved == null)
                    problems.Add("ui.json TooltipFontPath must be a relative .ttf or .otf path inside the game folder.");
                else if (imageStatuses != null)
                {
                    if (!File.Exists(resolved))
                        problems.Add("WARNING: ui.json TooltipFontPath file is missing. The tooltip will use the fallback font. " + resolved);
                    else using (var profileFont = AliceSoftCharacterCompletionTracker.PrototypeFont.ProfileFont.TryOpen(resolved))
                        if (profileFont == null)
                            problems.Add("WARNING: ui.json TooltipFontPath file cannot be read. The tooltip will use the fallback font. " + resolved);
                }
            }
            ValidateUiTranslations(settings, "affiliationFilterLabels", true, problems);
            if (TryGetInsensitive(settings, "AlternateNameIconPath", out object iconPath) && iconPath != null)
            {
                const string location = "ui.json AlternateNameIconPath";
                if (!(iconPath is string path)) problems.Add(location + " must be text.");
                else if (!string.IsNullOrWhiteSpace(path))
                {
                    if (!TryResolveProfileAssetPath(profilePath, path, out string fullPath))
                        problems.Add(location + " is not a valid file path.");
                    else if (imageStatuses != null)
                        ReportImageStatus(fullPath, location, problems, imageStatuses);
                }
            }
            if (TryGetInsensitive(settings, "skillMetadataFields", out object metadata) && metadata != null)
            {
                var entries = AsObjectList(metadata);
                if (entries == null) problems.Add("ui.json SkillMetadataFields must be an array.");
                else
                {
                    int i = 0;
                    foreach (object item in entries)
                    {
                        var definition = item as Dictionary<string, object>;
                        if (definition == null) problems.Add("ui.json SkillMetadataFields[" + i + "] must be an object.");
                        else if (!TryGetInsensitive(definition, "Key", out object key) || !(key is string) || string.IsNullOrWhiteSpace((string)key))
                            problems.Add("ui.json SkillMetadataFields[" + i + "].Key must be non-empty text.");
                        i++;
                    }
                }
            }
        }

        private void ValidateUiTranslations(Dictionary<string, object> settings, string key, bool nested, List<string> problems)
        {
            if (!TryGetInsensitive(settings, key, out object value) || value == null) return;
            var translations = value as Dictionary<string, object>;
            if (translations == null) { problems.Add("ui.json " + key + " must be a language-to-text object."); return; }
            foreach (var pair in translations)
            {
                if (nested)
                {
                    var languageMap = pair.Value as Dictionary<string, object>;
                    if (languageMap == null) { problems.Add("ui.json " + key + "." + pair.Key + " must be a language-to-text object."); continue; }
                    foreach (var language in languageMap)
                        if (!(language.Value is string)) problems.Add("ui.json " + key + "." + pair.Key + "." + language.Key + " must be text.");
                }
                else if (!(pair.Value is string)) problems.Add("ui.json " + key + "." + pair.Key + " must be text.");
            }
        }

        private static bool TryGetInsensitive(Dictionary<string, object> dictionary, string key, out object value)
        {
            foreach (var pair in dictionary)
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) { value = pair.Value; return true; }
            value = null; return false;
        }
        private void ValidateCharacterRecord(Dictionary<string, object> record, int index, List<string> problems,
            string profilePath, Dictionary<string, ProfileImageStatus> imageStatuses)
        {
            string item = "[" + index + "]";
            foreach (string field in new[] { "HowToObtain", "OtherNotes", "Biography", "ImagePath", "DetailImagePath", "ThumbnailPath", "ImageBackground" })
                if (record.TryGetValue(field, out object text) && text != null && !(text is string))
                    problems.Add(item + "." + field + " must be text.");
            foreach (string field in new[] { "IsCompleted", "StartsRecruited", "StartsCompleted", "AllowManualCompletion" })
                if (record.TryGetValue(field, out object flag) && flag != null && !(flag is bool))
                    problems.Add(item + "." + field + " must be true or false.");

            ValidateCgEntries(record, item, problems);
            ValidateSkills(record, item, problems);
            ValidateRequirementArray(record, "CaptureRequirements", item, problems);
            ValidateRequirementArray(record, "Requirements", item, problems);
            ValidateStatistics(record, item, problems);
            ValidateThumbnail(record, item, problems);
            foreach (string field in new[] { "ImagePath", "DetailImagePath", "ThumbnailPath" })
                if (record.TryGetValue(field, out object pathValue) && pathValue is string path && !string.IsNullOrWhiteSpace(path))
                {
                    if (!TryResolveProfileAssetPath(profilePath, path, out string fullPath))
                    {
                        string name = GetString(record, "Name");
                        string character = string.IsNullOrWhiteSpace(name) ? "" : " (character '" + name + "')";
                        problems.Add(item + "." + field + character + " is not a valid file path.");
                        continue;
                    }
                    if (imageStatuses == null) continue;
                    string location = item + "." + field;
                    ReportImageStatus(fullPath, location, problems, imageStatuses);
                    if (field == "ImagePath" &&
                        (!TryGetInsensitive(record, "ThumbnailPath", out object thumbnail) || thumbnail == null ||
                            thumbnail is string thumbnailPath && string.IsNullOrWhiteSpace(thumbnailPath)))
                    {
                        string implicitPath = Path.Combine(Path.GetDirectoryName(profilePath) ?? "", "thumbnails", Path.GetFileName(fullPath));
                        ReportImageStatus(implicitPath, location, problems, imageStatuses, warnIfMissing: false);
                    }
                }
        }

        private static ProfileImageStatus GetImageStatus(string fullPath, Dictionary<string, ProfileImageStatus> imageStatuses)
        {
            if (!imageStatuses.TryGetValue(fullPath, out ProfileImageStatus status))
            {
                status = ProfileImageFile.Read(fullPath);
                imageStatuses.Add(fullPath, status);
            }
            return status;
        }

        private static void ReportImageStatus(string fullPath, string location, List<string> problems,
            Dictionary<string, ProfileImageStatus> imageStatuses, bool warnIfMissing = true)
        {
            ProfileImageStatus status = GetImageStatus(fullPath, imageStatuses);
            if (status == ProfileImageStatus.Missing && warnIfMissing)
                problems.Add("WARNING: " + location + " image file not found (this may be intentional): " + fullPath);
            else if (status == ProfileImageStatus.Unreadable)
                problems.Add("WARNING: " + location + " image file cannot be read or has an unsupported format: " + fullPath);
        }

        private static bool TryResolveProfileAssetPath(string profilePath, string path, out string fullPath)
        {
            try
            {
                string folder = Path.GetDirectoryName(profilePath) ?? "";
                fullPath = Path.GetFullPath(Path.Combine(folder, path));
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                fullPath = null;
                return false;
            }
        }

        private static bool IsOrphanAlternative(Dictionary<string, object> entry, IEnumerable<object> preceding)
        {
            entry.TryGetValue("AlternativeScope", out object scope);
            bool previous = Equals(scope, "previousStep");
            if (scope == null && entry.TryGetValue("IsNote", out object note) && Equals(note, true) &&
                entry.TryGetValue("Description", out object description) && description is string text)
                previous = text.StartsWith("Alternative to the preceding step: ", StringComparison.Ordinal);
            if (!previous) return false;
            return !preceding.Any(value =>
            {
                if (value is string) return true;
                var step = value as Dictionary<string, object>;
                if (step == null || step.ContainsKey("AlternativeScope")) return false;
                if (step.TryGetValue("IsNote", out object isNote) && Equals(isNote, true)) return false;
                if (step.TryGetValue("IsAlternative", out object alternative) && Equals(alternative, true)) return false;
                return step.TryGetValue("Description", out object label) && label is string name &&
                    !string.IsNullOrWhiteSpace(name) && !string.Equals(name.Trim(), "none", StringComparison.OrdinalIgnoreCase);
            });
        }

        private void ValidateCgEntries(Dictionary<string, object> record, string item, List<string> problems)
        {
            if (!record.TryGetValue("CGList", out object value) || value == null) return;
            var entries = AsObjectList(value);
            if (entries == null) { problems.Add(item + ".CGList must be an array."); return; }
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] is string) continue;
                string location = item + ".CGList[" + i + "]";
                var entry = entries[i] as Dictionary<string, object>;
                if (entry == null) { problems.Add(location + " must be text or a CG entry object."); continue; }
                if (!entry.TryGetValue("Description", out object description) || !(description is string) || string.IsNullOrWhiteSpace((string)description))
                    problems.Add(location + ".Description is missing or must be text.");
                foreach (string flag in new[] { "IsDone", "IsNote", "IsAlternative" })
                    if (entry.TryGetValue(flag, out object flagValue) && flagValue != null && !(flagValue is bool)) problems.Add(location + "." + flag + " must be true or false.");
                if (entry.TryGetValue("AlternativeScope", out object scope) && !Equals(scope, "previousStep") && !Equals(scope, "wholeSection"))
                    problems.Add(location + ".AlternativeScope must be previousStep or wholeSection.");
                if (IsOrphanAlternative(entry, entries.Take(i)))
                    problems.Add(location + ".AlternativeScope — An alternative to the preceding step needs an earlier checklist step in this section.");
                if (entry.TryGetValue("SubNotes", out object notes) && notes != null)
                {
                    var noteList = AsObjectList(notes);
                    if (noteList == null) problems.Add(location + ".SubNotes must be an array.");
                    else for (int n = 0; n < noteList.Count; n++) if (!(noteList[n] is string)) problems.Add(location + ".SubNotes[" + n + "] must be text.");
                }
            }
        }

        private void ValidateSkills(Dictionary<string, object> record, string item, List<string> problems)
        {
            if (!record.TryGetValue("Skills", out object value) || value == null) return;
            var entries = AsObjectList(value);
            if (entries == null) { problems.Add(item + ".Skills must be an array."); return; }
            for (int i = 0; i < entries.Count; i++)
            {
                string location = item + ".Skills[" + i + "]";
                var skill = entries[i] as Dictionary<string, object>;
                if (skill == null) { problems.Add(location + " must be an object."); continue; }
                if (!skill.TryGetValue("Name", out object name) || !(name is string) || string.IsNullOrWhiteSpace((string)name))
                    problems.Add(location + ".Name is missing or empty.");
                if (skill.TryGetValue("Description", out object description) && description != null && !(description is string))
                    problems.Add(location + ".Description must be text.");
                if (skill.TryGetValue("Metadata", out object metadata) && metadata != null && !(metadata is Dictionary<string, object>))
                    problems.Add(location + ".Metadata must be an object.");
            }
        }
        private void ValidateRequirementArray(Dictionary<string, object> record, string key, string item, List<string> problems)
        {
            if (!record.TryGetValue(key, out object value) || value == null) return;
            var entries = AsObjectList(value);
            if (entries == null) { problems.Add(item + "." + key + " must be an array."); return; }
            for (int i = 0; i < entries.Count; i++)
            {
                string location = item + "." + key + "[" + i + "]";
                var requirement = entries[i] as Dictionary<string, object>;
                if (requirement == null) { problems.Add(location + " must be an object."); continue; }
                if (!requirement.TryGetValue("Description", out object description) || !(description is string) || string.IsNullOrWhiteSpace((string)description))
                    problems.Add(location + ".Description is missing or must be text.");
                foreach (string flag in new[] { "IsDone", "IsNote", "IsAlternative" })
                    if (requirement.TryGetValue(flag, out object flagValue) && flagValue != null && !(flagValue is bool)) problems.Add(location + "." + flag + " must be true or false.");
                if (requirement.TryGetValue("AlternativeScope", out object scope) && !Equals(scope, "previousStep") && !Equals(scope, "wholeSection"))
                    problems.Add(location + ".AlternativeScope must be previousStep or wholeSection.");
                if (IsOrphanAlternative(requirement, entries.Take(i)))
                    problems.Add(location + ".AlternativeScope — An alternative to the preceding step needs an earlier checklist step in this section.");
                if (requirement.TryGetValue("SubNotes", out object notes) && notes != null)
                {
                    var noteList = AsObjectList(notes);
                    if (noteList == null) problems.Add(location + ".SubNotes must be an array.");
                    else for (int n = 0; n < noteList.Count; n++) if (!(noteList[n] is string)) problems.Add(location + ".SubNotes[" + n + "] must be text.");
                }
            }
        }
        private void ValidateStatistics(Dictionary<string, object> record, string item, List<string> problems)
        {
            if (!record.TryGetValue("StatisticsContent", out object value) || value == null) return;
            var blocks = AsObjectList(value);
            if (blocks == null) { problems.Add(item + ".StatisticsContent must be an array."); return; }
            for (int i = 0; i < blocks.Count; i++)
            {
                string location = item + ".StatisticsContent[" + i + "]";
                var block = blocks[i] as Dictionary<string, object>;
                if (block == null) { problems.Add(location + " must be an object."); continue; }
                if (!block.TryGetValue("Type", out object typeValue) || !(typeValue is string)) { problems.Add(location + ".Type must be 'text' or 'table'."); continue; }
                string type = ((string)typeValue).Trim();
                if (!string.Equals(type, "text", StringComparison.OrdinalIgnoreCase) && !string.Equals(type, "table", StringComparison.OrdinalIgnoreCase))
                { problems.Add(location + ".Type must be 'text' or 'table'."); continue; }
                if (block.TryGetValue("Title", out object title) && title != null && !(title is string)) problems.Add(location + ".Title must be text.");
                if (string.Equals(type, "text", StringComparison.OrdinalIgnoreCase))
                {
                    if (!block.TryGetValue("Text", out object text) || !(text is string) || string.IsNullOrWhiteSpace((string)text)) problems.Add(location + ".Text must contain text.");
                    continue;
                }
                if (block.TryGetValue("ShadeFirstColumn", out object shade) && shade != null && !(shade is bool))
                    problems.Add(location + ".ShadeFirstColumn must be true or false.");
                var columns = block.TryGetValue("Columns", out object columnValue) ? AsObjectList(columnValue) : null;
                if (columns == null || columns.Count == 0) { problems.Add(location + ".Columns must be a non-empty array."); continue; }
                for (int c = 0; c < columns.Count; c++) if (!(columns[c] is string) || string.IsNullOrWhiteSpace((string)columns[c])) problems.Add(location + ".Columns[" + c + "] must be non-empty text.");
                var rows = block.TryGetValue("Rows", out object rowValue) ? AsObjectList(rowValue) : null;
                if (rows == null || rows.Count == 0) { problems.Add(location + ".Rows must be a non-empty array."); continue; }
                for (int r = 0; r < rows.Count; r++)
                {
                    var cells = AsObjectList(rows[r]);
                    if (cells == null) { problems.Add(location + ".Rows[" + r + "] must be an array."); continue; }
                    if (cells.Count != columns.Count) problems.Add(location + ".Rows[" + r + "] must have " + columns.Count + " cells.");
                    for (int c = 0; c < cells.Count; c++) if (!(cells[c] is string)) problems.Add(location + ".Rows[" + r + "][" + c + "] must be text.");
                }
            }
        }
        private void ValidateThumbnail(Dictionary<string, object> record, string item, List<string> problems)
        {
            if (!record.TryGetValue("Thumbnail", out object value) || value == null) return;
            var thumbnail = value as Dictionary<string, object>;
            if (thumbnail == null) { problems.Add(item + ".Thumbnail must be an object."); return; }
            foreach (string key in new[] { "CropOffsetX", "CropOffsetY", "CropSize" })
                if (thumbnail.TryGetValue(key, out object number) && number != null && !(number is int) && !(number is long) && !(number is decimal))
                    problems.Add(item + ".Thumbnail." + key + " must be a number.");
        }
        private List<Dictionary<string, object>> GetObjectList(Dictionary<string, object> record, string key)
        {
            var result = new List<Dictionary<string, object>>();
            if (!record.TryGetValue(key, out object value)) return result;
            var entries = AsObjectList(value);
            if (entries != null) foreach (object entry in entries) if (entry is Dictionary<string, object>) result.Add((Dictionary<string, object>)entry);
            return result;
        }
        private static List<object> AsObjectList(object value)
        {
            if (value is System.Collections.IList list) return list.Cast<object>().ToList();
            return null;
        }
        private static void AddRosterButton(TableLayoutPanel panel, string label, Action action, int column, int row)
        {
            var button = new Button { Text = label, Dock = DockStyle.Fill, Margin = new Padding(2), Padding = new Padding(1), AutoSize = false };
            button.Click += (s, e) => action();
            panel.Controls.Add(button, column, row);
        }
        private void BrowseImage(string key)
        {
            using (var dialog = new OpenFileDialog { Title = "Choose an image path", Filter = "Image files (*.png; *.jpg; *.jpeg; *.webp; *.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp" })
                if (EditorDialogs.ChooseFile(this, dialog, requireFile: false) == DialogResult.OK) fields[key].Text = MakeRelative(dialog.FileName);
        }
        private string MakeRelative(string path)
        {
            if (string.IsNullOrEmpty(filePath)) return path;
            Uri baseUri = new Uri(Path.GetDirectoryName(Path.GetFullPath(filePath)) + Path.DirectorySeparatorChar);
            Uri target = new Uri(Path.GetFullPath(path)); return Uri.UnescapeDataString(baseUri.MakeRelativeUri(target).ToString()).Replace('/', Path.DirectorySeparatorChar);
        }
        private void ImportImage(TextBox target, string relativeFolder, bool requiresCharacter = true)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                EditorDialogs.Notice(this, "Open or save a game profile first.", "Import image");
                return;
            }
            if (requiresCharacter && target != alternateNameIconPath && currentIndex < 0)
            {
                EditorDialogs.Notice(this, "Select a character first.", "Import image");
                return;
            }
            using (var picker = new OpenFileDialog { Title = "Copy an image into this game profile",
                Filter = "Image files|*.png;*.jpg;*.jpeg;*.webp;*.bmp" })
            {
                if (EditorDialogs.ChooseFile(this, picker, requireFile: true) != DialogResult.OK) return;
                try { target.Text = CopyProfileAsset(picker.FileName, relativeFolder); }
                catch (Exception ex) { EditorDialogs.Notice(this, ex.Message, "Could not import image", SystemIcons.Warning); }
            }
        }

        private string CopyProfileAsset(string source, string relativeFolder)
        {
            string folder = Path.Combine(Path.GetDirectoryName(filePath), relativeFolder);
            Directory.CreateDirectory(folder);
            string stem = Path.GetFileNameWithoutExtension(source);
            string extension = Path.GetExtension(source);
            for (int n = 1; ; n++)
            {
                string name = n == 1 ? Path.GetFileName(source) : stem + " (" + n + ")" + extension;
                string destination = Path.Combine(folder, name);
                if (!string.Equals(Path.GetFullPath(source), destination, StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(destination) || Directory.Exists(destination)) continue;
                    File.Copy(source, destination, overwrite: false);
                }
                return Path.Combine(relativeFolder, name);
            }
        }
        private void EditGalleryMarkers(string property, string title)
        {
            if (string.IsNullOrEmpty(filePath)) { EditorDialogs.Notice(this, "Open a game profile first."); return; }
            var keys = new[] { "Recruitment", "CharacterClear", "CG", "Complete" };
            var defaults = new[] { "R", "CL", "CG", "✓" };
            bool allowDarkImage = property == "GalleryMarkers";
            var existing = TryGetInsensitive(uiSettings, property, out object value) ? value as Dictionary<string, object> : null;
            using (var dialog = new Form { Text = title, Size = new Size(allowDarkImage ? 910 : 740, 330), MinimumSize = new Size(allowDarkImage ? 760 : 600, 300), StartPosition = FormStartPosition.CenterParent })
            {
                var grid = new EditorDataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
                grid.Columns.Add("Category", "Category"); grid.Columns[0].ReadOnly = true;
                grid.Columns.Add("Text", "Acronym (up to 2 characters)");
                grid.Columns["Text"].ToolTipText = "Enter an acronym even with an image. ACCT uses it in compact controls and when the image is unavailable.";
                ((DataGridViewTextBoxColumn)grid.Columns["Text"]).MaxInputLength = 2;
                grid.Columns.Add("ImagePath", "Image path (optional)");
                grid.Columns.Add(new DataGridViewButtonColumn { Name = "Browse", HeaderText = "", Text = "Import image…", UseColumnTextForButtonValue = true });
                if (allowDarkImage)
                {
                    grid.Columns.Add("DarkImagePath", "Dark image path (optional)");
                    grid.Columns["DarkImagePath"].ToolTipText = "Leave empty to use the main image in both themes.";
                    grid.Columns.Add(new DataGridViewButtonColumn { Name = "BrowseDark", HeaderText = "", Text = "Import Dark image…", UseColumnTextForButtonValue = true });
                }
                for (int i = 0; i < keys.Length; i++)
                {
                    var item = existing != null && TryGetInsensitive(existing, keys[i], out object entry) ? entry as Dictionary<string, object> : null;
                    int rowIndex = grid.Rows.Add(keys[i], item != null ? GetString(item, "Text") : defaults[i], item != null ? GetString(item, "ImagePath") : "");
                    if (allowDarkImage && item != null)
                        grid.Rows[rowIndex].Cells["DarkImagePath"].Value = GetString(item, "DarkImagePath");
                }
                grid.CellContentClick += (sender, args) =>
                {
                    if (args.RowIndex < 0 || args.ColumnIndex < 0) return;
                    string column = grid.Columns[args.ColumnIndex].Name;
                    if (column != "Browse" && column != "BrowseDark") return;
                    string field = column == "BrowseDark" ? "DarkImagePath" : "ImagePath";
                    using (var target = new TextBox())
                    {
                        ImportImage(target, Path.Combine("images", "icons"), requiresCharacter: false);
                        if (!string.IsNullOrEmpty(target.Text)) grid.Rows[args.RowIndex].Cells[field].Value = target.Text;
                    }
                };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft };
                var save = new Button { Text = "Apply", AutoSize = true }; var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
                save.Click += (sender, args) =>
                {
                    grid.EndEdit(); var markers = new Dictionary<string, object>();
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        string text = Convert.ToString(row.Cells[1].Value).Trim();
                        if (text.Length > 2) { EditorDialogs.Notice(dialog, "Use up to 2 characters for each marker."); return; }
                        string image = Convert.ToString(row.Cells["ImagePath"].Value).Trim();
                        string darkImage = allowDarkImage ? Convert.ToString(row.Cells["DarkImagePath"].Value).Trim() : "";
                        if ((image.Length > 0 || darkImage.Length > 0) && text.Length == 0)
                        {
                            grid.CurrentCell = row.Cells["Text"];
                            EditorDialogs.Notice(dialog, "Enter an acronym of up to 2 characters for the badge with an image.");
                            grid.BeginEdit(true);
                            return;
                        }
                        var marker = new Dictionary<string, object> { ["Text"] = text, ["ImagePath"] = image };
                        if (allowDarkImage)
                        {
                            if (darkImage.Length > 0) marker["DarkImagePath"] = darkImage;
                        }
                        markers[Convert.ToString(row.Cells[0].Value)] = marker;
                    }
                    SetInsensitive(uiSettings, property, markers); MarkDirty(); dialog.DialogResult = DialogResult.OK;
                };
                actions.Controls.Add(save); actions.Controls.Add(cancel); dialog.Controls.Add(grid); dialog.Controls.Add(actions); dialog.CancelButton = cancel;
                dialog.ShowDialog(this);
            }
        }

        private void Save()
        {
            if (!metadataValues.EndEdit() || !uiTranslations.EndEdit()) return;
            CommitCharacterRenames();
            if (string.IsNullOrEmpty(filePath)) { SaveAs(); return; }
            if (dirty || firstSavePending) SaveTo(filePath);
        }
        private void SaveAs(string originalFolder = null)
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = "JSON files|*.json",
                FileName = "characters.json",
                OverwritePrompt = false,
                Title = originalFolder == null ? "Save profile as" : "Save a profile copy in another folder"
            })
            {
                string CheckDestination(string path) => originalFolder != null &&
                    string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), originalFolder, StringComparison.OrdinalIgnoreCase)
                    ? "Choose a different folder for the profile copy. The profile on disk has newer changes."
                    : null;
                if (EditorDialogs.ChooseFile(this, dialog, requireFile: false, additionalValidation: CheckDestination) == DialogResult.OK)
                    SaveTo(dialog.FileName, confirmDestination: true);
            }
        }
        private void SaveTo(string path, bool confirmDestination = false)
        {
            IReadOnlyDictionary<string, string> approvedVersions = null;
            bool destinationChanged = false;
            while (true)
            {
                try
                {
                    if (confirmDestination)
                    {
                        approvedVersions = ReadCopyDestinationVersions(path);
                        if (approvedVersions.Values.Any(version => version != null) &&
                            !ConfirmCopyDestination(path, approvedVersions, destinationChanged)) return;
                    }
                    WriteProfile(path, approvedVersions);
                    return;
                }
                catch (ProfileSaveConflictException conflict)
                {
                    if (confirmDestination)
                    {
                        destinationChanged = true;
                        continue;
                    }
                    DialogResult choice = ShowSaveConflict(conflict.Message);
                    if (choice == DialogResult.Yes)
                    {
                        approvedVersions = conflict.CurrentVersions;
                        continue;
                    }
                    if (choice == DialogResult.No) SaveAs(Path.GetDirectoryName(filePath));
                    return;
                }
                catch (Exception ex)
                {
                    ShowSaveFailure("Could not save the game profile:\r\n\r\n" + ex.Message);
                    return;
                }
            }
        }

        private static Dictionary<string, string> ReadCopyDestinationVersions(string path)
        {
            string characterPath = Path.GetFullPath(path);
            if (IsCompanionFile(Path.GetFileName(characterPath)))
                throw new InvalidDataException("Choose a character database filename. The profile settings filenames are reserved.");
            string folder = Path.GetDirectoryName(characterPath);
            return new[] { characterPath, Path.Combine(folder, "ui.json"), Path.Combine(folder, "routes.json"), Path.Combine(folder, GameProgressFileName) }
                .ToDictionary(file => file, file => ProfileFileVersion.GetVersion(ProfileFileVersion.ReadBytes(file)), StringComparer.OrdinalIgnoreCase);
        }

        private bool ConfirmCopyDestination(string path, IReadOnlyDictionary<string, string> versions, bool destinationChanged)
        {
            string characterPath = Path.GetFullPath(path);
            string folder = Path.GetDirectoryName(characterPath);
            var message = new StringBuilder();
            if (destinationChanged) message.AppendLine("The destination changed before the save. Review the files again.").AppendLine();
            message.AppendLine("Destination folder").AppendLine(folder).AppendLine();
            message.AppendLine("Replace and save writes the profile open in the editor to this folder.").AppendLine();
            if (versions[characterPath] == null)
                message.AppendLine("Creates " + Path.GetFileName(characterPath) + " as a new character database.").AppendLine();
            if (versions[Path.Combine(folder, "ui.json")] == null)
                message.AppendLine("Creates ui.json with the current profile's interface settings.").AppendLine();
            if (versions[Path.Combine(folder, "routes.json")] == null && (routeFile != null || routeList.Items.Count > 0))
                message.AppendLine("Creates routes.json with the current profile's route list.").AppendLine();
            bool writesGameProgress = originalGameProgressJson != null || gameProgress.Tabs != null;
            if (versions[Path.Combine(folder, GameProgressFileName)] == null && writesGameProgress)
                message.AppendLine("Creates game_progress.json with the current profile's Game Progress.").AppendLine();

            foreach (var file in versions.Where(file => file.Value != null))
            {
                string name = Path.GetFileName(file.Key);
                if (string.Equals(name, GameProgressFileName, StringComparison.OrdinalIgnoreCase))
                {
                    if (writesGameProgress)
                        message.AppendLine("Replaces game_progress.json with the current profile's Game Progress and backs up the old contents.");
                    else
                        message.AppendLine("This copy will use the Game Progress already present in the destination folder.");
                    continue;
                }
                string replacement = string.Equals(file.Key, characterPath, StringComparison.OrdinalIgnoreCase)
                    ? "the character database open in the editor"
                    : string.Equals(name, "ui.json", StringComparison.OrdinalIgnoreCase)
                        ? "the current profile's interface settings"
                        : routeList.Items.Count == 0 ? "an empty route list" : "the current profile's route list";
                message.AppendLine("Replaces " + name + " with " + replacement + ".");
                message.AppendLine("Saves its previous contents in " + name + ".bak.").AppendLine();
            }
            message.AppendLine("An existing backup with the same name will be replaced.");
            message.AppendLine("Other character databases in this folder will use the destination's ui.json and routes.json the next time they open.");
            message.Append("Cancel leaves the destination files untouched.");

            return ShowSaveMessage("Replace existing profile files", message.ToString(), SystemIcons.Warning,
                new Button { Text = "Cancel", DialogResult = DialogResult.Cancel },
                new Button { Text = "Replace and save", DialogResult = DialogResult.Yes }) == DialogResult.Yes;
        }

        private void WriteProfile(string path, IReadOnlyDictionary<string, string> approvedVersions)
        {
            bool showInstructions = firstSavePending || string.IsNullOrEmpty(filePath);
            string fullCharactersPath = Path.GetFullPath(path);
            if (IsCompanionFile(Path.GetFileName(path))) throw new InvalidDataException("Choose a character database filename. The profile settings filenames are reserved.");
            var errors = CollectValidationProblems(fullCharactersPath, fullValidation: false)
                .Where(problem => !problem.StartsWith("WARNING:", StringComparison.Ordinal)).ToList();
            if (errors.Count > 0) throw new InvalidDataException(FormatValidationProblems(errors));
            string fullUiPath = Path.Combine(Path.GetDirectoryName(fullCharactersPath), "ui.json");
            string routesPath = Path.Combine(Path.GetDirectoryName(fullCharactersPath), "routes.json");
            string progressPath = Path.Combine(Path.GetDirectoryName(fullCharactersPath), GameProgressFileName);
            string routesJson = PrepareRouteFile(routesPath);
            var savedCharacters = characters;
            var savedUi = uiSettings;
            Dictionary<string, string> assets = null;
            bool sameFolder = !string.IsNullOrEmpty(filePath) && string.Equals(Path.GetDirectoryName(filePath),
                Path.GetDirectoryName(fullCharactersPath), StringComparison.OrdinalIgnoreCase);
            string progressJson = SerializeGameProgress();
            bool writesGameProgress = progressJson != null;
            GameProgressDefinition retainedDefinition = null;
            string retainedVersion = null;
            if (!writesGameProgress && !sameFolder)
            {
                var retainedVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                progressJson = ProfileFileVersion.ReadText(progressPath, retainedVersions);
                retainedVersion = retainedVersions[progressPath];
                if (progressJson != null)
                {
                    try
                    {
                        JsonDuplicateKeyValidation.RejectDuplicateProperties(progressJson, progressPath);
                        retainedDefinition = GameProgressDefinition.Read(progressJson, serializer);
                        var progressProblems = new List<string>();
                        ValidateGameProgressLayout(retainedDefinition, progressProblems);
                        if (progressProblems.Count > 0) throw new InvalidDataException(FormatValidationProblems(progressProblems));
                    }
                    catch (InvalidDataException ex)
                    {
                        throw new InvalidDataException(
                            "The destination's Game Progress cannot be kept with this profile. Choose an empty folder, or open the " +
                            "destination profile and fix its Game Progress Workspace links before trying again.\r\n\r\n" + ex.Message, ex);
                    }
                }
            }
            if (!string.IsNullOrEmpty(filePath) && !sameFolder)
            {
                savedCharacters = CopyRecords(characters);
                savedUi = serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(uiSettings));
                assets = ProfileAssetCopy.Plan(filePath, fullCharactersPath, savedCharacters, savedUi,
                    usePreparedAssets: true, out var preparedImages, out var preparedUiAssets);
                if (preparedImages.Count > 0 || preparedUiAssets.Count > 0)
                {
                    DialogResult choice = ConfirmPreparedAssets(preparedImages, preparedUiAssets);
                    if (choice == DialogResult.Cancel) return;
                    if (choice == DialogResult.No)
                    {
                        savedCharacters = CopyRecords(characters);
                        savedUi = serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(uiSettings));
                        assets = ProfileAssetCopy.Plan(filePath, fullCharactersPath, savedCharacters, savedUi,
                            usePreparedAssets: false, out _, out _);
                    }
                }
            }

            var files = new Dictionary<string, string>
            {
                [fullCharactersPath] = PrettyJson(savedCharacters),
                [fullUiPath] = PrettyJson(savedUi)
            };
            if (routesJson != null) files.Add(routesPath, routesJson);
            if (writesGameProgress) files.Add(progressPath, progressJson);
            foreach (var file in files)
                JsonDuplicateKeyValidation.RejectDuplicateProperties(file.Value, file.Key);
            loadedFileVersions = ProfileFileWriter.Save(files, assets, approvedVersions ?? (sameFolder ? loadedFileVersions : null));
            if (routesJson == null) loadedFileVersions.Add(routesPath, null);
            if (!files.ContainsKey(progressPath)) loadedFileVersions.Add(progressPath, retainedVersion);
            if (retainedDefinition != null) gameProgress = retainedDefinition;
            originalGameProgressJson = progressJson;
            gameProgressCharacterRenames.Clear();
            upgradedProgressTargets.Clear();
            filePath = fullCharactersPath; uiFilePath = fullUiPath;
            if (assets != null)
            {
                // Save As copies records in the same order. Keep each draft attached to its copy.
                for (int i = 0; i < characters.Count; i++)
                    if (rawJsonDrafts.TryGetValue(characters[i], out var draft))
                    {
                        rawJsonDrafts.Remove(characters[i]);
                        rawJsonDrafts.Add(savedCharacters[i], draft);
                    }
                characters.Clear();
                characters.AddRange(savedCharacters);
                uiSettings.Clear();
                foreach (var setting in savedUi) uiSettings.Add(setting.Key, setting.Value);
                PopulateUiEditor();
                RenderCurrent();
            }
            foreach (DataGridViewRow row in uiTranslations.Rows)
                if (!string.IsNullOrEmpty(Convert.ToString(row.Cells["Text"].Value)))
                    LockUiTranslationTarget(row);
            SortUiTranslations();
            dirty = false;
            firstSavePending = false;
            workspaceSaveNotice.Visible = false;
            openProfileHint.Text = "In ACCT, choose Game → Custom Game… and open " + Path.GetFileName(filePath) + ".";
            if (showInstructions) firstSaveNotice.Visible = true;
            fileStatus.Text = filePath + "  |  ui.json: " + uiFilePath + "  |  Saved (.bak backups)";
            uiStatus.Text = uiFilePath;
            Text = "ACCT Database Editor — " + Path.GetFileName(Path.GetDirectoryName(filePath));
        }

        private DialogResult ConfirmPreparedAssets(List<string> preparedImages, List<string> preparedUiAssets)
        {
            const int visibleLimit = 15;
            var images = preparedImages.Distinct().ToList();
            var message = new StringBuilder();
            bool hasUiAssets = preparedUiAssets.Count > 0;
            if (hasUiAssets)
            {
                message.AppendLine("The destination contains these files referenced by the profile but missing from its original folder:").AppendLine();
                foreach (string asset in preparedUiAssets) message.AppendLine(asset);
                message.AppendLine().AppendLine("Choose Continue without to use ACCT's fallback for these settings.").AppendLine();
            }
            if (images.Count > 0)
            {
                message.AppendLine("The destination contains images in images/ or thumbnails/ that match characters whose original profile is missing those images.").AppendLine();
                foreach (string image in images.Take(visibleLimit)) message.AppendLine(image);
                int remaining = images.Count - visibleLimit;
                if (remaining > 0) message.AppendLine("And " + remaining + " more.");
                message.AppendLine();
            }
            message.Append("Do you want to use these files in the copy?");
            return ShowSaveMessage(hasUiAssets ? "Use existing files?" : "Use existing images?", message.ToString(), SystemIcons.Information,
                new Button { Text = "Cancel", DialogResult = DialogResult.Cancel },
                new Button { Text = "Continue without", DialogResult = DialogResult.No },
                new Button { Text = hasUiAssets ? "Use existing files" : "Use images", DialogResult = DialogResult.Yes });
        }

        private void ShowSaveFailure(string message)
        {
            ShowSaveMessage("Save failed", message, SystemIcons.Error,
                new Button { Text = "OK", DialogResult = DialogResult.OK });
        }

        private DialogResult ShowSaveConflict(string changedFiles)
        {
            string message = "The profile changed on disk after you opened or last saved it. " +
                "Overwriting replaces the saved profile with the version open in this editor.\r\n\r\n" + changedFiles;
            return ShowSaveMessage("Profile changed on disk", message, SystemIcons.Warning,
                new Button { Text = "Cancel", DialogResult = DialogResult.Cancel },
                new Button { Text = "Save a copy…", DialogResult = DialogResult.No },
                new Button { Text = "Overwrite anyway", DialogResult = DialogResult.Yes });
        }

        private DialogResult ShowSaveMessage(string title, string message, Icon icon, Button defaultButton, params Button[] otherButtons)
        {
            return EditorDialogs.Show(this, title, message, icon, defaultButton, otherButtons);
        }

        private void OpenProfileFolder()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = Path.GetDirectoryName(filePath), UseShellExecute = true, Verb = "open"
                });
            }
            catch (Exception ex)
            {
                EditorDialogs.Notice(this, ex.Message, "Could not open the profile folder", SystemIcons.Warning);
            }
        }
        private bool ConfirmDiscard()
        {
            if (!metadataValues.EndEdit() || !uiTranslations.EndEdit()) return false;
            bool hasDrafts = rawJsonDrafts.Count > 0;
            if (!dirty && !hasDrafts) return true;
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
            var discard = new Button { Text = "Discard changes and continue", DialogResult = DialogResult.No };
            string message = hasDrafts
                ? "This profile has unapplied Character JSON drafts.\r\n\r\n" +
                    "Choose Cancel to keep the profile open and use Apply on each draft you want to save.\r\n" +
                    (dirty ? "Save and discard drafts saves the other edits before leaving.\r\n" : "")
                : "This profile has unsaved changes.\r\n\r\n" +
                    "Cancel stops the action and keeps your edits open.\r\n" +
                    "Save writes your edits before continuing.\r\n";
            message += "Discard changes and continue leaves the saved JSON files as they are.\r\n\r\n" +
                "Imported images and fonts are copied immediately and remain in the profile folder.";
            var answer = dirty
                ? ShowSaveMessage("Unsaved changes", message, SystemIcons.Warning, cancel, discard,
                    new Button { Text = hasDrafts ? "Save and discard drafts" : "Save", DialogResult = DialogResult.Yes })
                : ShowSaveMessage("Unsaved changes", message, SystemIcons.Warning, cancel, discard);
            if (answer != DialogResult.Yes) return answer == DialogResult.No;
            Save();
            return !dirty;
        }
        private void MainForm_FormClosing(object sender, FormClosingEventArgs e) { if (!ConfirmDiscard()) e.Cancel = true; }
        private void MarkDirty() { if (!loading) { dirty = true; UpdateDirtyStatus(); } }
        private void UpdateDirtyStatus()
        {
            if (dirty && fileStatus.Text.IndexOf("(unsaved)", StringComparison.Ordinal) < 0) fileStatus.Text += "  (unsaved)";
        }
        private static string GetString(Dictionary<string, object> record, string key) => record.TryGetValue(key, out object value) && value != null ? Convert.ToString(value) : "";
        private static bool GetBoolean(Dictionary<string, object> record, string key) => record.TryGetValue(key, out object value) && value is bool && (bool)value;
        private static void SetString(Dictionary<string, object> record, string key, string value) { if (record.ContainsKey(key) || value.Length > 0 || key == "Name") record[key] = value; }
        private static void SetBoolean(Dictionary<string, object> record, string key, bool value) { if (record.ContainsKey(key) || value) record[key] = value; }
        private static void SetArray(Dictionary<string, object> record, string key, List<object> value) { if (record.ContainsKey(key) || value.Count > 0) record[key] = value; }
        private static int CountArray(Dictionary<string, object> record, string key) { return record.TryGetValue(key, out object value) ? (value as object[])?.Length ?? (value as List<object>)?.Count ?? 0 : 0; }
        private static IEnumerable<string> AsStrings(object value) { var a = value as object[]; if (a != null) return a.Select(Convert.ToString); var b = value as List<object>; return b == null ? Enumerable.Empty<string>() : b.Select(Convert.ToString); }
        private static int ClampNumber(Dictionary<string, object> map, string key) { if (map == null || !map.TryGetValue(key, out object value)) return 0; try { return Math.Max(-10000, Math.Min(10000, Convert.ToInt32(value))); } catch { return 0; } }
        private string PrettyJson(object value)
        {
            string compact = serializer.Serialize(value); var result = new StringBuilder(); int depth = 0; bool quoted = false, escaped = false;
            foreach (char c in compact)
            {
                if (quoted)
                {
                    result.Append(c); if (escaped) escaped = false; else if (c == '\\') escaped = true; else if (c == '"') quoted = false; continue;
                }
                if (c == '"') { quoted = true; result.Append(c); }
                else if (c == '{' || c == '[') { result.Append(c); depth++; result.AppendLine(); result.Append(' ', depth * 2); }
                else if (c == '}' || c == ']') { depth--; result.AppendLine(); result.Append(' ', Math.Max(0, depth) * 2); result.Append(c); }
                else if (c == ',') { result.Append(c); result.AppendLine(); result.Append(' ', depth * 2); }
                else if (c == ':') result.Append(": "); else if (!char.IsWhiteSpace(c)) result.Append(c);
            }
            return result.ToString();
        }
    }

}
