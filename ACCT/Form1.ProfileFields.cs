using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private sealed class ProfileField
        {
            public readonly string Label, Value, Text;
            public readonly List<TooltipBlock> Details;
            public readonly bool BoldLabel;

            public ProfileField(string label, string value, List<TooltipBlock> details, bool boldLabel = false)
            {
                Label = label.Trim();
                Value = value.Trim();
                Text = FormatDetail(Label, Value);
                Details = details;
                BoldLabel = boldLabel;
            }
        }

        private const int ProfilePagerHeight = 23;
        private const int ProfileHeaderBottomInset = 5;
        private const int CompactProfileFieldRightInset = 4;
        private const float ProfileFieldFontSize = 8f;
        private const float CompactProfileFieldFontSize = 7.5f;
        // Match WinForms Label when a word itself is wider than the field.
        private const TextFormatFlags ProfileFieldWrap =
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        private readonly Timer profileFieldsResizeTimer = new Timer { Interval = 110 };
        private List<ProfileField> profileFields = new List<ProfileField>();
        private readonly List<int> profilePageStarts = new List<int>();
        private int[] measuredProfileFieldHeights = Array.Empty<int>();
        private Character profileFieldsCharacter;
        private int firstVisibleProfileField;
        private Font profileFieldFont;
        private Panel profileFieldsHost, profilePager;
        private Button previousProfilePageButton, nextProfilePageButton;
        private Label profilePageCounter;

        private void CreateProfileFieldsPager()
        {
            if (profileFieldFont == null)
                profileFieldFont = interfaceFonts.Get(ProfileFieldFontSize);

            // Both panels sit inside the rounded border. Inherit the solid card color
            // so resizing the empty area never replays the header's background and border.
            profileFieldsHost = new Panel { Name = "ProfileFields" };
            profilePager = new Panel { Name = "ProfileFieldsPager", Visible = false };
            previousProfilePageButton = CreateActionButton("‹");
            nextProfilePageButton = CreateActionButton("›");
            previousProfilePageButton.Name = "PreviousProfilePage";
            nextProfilePageButton.Name = "NextProfilePage";
            previousProfilePageButton.Click += (sender, args) => MoveProfilePage(-1);
            nextProfilePageButton.Click += (sender, args) => MoveProfilePage(1);
            profilePageCounter = new Label
            {
                Name = "ProfilePageCounter", TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent, UseMnemonic = false, Font = profileFieldFont
            };
            profilePager.Controls.AddRange(new Control[] { previousProfilePageButton, profilePageCounter, nextProfilePageButton });
            PanelCharacterHeader.Controls.AddRange(new Control[] { profileFieldsHost, profilePager });
        }

        private void LayoutProfileFieldsArea()
        {
            if (profileFieldsHost == null || profileFieldsHost.IsDisposed) return;

            int left = LabelCharacterName.Left;
            int top = LabelCompletionStatus.Bottom + 2;
            int bottom = PanelCharacterHeader.Height - ProfileHeaderBottomInset;
            int width = Math.Max(1, LabelCharacterName.Width);
            int fieldBottom = profilePageStarts.Count > 1 ? bottom - ProfilePagerHeight : bottom;
            int compactWidth = Math.Max(width, PanelCharacterHeader.ClientSize.Width - left - CompactProfileFieldRightInset);
            profileFieldsHost.SetBounds(left, top, compactWidth, Math.Max(0, fieldBottom - top));
            profilePager.SetBounds(left, bottom - ProfilePagerHeight, width, ProfilePagerHeight);
            int arrowWidth = Math.Min(23, width / 3);
            int pagerWidth = Math.Min(width, 100);
            int pagerLeft = width - pagerWidth;
            previousProfilePageButton.SetBounds(pagerLeft, 1, arrowWidth, ProfilePagerHeight - 2);
            nextProfilePageButton.SetBounds(width - arrowWidth, 1, arrowWidth, ProfilePagerHeight - 2);
            profilePageCounter.SetBounds(pagerLeft + arrowWidth, 0, Math.Max(0, pagerWidth - 2 * arrowWidth), ProfilePagerHeight);
        }

        private int MeasureProfileField(string text, int width, int horizontalInset = 8, Font font = null)
        {
            return Math.Max(16, TextRenderer.MeasureText(text, font ?? profileFieldFont,
                new Size(Math.Max(1, width - horizontalInset), 10000), ProfileFieldWrap).Height + 2);
        }

        private int MeasureProfileFieldUpTo(string text, int width, int limit, int horizontalInset = 8, Font font = null)
        {
            // A field taller than the card gets a preview. Measuring its remaining
            // lines cannot change its page, so grow the measured prefix only until it overflows.
            int length = Math.Min(192, text.Length);
            while (length < text.Length)
            {
                if (MeasureProfileField(text.Substring(0, length), width, horizontalInset, font) > limit)
                    return limit + 1;
                length += Math.Min(length, text.Length - length);
            }
            return Math.Min(limit + 1, MeasureProfileField(text, width, horizontalInset, font));
        }

        private Rectangle GetBoldProfileValueBounds(ProfileField field, int width, int height, Font labelFont, Font valueFont)
        {
            string label = field.Label + ":";
            int labelWidth = TextRenderer.MeasureText(label, labelFont, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
            int labelHeight = Math.Max(16, labelFont.Height + 2);
            int valueWidth = width - labelWidth;
            // A short value can stay inline even when the label uses most of the row.
            bool fitsInline = valueWidth >= labelWidth ||
                (valueWidth > 0 && MeasureProfileFieldUpTo(field.Value, valueWidth, labelHeight, horizontalInset: 0, font: valueFont) <= labelHeight);
            if (fitsInline) return new Rectangle(labelWidth, 0, valueWidth, height);

            int wrappedLabelHeight = Math.Max(labelHeight, TextRenderer.MeasureText(label, labelFont,
                new Size(width, 10000), ProfileFieldWrap).Height + 2);
            return new Rectangle(0, wrappedLabelHeight, width, Math.Max(0, height - wrappedLabelHeight));
        }

        private int MeasureProfileFieldUpTo(ProfileField field, int width, int limit)
        {
            if (!field.BoldLabel) return MeasureProfileFieldUpTo(field.Text, width, limit);
            var labelFont = interfaceFonts.Get(ProfileFieldFontSize, FontStyle.Bold);
            var value = GetBoldProfileValueBounds(field, width, limit, labelFont, profileFieldFont);
            return MeasureBoldProfileFieldUpTo(field, value, labelFont, profileFieldFont);
        }

        private int MeasureBoldProfileFieldUpTo(ProfileField field, Rectangle value, Font labelFont, Font valueFont) =>
            Math.Max(labelFont.Height + 2, value.Top +
                MeasureProfileFieldUpTo(field.Value, value.Width, value.Height, horizontalInset: 0, font: valueFont));

        private void ReflowProfileFields()
        {
            profileFieldsReflowPending = false;
            if (profileFieldsHost == null || profileFieldsHost.IsDisposed || LabelCompletionStatus == null) return;

            int width = Math.Max(1, LabelCharacterName.Width);
            int space = Math.Max(16, CharacterHeaderHeight - ProfileHeaderBottomInset - LabelCompletionStatus.Bottom - 2);
            measuredProfileFieldHeights = profileFields.Select(field => MeasureProfileFieldUpTo(field, width, space)).ToArray();
            var heights = measuredProfileFieldHeights;
            profilePageStarts.Clear();
            if (heights.Length > 0)
            {
                profilePageStarts.Add(0);
                if (heights.Sum(height => (long)height) > space && heights.Length > 1)
                {
                    int pageHeight = Math.Max(16, space - ProfilePagerHeight);
                    int used = 0;
                    for (int i = 0; i < heights.Length; i++)
                    {
                        int rowHeight = Math.Min(pageHeight, heights[i]);
                        if (used > 0 && used + rowHeight > pageHeight)
                        {
                            profilePageStarts.Add(i);
                            used = 0;
                        }
                        used += rowHeight;
                    }
                }
            }
            RenderProfilePage();
        }

        private void MoveProfilePage(int direction)
        {
            if (profileFieldsResizeTimer.Enabled)
            {
                profileFieldsResizeTimer.Stop();
                ReflowProfileFields();
            }
            int page = profilePageStarts.FindLastIndex(start => start <= firstVisibleProfileField);
            int next = page + direction;
            if (next < 0 || next >= profilePageStarts.Count) return;
            firstVisibleProfileField = profilePageStarts[next];
            RenderProfilePage();
        }

        private void RenderProfilePage()
        {
            if (richMetadataPopup?.AnchorControl?.Parent == profileFieldsHost)
                HideRichMetadataPopup();

            profilePager.Visible = profilePageStarts.Count > 1;
            LayoutProfileFieldsArea();
            profileFieldsHost.SuspendLayout();
            try
            {
                foreach (Control row in profileFieldsHost.Controls.Cast<Control>().ToList())
                    row.Dispose();

                if (profilePageStarts.Count == 0) return;
                int page = Math.Max(0, profilePageStarts.FindLastIndex(start => start <= firstVisibleProfileField));
                int pageStart = profilePageStarts[page];
                int end = page + 1 < profilePageStarts.Count ? profilePageStarts[page + 1] : profileFields.Count;
                int top = 0;
                for (int i = pageStart; i < end; i++)
                {
                    ProfileField field = profileFields[i];
                    int height = measuredProfileFieldHeights[i];
                    bool shortened = height > profileFieldsHost.Height;
                    int rowHeight = Math.Min(height, profileFieldsHost.Height);
                    var valueBounds = new Rectangle(0, 0, LabelCharacterName.Width, rowHeight);
                    Font valueFont = profileFieldFont;
                    bool splitLabel = field.BoldLabel;
                    if (splitLabel)
                    {
                        var labelFont = interfaceFonts.Get(ProfileFieldFontSize, FontStyle.Bold);
                        var bounds = GetBoldProfileValueBounds(field, valueBounds.Width, valueBounds.Height, labelFont, valueFont);
                        if (shortened)
                        {
                            var compactLabel = interfaceFonts.Get(CompactProfileFieldFontSize, FontStyle.Bold);
                            var compactValue = interfaceFonts.Get(CompactProfileFieldFontSize);
                            int compactWidth = profileFieldsHost.Width;
                            var compactBounds = GetBoldProfileValueBounds(field, compactWidth, rowHeight, compactLabel, compactValue);
                            if (compactBounds.Height >= 16 &&
                                MeasureBoldProfileFieldUpTo(field, compactBounds, compactLabel, compactValue) <= rowHeight)
                            {
                                labelFont = compactLabel;
                                valueFont = compactValue;
                                bounds = compactBounds;
                                valueBounds.Width = compactWidth;
                                shortened = false;
                            }
                        }
                        splitLabel = bounds.Height >= 16;
                        if (splitLabel)
                        {
                            var label = new Label
                            {
                                Text = field.Label + ":", Font = labelFont,
                                ForeColor = FlowLayoutPanelDetails.ForeColor, BackColor = Color.Transparent,
                                UseMnemonic = false
                            };
                            label.SetBounds(0, top, bounds.X > 0 ? bounds.X : valueBounds.Width,
                                bounds.Y > 0 ? bounds.Y : rowHeight);
                            profileFieldsHost.Controls.Add(label);
                            valueBounds = bounds;
                        }
                    }
                    string content = splitLabel ? field.Value : field.Text;
                    string text = shortened ? CreateProfileFieldPreview(content, valueBounds.Width, valueBounds.Height) : content;
                    List<TooltipBlock> blocks = field.Details;
                    if (shortened)
                    {
                        bool hasDetails = field.Details?.Count > 0;
                        blocks = new List<TooltipBlock> { new TooltipBlock { Title = field.Label, Description = hasDetails ? null : field.Value } };
                        if (hasDetails) blocks.AddRange(field.Details);
                    }

                    Label row;
                    if (blocks?.Count > 0)
                    {
                        int linkStart = shortened || splitLabel ? 0 : field.Label.Length + 2;
                        var link = new SkillTooltipLinkLabel
                        {
                            Text = text, LinkArea = new LinkArea(linkStart, text.Length - linkStart), LinkBehavior = LinkBehavior.AlwaysUnderline,
                            LinkColor = FlowLayoutPanelDetails.ForeColor, ActiveLinkColor = FlowLayoutPanelDetails.ForeColor,
                            VisitedLinkColor = FlowLayoutPanelDetails.ForeColor, AccessibleName = shortened ? field.Label : field.Text
                        };
                        link.LinkClicked += (sender, args) => ShowRichMetadataPopup(link, blocks);
                        row = link;
                    }
                    else
                        row = new Label { ForeColor = FlowLayoutPanelDetails.ForeColor };
                    row.Text = text;
                    row.Font = valueFont;
                    row.UseMnemonic = false;
                    row.AutoSize = false;
                    row.BackColor = Color.Transparent;
                    row.SetBounds(valueBounds.X, top + valueBounds.Y, valueBounds.Width, valueBounds.Height);
                    profileFieldsHost.Controls.Add(row);
                    top += rowHeight;
                }

                bool canGoBack = page > 0;
                bool canGoForward = page + 1 < profilePageStarts.Count;
                // Move focus before disabling the current arrow so WinForms
                // does not advance to the completion button.
                if (canGoBack && !canGoForward && nextProfilePageButton.Focused)
                {
                    previousProfilePageButton.Enabled = true;
                    previousProfilePageButton.Focus();
                }
                else if (canGoForward && !canGoBack && previousProfilePageButton.Focused)
                {
                    nextProfilePageButton.Enabled = true;
                    nextProfilePageButton.Focus();
                }
                previousProfilePageButton.Enabled = canGoBack;
                nextProfilePageButton.Enabled = canGoForward;
                previousProfilePageButton.AccessibleName = T("Previous fields page");
                nextProfilePageButton.AccessibleName = T("Next fields page");
                uiToolTip?.SetToolTip(previousProfilePageButton, previousProfilePageButton.AccessibleName);
                uiToolTip?.SetToolTip(nextProfilePageButton, nextProfilePageButton.AccessibleName);
                profilePageCounter.Text = (page + 1) + "/" + profilePageStarts.Count;
            }
            finally { profileFieldsHost.ResumeLayout(false); }
        }

        private string CreateProfileFieldPreview(string text, int width, int height)
        {
            string readMore = T("Read more");
            string inline = text.Substring(0, Math.Min(text.Length, 1500)).Replace("\r", " ").Replace("\n", " ");
            string Preview(int length) => length == 0 ? readMore :
                inline.Substring(0, length).TrimEnd() + "…" + Environment.NewLine + readMore;

            int low = 0;
            int high = inline.Length;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                // The preview and its link share one control, with no horizontal inset.
                if (MeasureProfileField(Preview(middle), width, horizontalInset: 0) <= height) low = middle;
                else high = middle - 1;
            }
            if (low > 0 && char.IsHighSurrogate(inline[low - 1])) low--;
            return Preview(low);
        }
    }
}
