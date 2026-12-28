using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm
    {
        private Dictionary<string, object> routeFile;
        private readonly ListBox routeList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly TextBox routeName = new TextBox { Dock = DockStyle.Top };
        private readonly CheckedListBox availability = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        private readonly Label availabilityTitle = new Label { AutoSize = true };
        private static readonly StringComparer RouteComparer = StringComparer.OrdinalIgnoreCase;

        private static bool IsCompanionFile(string name)
        {
            return RouteComparer.Equals(name, "ui.json") || RouteComparer.Equals(name, "routes.json") ||
                RouteComparer.Equals(name, GameProgressFileName);
        }

        private TabPage BuildRoutesTab()
        {
            var page = new TabPage("Routes");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int weight in new[] { 0, 50, 0, 0, 0, 50 })
                layout.RowStyles.Add(weight == 0 ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Percent, weight));
            layout.Controls.Add(new Label { Text = "Game routes (in filter order)", AutoSize = true }, 0, 0);
            layout.Controls.Add(routeList, 0, 1);
            layout.Controls.Add(routeName, 0, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AddButton(actions, "Add", () => EditRoute(false));
            AddButton(actions, "Rename", () => EditRoute(true));
            AddButton(actions, "Remove", RemoveRoute);
            AddButton(actions, "Move up", () => MoveRoute(-1));
            AddButton(actions, "Move down", () => MoveRoute(1));
            layout.Controls.Add(actions, 0, 3);
            layout.Controls.Add(availabilityTitle, 0, 4);
            layout.Controls.Add(availability, 0, 5);
            routeList.SelectedIndexChanged += (s, e) => routeName.Text = routeList.SelectedItem as string ?? "";
            availability.ItemCheck += (s, e) =>
            {
                if (loading || currentIndex < 0) return;
                var selected = new List<object>();
                for (int i = 0; i < availability.Items.Count; i++)
                    if (i == e.Index ? e.NewValue == CheckState.Checked : availability.GetItemChecked(i))
                        selected.Add(availability.Items[i]);
                SetArray(characters[currentIndex], "AvailableRoutes", selected);
                MarkDirty();
            };
            availabilityTitle.Text = "Select a character to edit route availability.";
            page.Controls.Add(layout);
            return page;
        }

        private Dictionary<string, object> ReadRoutes(string path, string json)
        {
            if (json == null) return null;
            JsonDuplicateKeyValidation.RejectDuplicateProperties(json, path);
            try
            {
                var root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null || !root.TryGetValue("Routes", out object value) || !(value is object[] names))
                    throw new InvalidDataException("Expected an object with a Routes array.");
                var seen = new HashSet<string>(RouteComparer);
                foreach (object item in names)
                {
                    if (!(item is string name) || string.IsNullOrWhiteSpace(name))
                        throw new InvalidDataException("Each route needs a name.");
                    if (!seen.Add(name.Trim())) throw new InvalidDataException("Duplicate route: " + name);
                }
                return root;
            }
            catch (Exception ex) { throw new InvalidDataException(path + Environment.NewLine + ex.Message, ex); }
        }

        private void LoadRouteList(Dictionary<string, object> source)
        {
            routeFile = source;
            routeList.Items.Clear();
            routeName.Clear();
            if (source != null)
                foreach (string route in AsStrings(source["Routes"])) routeList.Items.Add(route.Trim());
            if (routeList.Items.Count > 0) routeList.SelectedIndex = 0;
        }

        private void ShowAvailableRoutes(Dictionary<string, object> record)
        {
            availability.Items.Clear();
            availability.Enabled = record != null;
            availabilityTitle.Text = record == null ? "Select a character to edit route availability." :
                "Available routes for " + GetString(record, "Name") + " (leave all unchecked for all routes)";
            var assigned = record != null && record.TryGetValue("AvailableRoutes", out object value)
                ? AsStrings(value).ToList() : new List<string>();
            foreach (string route in routeList.Items.Cast<string>().Union(assigned.Where(r => !string.IsNullOrWhiteSpace(r)), RouteComparer))
                availability.Items.Add(route, assigned.Contains(route, RouteComparer));
        }

        private void EditRoute(bool rename)
        {
            string name = routeName.Text.Trim();
            int index = routeList.SelectedIndex;
            if (rename && index < 0) return;
            if (name.Length == 0 || routeList.Items.Cast<string>().Where((s, i) => !rename || i != index).Contains(name, RouteComparer))
            {
                EditorDialogs.Notice(this, "Enter a unique, non-empty route name.", "Route name");
                return;
            }
            StoreCurrent();
            if (rename)
            {
                string old = (string)routeList.Items[index];
                foreach (var record in characters)
                {
                    if (!record.TryGetValue("AvailableRoutes", out object value)) continue;
                    var assignments = AsObjectList(value);
                    if (assignments == null || !assignments.Any(a => RouteComparer.Equals(a as string, old))) continue;
                    record["AvailableRoutes"] = assignments.Select(a => RouteComparer.Equals(a as string, old) ? name : a).ToList();
                }
                routeList.Items[index] = name;
            }
            else index = routeList.Items.Add(name);
            routeList.SelectedIndex = index;
            RenderCurrent();
            MarkDirty();
        }

        private void RemoveRoute()
        {
            int index = routeList.SelectedIndex;
            if (index < 0) return;
            string name = (string)routeList.Items[index];
            var assigned = characters.Where(c => c.TryGetValue("AvailableRoutes", out object v) && AsStrings(v).Contains(name, RouteComparer)).ToList();
            if (assigned.Count > 0 && !EditorDialogs.Confirm(this, "Remove " + name + " from the game and from " + assigned.Count +
                " character(s)? Characters with no remaining restrictions become available on all routes.", "Remove route",
                SystemIcons.Question, defaultNo: true)) return;
            StoreCurrent();
            foreach (var record in assigned)
                record["AvailableRoutes"] = AsObjectList(record["AvailableRoutes"]).Where(a => !RouteComparer.Equals(a as string, name)).ToList();
            routeList.Items.RemoveAt(index);
            routeList.SelectedIndex = Math.Min(index, routeList.Items.Count - 1);
            routeName.Text = routeList.SelectedItem as string ?? "";
            RenderCurrent();
            MarkDirty();
        }

        private void MoveRoute(int delta)
        {
            int index = routeList.SelectedIndex, target = index + delta;
            if (index < 0 || target < 0 || target >= routeList.Items.Count) return;
            StoreCurrent();
            object item = routeList.Items[index];
            routeList.Items.RemoveAt(index);
            routeList.Items.Insert(target, item);
            routeList.SelectedIndex = target;
            RenderCurrent();
            MarkDirty();
        }

        private void ValidateCharacterRoutes(List<string> problems)
        {
            var known = new HashSet<string>(routeList.Items.Cast<string>(), RouteComparer);
            foreach (var record in characters)
            {
                if (!record.TryGetValue("AvailableRoutes", out object value)) continue;
                var entries = AsObjectList(value);
                string field = GetString(record, "Name") + ".AvailableRoutes";
                if (entries == null) { problems.Add(field + " must be an array."); continue; }
                foreach (object entry in entries)
                    if (!(entry is string name) || !known.Contains(name))
                        problems.Add(field + " contains an undefined route: " + Convert.ToString(entry));
            }
        }

        private string PrepareRouteFile(string destination)
        {
            if (routeFile == null && routeList.Items.Count == 0 && !File.Exists(destination)) return null;
            var result = routeFile == null ? new Dictionary<string, object>() : new Dictionary<string, object>(routeFile);
            result["Routes"] = routeList.Items.Cast<string>().ToArray();
            return PrettyJson(result);
        }
    }
}
