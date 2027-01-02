namespace CodeWalker.Project.Panels
{
    partial class GenerateNavMeshPanel
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(GenerateNavMeshPanel));
            this.MinTextBox = new System.Windows.Forms.TextBox();
            this.label81 = new System.Windows.Forms.Label();
            this.MaxTextBox = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.GenerateButton = new System.Windows.Forms.Button();
            this.label3 = new System.Windows.Forms.Label();
            this.StatusLabel = new System.Windows.Forms.Label();
            this.CellSizeLabel = new System.Windows.Forms.Label();
            this.CellSizeUpDown = new System.Windows.Forms.NumericUpDown();
            this.RadiusLabel = new System.Windows.Forms.Label();
            this.RadiusUpDown = new System.Windows.Forms.NumericUpDown();
            this.MaxStepLabel = new System.Windows.Forms.Label();
            this.MaxStepUpDown = new System.Windows.Forms.NumericUpDown();
            this.SteepSlopeLabel = new System.Windows.Forms.Label();
            this.SteepSlopeUpDown = new System.Windows.Forms.NumericUpDown();
            this.MaxSlopeLabel = new System.Windows.Forms.Label();
            this.MaxSlopeUpDown = new System.Windows.Forms.NumericUpDown();
            this.HeightErrorLabel = new System.Windows.Forms.Label();
            this.HeightErrorUpDown = new System.Windows.Forms.NumericUpDown();
            this.MinAreaLabel = new System.Windows.Forms.Label();
            this.MinAreaUpDown = new System.Windows.Forms.NumericUpDown();
            this.CancelGenerateButton = new System.Windows.Forms.Button();
            this.ViewAreaButton = new System.Windows.Forms.Button();
            this.components = new System.ComponentModel.Container();
            this.ToolTips = new System.Windows.Forms.ToolTip(this.components);
            ((System.ComponentModel.ISupportInitialize)(this.CellSizeUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RadiusUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.MaxStepUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.SteepSlopeUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.MaxSlopeUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.HeightErrorUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.MinAreaUpDown)).BeginInit();
            this.SuspendLayout();
            // 
            // MinTextBox
            // 
            this.MinTextBox.Location = new System.Drawing.Point(87, 131);
            this.MinTextBox.Name = "MinTextBox";
            this.MinTextBox.Size = new System.Drawing.Size(177, 20);
            this.MinTextBox.TabIndex = 46;
            this.MinTextBox.Text = "0, 0";
            // 
            // label81
            // 
            this.label81.AutoSize = true;
            this.label81.Location = new System.Drawing.Point(22, 134);
            this.label81.Name = "label81";
            this.label81.Size = new System.Drawing.Size(56, 13);
            this.label81.TabIndex = 47;
            this.label81.Text = "Min: (X, Y)";
            // 
            // MaxTextBox
            // 
            this.MaxTextBox.Location = new System.Drawing.Point(87, 157);
            this.MaxTextBox.Name = "MaxTextBox";
            this.MaxTextBox.Size = new System.Drawing.Size(177, 20);
            this.MaxTextBox.TabIndex = 48;
            this.MaxTextBox.Text = "50, 50";
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(22, 160);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(59, 13);
            this.label1.TabIndex = 49;
            this.label1.Text = "Max: (X, Y)";
            // 
            // label2
            // 
            this.label2.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.label2.Location = new System.Drawing.Point(12, 9);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(598, 119);
            this.label2.TabIndex = 50;
            this.label2.Text = resources.GetString("label2.Text");
            // 
            // GenerateButton
            // 
            this.GenerateButton.Location = new System.Drawing.Point(87, 308);
            this.GenerateButton.Name = "GenerateButton";
            this.GenerateButton.Size = new System.Drawing.Size(75, 23);
            this.GenerateButton.TabIndex = 67;
            this.GenerateButton.Text = "Generate";
            this.GenerateButton.UseVisualStyleBackColor = true;
            this.GenerateButton.Click += new System.EventHandler(this.GenerateButton_Click);
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(279, 160);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(235, 13);
            this.label3.TabIndex = 52;
            this.label3.Text = "(Rounded to whole nav mesh areas of 150 x 150 m)";
            // 
            // StatusLabel
            // 
            this.StatusLabel.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.StatusLabel.Location = new System.Drawing.Point(84, 344);
            this.StatusLabel.Name = "StatusLabel";
            this.StatusLabel.Size = new System.Drawing.Size(526, 70);
            this.StatusLabel.TabIndex = 69;
            this.StatusLabel.Text = "Ready to generate";
            // 
            // CellSizeLabel
            // 
            this.CellSizeLabel.AutoSize = true;
            this.CellSizeLabel.Location = new System.Drawing.Point(22, 195);
            this.CellSizeLabel.Name = "CellSizeLabel";
            this.CellSizeLabel.Size = new System.Drawing.Size(120, 13);
            this.CellSizeLabel.TabIndex = 53;
            this.CellSizeLabel.Text = "Grid size (m):";
            // 
            // CellSizeUpDown
            // 
            this.CellSizeUpDown.DecimalPlaces = 2;
            this.CellSizeUpDown.Increment = new decimal(new int[] { 5, 0, 0, 131072 });
            this.CellSizeUpDown.Location = new System.Drawing.Point(187, 193);
            this.CellSizeUpDown.Maximum = new decimal(new int[] { 1, 0, 0, 0 });
            this.CellSizeUpDown.Minimum = new decimal(new int[] { 1, 0, 0, 65536 });
            this.CellSizeUpDown.Name = "CellSizeUpDown";
            this.CellSizeUpDown.Size = new System.Drawing.Size(77, 20);
            this.CellSizeUpDown.TabIndex = 54;
            this.ToolTips.SetToolTip(this.CellSizeUpDown, "Smaller is more accurate and slower");
            this.CellSizeUpDown.Value = new decimal(new int[] { 25, 0, 0, 131072 });
            // 
            // RadiusLabel
            // 
            this.RadiusLabel.AutoSize = true;
            this.RadiusLabel.Location = new System.Drawing.Point(22, 221);
            this.RadiusLabel.Name = "RadiusLabel";
            this.RadiusLabel.Size = new System.Drawing.Size(120, 13);
            this.RadiusLabel.TabIndex = 55;
            this.RadiusLabel.Text = "Distance to walls (m):";
            // 
            // RadiusUpDown
            // 
            this.RadiusUpDown.DecimalPlaces = 2;
            this.RadiusUpDown.Increment = new decimal(new int[] { 5, 0, 0, 131072 });
            this.RadiusUpDown.Location = new System.Drawing.Point(187, 219);
            this.RadiusUpDown.Maximum = new decimal(new int[] { 2, 0, 0, 0 });
            this.RadiusUpDown.Minimum = new decimal(new int[] { 0, 0, 0, 0 });
            this.RadiusUpDown.Name = "RadiusUpDown";
            this.RadiusUpDown.Size = new System.Drawing.Size(77, 20);
            this.RadiusUpDown.TabIndex = 56;
            this.ToolTips.SetToolTip(this.RadiusUpDown, "Space that is kept free next to walls and drops");
            this.RadiusUpDown.Value = new decimal(new int[] { 35, 0, 0, 131072 });
            // 
            // MaxStepLabel
            // 
            this.MaxStepLabel.AutoSize = true;
            this.MaxStepLabel.Location = new System.Drawing.Point(22, 247);
            this.MaxStepLabel.Name = "MaxStepLabel";
            this.MaxStepLabel.Size = new System.Drawing.Size(120, 13);
            this.MaxStepLabel.TabIndex = 57;
            this.MaxStepLabel.Text = "Maximum step (m):";
            // 
            // MaxStepUpDown
            // 
            this.MaxStepUpDown.DecimalPlaces = 2;
            this.MaxStepUpDown.Increment = new decimal(new int[] { 5, 0, 0, 131072 });
            this.MaxStepUpDown.Location = new System.Drawing.Point(187, 245);
            this.MaxStepUpDown.Maximum = new decimal(new int[] { 15, 0, 0, 65536 });
            this.MaxStepUpDown.Minimum = new decimal(new int[] { 1, 0, 0, 65536 });
            this.MaxStepUpDown.Name = "MaxStepUpDown";
            this.MaxStepUpDown.Size = new System.Drawing.Size(77, 20);
            this.MaxStepUpDown.TabIndex = 58;
            this.ToolTips.SetToolTip(this.MaxStepUpDown, "Highest step that peds can walk up");
            this.MaxStepUpDown.Value = new decimal(new int[] { 5, 0, 0, 65536 });
            // 
            // SteepSlopeLabel
            // 
            this.SteepSlopeLabel.AutoSize = true;
            this.SteepSlopeLabel.Location = new System.Drawing.Point(22, 273);
            this.SteepSlopeLabel.Name = "SteepSlopeLabel";
            this.SteepSlopeLabel.Size = new System.Drawing.Size(120, 13);
            this.SteepSlopeLabel.TabIndex = 59;
            this.SteepSlopeLabel.Text = "Too steep from (degrees):";
            // 
            // SteepSlopeUpDown
            // 
            this.SteepSlopeUpDown.DecimalPlaces = 0;
            this.SteepSlopeUpDown.Increment = new decimal(new int[] { 1, 0, 0, 0 });
            this.SteepSlopeUpDown.Location = new System.Drawing.Point(187, 271);
            this.SteepSlopeUpDown.Maximum = new decimal(new int[] { 80, 0, 0, 0 });
            this.SteepSlopeUpDown.Minimum = new decimal(new int[] { 10, 0, 0, 0 });
            this.SteepSlopeUpDown.Name = "SteepSlopeUpDown";
            this.SteepSlopeUpDown.Size = new System.Drawing.Size(77, 20);
            this.SteepSlopeUpDown.TabIndex = 60;
            this.ToolTips.SetToolTip(this.SteepSlopeUpDown, "Steeper ground is marked as too steep to walk on");
            this.SteepSlopeUpDown.Value = new decimal(new int[] { 42, 0, 0, 0 });
            // 
            // MaxSlopeLabel
            // 
            this.MaxSlopeLabel.AutoSize = true;
            this.MaxSlopeLabel.Location = new System.Drawing.Point(320, 195);
            this.MaxSlopeLabel.Name = "MaxSlopeLabel";
            this.MaxSlopeLabel.Size = new System.Drawing.Size(120, 13);
            this.MaxSlopeLabel.TabIndex = 61;
            this.MaxSlopeLabel.Text = "Maximum slope (degrees):";
            // 
            // MaxSlopeUpDown
            // 
            this.MaxSlopeUpDown.DecimalPlaces = 0;
            this.MaxSlopeUpDown.Increment = new decimal(new int[] { 1, 0, 0, 0 });
            this.MaxSlopeUpDown.Location = new System.Drawing.Point(485, 193);
            this.MaxSlopeUpDown.Maximum = new decimal(new int[] { 80, 0, 0, 0 });
            this.MaxSlopeUpDown.Minimum = new decimal(new int[] { 10, 0, 0, 0 });
            this.MaxSlopeUpDown.Name = "MaxSlopeUpDown";
            this.MaxSlopeUpDown.Size = new System.Drawing.Size(77, 20);
            this.MaxSlopeUpDown.TabIndex = 62;
            this.ToolTips.SetToolTip(this.MaxSlopeUpDown, "Steeper ground is left out");
            this.MaxSlopeUpDown.Value = new decimal(new int[] { 60, 0, 0, 0 });
            // 
            // HeightErrorLabel
            // 
            this.HeightErrorLabel.AutoSize = true;
            this.HeightErrorLabel.Location = new System.Drawing.Point(320, 221);
            this.HeightErrorLabel.Name = "HeightErrorLabel";
            this.HeightErrorLabel.Size = new System.Drawing.Size(120, 13);
            this.HeightErrorLabel.TabIndex = 63;
            this.HeightErrorLabel.Text = "Height error (m):";
            // 
            // HeightErrorUpDown
            // 
            this.HeightErrorUpDown.DecimalPlaces = 2;
            this.HeightErrorUpDown.Increment = new decimal(new int[] { 5, 0, 0, 131072 });
            this.HeightErrorUpDown.Location = new System.Drawing.Point(485, 219);
            this.HeightErrorUpDown.Maximum = new decimal(new int[] { 1, 0, 0, 0 });
            this.HeightErrorUpDown.Minimum = new decimal(new int[] { 2, 0, 0, 131072 });
            this.HeightErrorUpDown.Name = "HeightErrorUpDown";
            this.HeightErrorUpDown.Size = new System.Drawing.Size(77, 20);
            this.HeightErrorUpDown.TabIndex = 64;
            this.ToolTips.SetToolTip(this.HeightErrorUpDown, "How far polygons can be from the ground. Higher gives fewer polygons");
            this.HeightErrorUpDown.Value = new decimal(new int[] { 1, 0, 0, 65536 });
            // 
            // MinAreaLabel
            // 
            this.MinAreaLabel.AutoSize = true;
            this.MinAreaLabel.Location = new System.Drawing.Point(320, 247);
            this.MinAreaLabel.Name = "MinAreaLabel";
            this.MinAreaLabel.Size = new System.Drawing.Size(120, 13);
            this.MinAreaLabel.TabIndex = 65;
            this.MinAreaLabel.Text = "Minimum area (m\u00B2):";
            // 
            // MinAreaUpDown
            // 
            this.MinAreaUpDown.DecimalPlaces = 0;
            this.MinAreaUpDown.Increment = new decimal(new int[] { 1, 0, 0, 0 });
            this.MinAreaUpDown.Location = new System.Drawing.Point(485, 245);
            this.MinAreaUpDown.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            this.MinAreaUpDown.Minimum = new decimal(new int[] { 0, 0, 0, 0 });
            this.MinAreaUpDown.Name = "MinAreaUpDown";
            this.MinAreaUpDown.Size = new System.Drawing.Size(77, 20);
            this.MinAreaUpDown.TabIndex = 66;
            this.ToolTips.SetToolTip(this.MinAreaUpDown, "Smaller separate pieces are left out");
            this.MinAreaUpDown.Value = new decimal(new int[] { 6, 0, 0, 0 });
            // 
            // CancelGenerateButton
            // 
            this.CancelGenerateButton.Enabled = false;
            this.CancelGenerateButton.Location = new System.Drawing.Point(168, 308);
            this.CancelGenerateButton.Name = "CancelGenerateButton";
            this.CancelGenerateButton.Size = new System.Drawing.Size(75, 23);
            this.CancelGenerateButton.TabIndex = 68;
            this.CancelGenerateButton.Text = "Cancel";
            this.CancelGenerateButton.UseVisualStyleBackColor = true;
            this.CancelGenerateButton.Click += new System.EventHandler(this.CancelGenerateButton_Click);
            // 
            // ViewAreaButton
            // 
            this.ViewAreaButton.Location = new System.Drawing.Point(282, 130);
            this.ViewAreaButton.Name = "ViewAreaButton";
            this.ViewAreaButton.Size = new System.Drawing.Size(130, 23);
            this.ViewAreaButton.TabIndex = 52;
            this.ViewAreaButton.Text = "Area of the camera";
            this.ViewAreaButton.UseVisualStyleBackColor = true;
            this.ViewAreaButton.Click += new System.EventHandler(this.ViewAreaButton_Click);
            // 
            // GenerateNavMeshPanel
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(622, 425);
            this.Controls.Add(this.CellSizeLabel);
            this.Controls.Add(this.CellSizeUpDown);
            this.Controls.Add(this.RadiusLabel);
            this.Controls.Add(this.RadiusUpDown);
            this.Controls.Add(this.MaxStepLabel);
            this.Controls.Add(this.MaxStepUpDown);
            this.Controls.Add(this.SteepSlopeLabel);
            this.Controls.Add(this.SteepSlopeUpDown);
            this.Controls.Add(this.MaxSlopeLabel);
            this.Controls.Add(this.MaxSlopeUpDown);
            this.Controls.Add(this.HeightErrorLabel);
            this.Controls.Add(this.HeightErrorUpDown);
            this.Controls.Add(this.MinAreaLabel);
            this.Controls.Add(this.MinAreaUpDown);
            this.Controls.Add(this.CancelGenerateButton);
            this.Controls.Add(this.ViewAreaButton);
            this.Controls.Add(this.StatusLabel);
            this.Controls.Add(this.label3);
            this.Controls.Add(this.GenerateButton);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.MaxTextBox);
            this.Controls.Add(this.label1);
            this.Controls.Add(this.MinTextBox);
            this.Controls.Add(this.label81);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "GenerateNavMeshPanel";
            this.Text = "Generate Nav Meshes";
            ((System.ComponentModel.ISupportInitialize)(this.CellSizeUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RadiusUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.MaxStepUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.SteepSlopeUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.MaxSlopeUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.HeightErrorUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.MinAreaUpDown)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.TextBox MinTextBox;
        private System.Windows.Forms.Label label81;
        private System.Windows.Forms.TextBox MaxTextBox;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Button GenerateButton;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Label StatusLabel;
        private System.Windows.Forms.Label CellSizeLabel;
        private System.Windows.Forms.NumericUpDown CellSizeUpDown;
        private System.Windows.Forms.Label RadiusLabel;
        private System.Windows.Forms.NumericUpDown RadiusUpDown;
        private System.Windows.Forms.Label MaxStepLabel;
        private System.Windows.Forms.NumericUpDown MaxStepUpDown;
        private System.Windows.Forms.Label SteepSlopeLabel;
        private System.Windows.Forms.NumericUpDown SteepSlopeUpDown;
        private System.Windows.Forms.Label MaxSlopeLabel;
        private System.Windows.Forms.NumericUpDown MaxSlopeUpDown;
        private System.Windows.Forms.Label HeightErrorLabel;
        private System.Windows.Forms.NumericUpDown HeightErrorUpDown;
        private System.Windows.Forms.Label MinAreaLabel;
        private System.Windows.Forms.NumericUpDown MinAreaUpDown;
        private System.Windows.Forms.Button CancelGenerateButton;
        private System.Windows.Forms.Button ViewAreaButton;
        private System.Windows.Forms.ToolTip ToolTips;
    }
}