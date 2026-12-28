namespace AliceSoftCharacterCompletionTracker
{
    partial class Form1
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">True to dispose managed resources; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Codice generato da Progettazione Windows Form

        /// <summary>
        /// Required method for Designer support. Do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.AppMenuStrip = new AliceSoftCharacterCompletionTracker.ActivationAwareMenuStrip();
            this.GameMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.GameDaiAkujiMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.GameDaiBanchouMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.GameDaiTeikokuMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.GameSengokuRanceMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.GameCustomMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.OptionsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ValidateJsonFilesMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.OpenDataFolderMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.OpenProgressFolderMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.GameProgressMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.HelpMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ThumbnailGuideMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.CustomGameGuideMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ChangelogMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.AboutMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.AffiliationFilterButton = new System.Windows.Forms.Button();
            this.MetadataFilterButton = new System.Windows.Forms.Button();
            this.RouteFilterComboBox = new System.Windows.Forms.ComboBox();
            this.PanelStatusFilter = new System.Windows.Forms.Panel();
            this.panel1 = new System.Windows.Forms.Panel();
            this.FlowLayoutPanelCharacterGallery = new ScrollableFlowPanel();
            this.TextBoxSearch = new ThemeSearchBox();
            this.Panel2 = new System.Windows.Forms.Panel();
            this.FlowLayoutPanelDetails = new CompositedDetailsPanel();
            this.AppMenuStrip.SuspendLayout();
            this.PanelStatusFilter.SuspendLayout();
            this.panel1.SuspendLayout();
            this.Panel2.SuspendLayout();
            this.SuspendLayout();
            // 
            // AppMenuStrip
            // 
            this.AppMenuStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.GameMenuItem,
            this.OptionsMenuItem,
            this.HelpMenuItem});
            this.AppMenuStrip.Location = new System.Drawing.Point(0, 0);
            this.AppMenuStrip.Name = "AppMenuStrip";
            this.AppMenuStrip.Size = new System.Drawing.Size(767, 24);
            this.AppMenuStrip.TabIndex = 9;
            this.AppMenuStrip.Text = "AppMenuStrip";
            // 
            // GameMenuItem
            // 
            this.GameMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.GameDaiAkujiMenuItem,
            this.GameDaiBanchouMenuItem,
            this.GameDaiTeikokuMenuItem,
            this.GameSengokuRanceMenuItem,
            this.GameCustomMenuItem});
            this.GameMenuItem.Name = "GameMenuItem";
            this.GameMenuItem.Size = new System.Drawing.Size(50, 20);
            this.GameMenuItem.Text = "Game";
            // 
            // GameDaiAkujiMenuItem
            // 
            this.GameDaiAkujiMenuItem.Checked = true;
            this.GameDaiAkujiMenuItem.CheckState = System.Windows.Forms.CheckState.Checked;
            this.GameDaiAkujiMenuItem.Name = "GameDaiAkujiMenuItem";
            this.GameDaiAkujiMenuItem.Size = new System.Drawing.Size(159, 22);
            this.GameDaiAkujiMenuItem.Text = "DaiAkuji";
            // 
            // GameDaiBanchouMenuItem
            // 
            this.GameDaiBanchouMenuItem.Name = "GameDaiBanchouMenuItem";
            this.GameDaiBanchouMenuItem.Size = new System.Drawing.Size(159, 22);
            this.GameDaiBanchouMenuItem.Text = "DaiBanchou";
            // 
            // GameDaiTeikokuMenuItem
            // 
            this.GameDaiTeikokuMenuItem.Name = "GameDaiTeikokuMenuItem";
            this.GameDaiTeikokuMenuItem.Size = new System.Drawing.Size(159, 22);
            this.GameDaiTeikokuMenuItem.Text = "DaiTeikoku";
            // 
            // GameSengokuRanceMenuItem
            // 
            this.GameSengokuRanceMenuItem.Name = "GameSengokuRanceMenuItem";
            this.GameSengokuRanceMenuItem.Size = new System.Drawing.Size(159, 22);
            this.GameSengokuRanceMenuItem.Text = "Sengoku Rance";
            // 
            // GameCustomMenuItem
            // 
            this.GameCustomMenuItem.Name = "GameCustomMenuItem";
            this.GameCustomMenuItem.Size = new System.Drawing.Size(159, 22);
            this.GameCustomMenuItem.Text = "Custom Game...";
            // 
            // OptionsMenuItem
            // 
            this.OptionsMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.ValidateJsonFilesMenuItem,
            this.OpenDataFolderMenuItem,
            this.GameProgressMenuItem,
            this.OpenProgressFolderMenuItem});
            this.OptionsMenuItem.Name = "OptionsMenuItem";
            this.OptionsMenuItem.Size = new System.Drawing.Size(61, 20);
            this.OptionsMenuItem.Text = "Options";
            //
            // ValidateJsonFilesMenuItem
            //
            this.ValidateJsonFilesMenuItem.Name = "ValidateJsonFilesMenuItem";
            this.ValidateJsonFilesMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ValidateJsonFilesMenuItem.Text = "Validate JSON Files";
            // 
            // OpenDataFolderMenuItem
            // 
            this.OpenDataFolderMenuItem.Name = "OpenDataFolderMenuItem";
            this.OpenDataFolderMenuItem.Size = new System.Drawing.Size(202, 22);
            this.OpenDataFolderMenuItem.Text = "Open Active Data Folder";
            // 
            // OpenProgressFolderMenuItem
            // 
            this.OpenProgressFolderMenuItem.Name = "OpenProgressFolderMenuItem";
            this.OpenProgressFolderMenuItem.Size = new System.Drawing.Size(202, 22);
            this.OpenProgressFolderMenuItem.Text = "Open Progress Folder";
            //
            // GameProgressMenuItem
            //
            this.GameProgressMenuItem.Name = "GameProgressMenuItem";
            this.GameProgressMenuItem.Size = new System.Drawing.Size(202, 22);
            this.GameProgressMenuItem.Text = "Game Progress";
            // 
            // HelpMenuItem
            // 
            this.HelpMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.ThumbnailGuideMenuItem,
            this.CustomGameGuideMenuItem,
            this.ChangelogMenuItem,
            this.AboutMenuItem});
            this.HelpMenuItem.Name = "HelpMenuItem";
            this.HelpMenuItem.Size = new System.Drawing.Size(44, 20);
            this.HelpMenuItem.Text = "Help";
            // 
            // ThumbnailGuideMenuItem
            // 
            this.ThumbnailGuideMenuItem.Name = "ThumbnailGuideMenuItem";
            this.ThumbnailGuideMenuItem.Size = new System.Drawing.Size(217, 22);
            this.ThumbnailGuideMenuItem.Text = "Thumbnail Settings Guide";
            // 
            // CustomGameGuideMenuItem
            // 
            this.CustomGameGuideMenuItem.Name = "CustomGameGuideMenuItem";
            this.CustomGameGuideMenuItem.Size = new System.Drawing.Size(217, 22);
            this.CustomGameGuideMenuItem.Text = "Custom Game Setup Guide";
            // 
            // ChangelogMenuItem
            //
            this.ChangelogMenuItem.Name = "ChangelogMenuItem";
            this.ChangelogMenuItem.Size = new System.Drawing.Size(217, 22);
            this.ChangelogMenuItem.Text = "Changelog";
            //
            // AboutMenuItem
            // 
            this.AboutMenuItem.Name = "AboutMenuItem";
            this.AboutMenuItem.Size = new System.Drawing.Size(217, 22);
            this.AboutMenuItem.Text = "About ACCT";
            // 
            // AffiliationFilterButton
            // 
            this.AffiliationFilterButton.Location = new System.Drawing.Point(13, 64);
            this.AffiliationFilterButton.Name = "AffiliationFilterButton";
            this.AffiliationFilterButton.Size = new System.Drawing.Size(94, 25);
            this.AffiliationFilterButton.TabIndex = 7;
            this.AffiliationFilterButton.Text = "All Affiliations";
            this.AffiliationFilterButton.UseVisualStyleBackColor = true;
            //
            // MetadataFilterButton
            //
            this.MetadataFilterButton.Location = new System.Drawing.Point(112, 64);
            this.MetadataFilterButton.Name = "MetadataFilterButton";
            this.MetadataFilterButton.Size = new System.Drawing.Size(94, 25);
            this.MetadataFilterButton.TabIndex = 11;
            this.MetadataFilterButton.Text = "Tags";
            this.MetadataFilterButton.UseVisualStyleBackColor = true;
            // 
            // RouteFilterComboBox
            // 
            this.RouteFilterComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.RouteFilterComboBox.FormattingEnabled = true;
            this.RouteFilterComboBox.Location = new System.Drawing.Point(211, 64);
            this.RouteFilterComboBox.Name = "RouteFilterComboBox";
            this.RouteFilterComboBox.Size = new System.Drawing.Size(91, 25);
            this.RouteFilterComboBox.DropDownWidth = 190;
            this.RouteFilterComboBox.TabIndex = 10;
            this.RouteFilterComboBox.Visible = false;
            // 
            // PanelStatusFilter
            // 
            this.PanelStatusFilter.Location = new System.Drawing.Point(13, 11);
            this.PanelStatusFilter.Name = "PanelStatusFilter";
            this.PanelStatusFilter.Size = new System.Drawing.Size(289, 25);
            this.PanelStatusFilter.TabIndex = 8;
            // 
            // panel1
            // 
            this.panel1.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.panel1.Controls.Add(this.PanelStatusFilter);
            this.panel1.Controls.Add(this.FlowLayoutPanelCharacterGallery);
            this.panel1.Controls.Add(this.AffiliationFilterButton);
            this.panel1.Controls.Add(this.MetadataFilterButton);
            this.panel1.Controls.Add(this.RouteFilterComboBox);
            this.panel1.Controls.Add(this.TextBoxSearch);
            this.panel1.Dock = System.Windows.Forms.DockStyle.Left;
            this.panel1.Location = new System.Drawing.Point(0, 24);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(315, 532);
            this.panel1.TabIndex = 5;
            // 
            // FlowLayoutPanelCharacterGallery
            // 
            this.FlowLayoutPanelCharacterGallery.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.FlowLayoutPanelCharacterGallery.AutoScroll = true;
            this.FlowLayoutPanelCharacterGallery.Location = new System.Drawing.Point(13, 91);
            this.FlowLayoutPanelCharacterGallery.Name = "FlowLayoutPanelCharacterGallery";
            this.FlowLayoutPanelCharacterGallery.Size = new System.Drawing.Size(295, 441);
            this.FlowLayoutPanelCharacterGallery.TabIndex = 6;
            // 
            // TextBoxSearch
            // 
            this.TextBoxSearch.Location = new System.Drawing.Point(13, 38);
            this.TextBoxSearch.Name = "TextBoxSearch";
            this.TextBoxSearch.Size = new System.Drawing.Size(289, 20);
            this.TextBoxSearch.TabIndex = 5;
            // 
            // Panel2
            // 
            this.Panel2.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.Panel2.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.Panel2.Controls.Add(this.FlowLayoutPanelDetails);
            this.Panel2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.Panel2.Location = new System.Drawing.Point(315, 24);
            this.Panel2.Name = "Panel2";
            this.Panel2.Size = new System.Drawing.Size(452, 532);
            this.Panel2.TabIndex = 6;
            // 
            // FlowLayoutPanelDetails
            // 
            this.FlowLayoutPanelDetails.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.FlowLayoutPanelDetails.AutoScroll = true;
            this.FlowLayoutPanelDetails.FlowDirection = System.Windows.Forms.FlowDirection.TopDown;
            this.FlowLayoutPanelDetails.Location = new System.Drawing.Point(5, 11);
            this.FlowLayoutPanelDetails.Name = "FlowLayoutPanelDetails";
            this.FlowLayoutPanelDetails.Size = new System.Drawing.Size(447, 521);
            this.FlowLayoutPanelDetails.TabIndex = 5;
            this.FlowLayoutPanelDetails.WrapContents = false;
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(767, 556);
            this.Controls.Add(this.Panel2);
            this.Controls.Add(this.panel1);
            this.Controls.Add(this.AppMenuStrip);
            this.MainMenuStrip = this.AppMenuStrip;
            this.Name = "Form1";
            this.Text = "AliceSoft Character Completion Tracker (ACCT)";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.AppMenuStrip.ResumeLayout(false);
            this.AppMenuStrip.PerformLayout();
            this.PanelStatusFilter.ResumeLayout(false);
            this.panel1.ResumeLayout(false);
            this.panel1.PerformLayout();
            this.Panel2.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private AliceSoftCharacterCompletionTracker.ActivationAwareMenuStrip AppMenuStrip;
        private System.Windows.Forms.ToolStripMenuItem GameMenuItem;
        private System.Windows.Forms.ToolStripMenuItem GameDaiAkujiMenuItem;
        private System.Windows.Forms.ToolStripMenuItem GameDaiBanchouMenuItem;
        private System.Windows.Forms.ToolStripMenuItem GameDaiTeikokuMenuItem;
        private System.Windows.Forms.ToolStripMenuItem GameSengokuRanceMenuItem;
        private System.Windows.Forms.ToolStripMenuItem GameCustomMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OptionsMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ValidateJsonFilesMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OpenDataFolderMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OpenProgressFolderMenuItem;
        private System.Windows.Forms.ToolStripMenuItem GameProgressMenuItem;
        private System.Windows.Forms.ToolStripMenuItem HelpMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ThumbnailGuideMenuItem;
        private System.Windows.Forms.ToolStripMenuItem CustomGameGuideMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ChangelogMenuItem;
        private System.Windows.Forms.ToolStripMenuItem AboutMenuItem;
        private System.Windows.Forms.Panel PanelStatusFilter;
        private System.Windows.Forms.Button AffiliationFilterButton;
        private System.Windows.Forms.Button MetadataFilterButton;
        private System.Windows.Forms.ComboBox RouteFilterComboBox;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Panel Panel2;
        private CompositedDetailsPanel FlowLayoutPanelDetails;
        private ThemeSearchBox TextBoxSearch;
        private ScrollableFlowPanel FlowLayoutPanelCharacterGallery;
    }
}

