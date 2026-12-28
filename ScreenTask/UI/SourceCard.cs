using System;
using System.Drawing;
using System.Windows.Forms;
using ScreenTask.Core.Capture;
using ScreenTask.Localization;

namespace ScreenTask.UI
{
    /// <summary>
    /// A native WinForms Panel card representing a shareable physical display or application window.
    /// </summary>
    public class SourceCard : Panel
    {
        private ICaptureSource? _source;
        private bool _isSelected;
        private Palette _colors = Palette.Light;

        internal void ApplyPalette(Palette palette)
        {
            _colors = palette;
            pnlInner.BackColor = palette.Paper;
            lblTitle.ForeColor = palette.Ink;
            lblSub.ForeColor = palette.Quiet;
            lblSelectedBadge.BackColor = palette.Action;
            lblSelectedBadge.ForeColor = palette.OnAction;
            UpdateSelectionState();
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter)
            {
                PerformClick();
                if (keyData == Keys.Enter) FindForm()?.AcceptButton?.PerformClick();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); UpdateSelectionState(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); UpdateSelectionState(); }

        public event EventHandler? CardClicked;

        public ICaptureSource? Source => _source;

        public Panel pnlBorder = null!;
        public Panel pnlInner = null!;
        public PictureBox picThumbnail = null!;
        public Label lblSelectedBadge = null!;
        public PictureBox picIcon = null!;
        public Label lblTitle = null!;
        public Label lblSub = null!;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                UpdateSelectionState();
            }
        }

        public string Title
        {
            get => lblTitle.Text;
            set => lblTitle.Text = value;
        }

        public string Subtitle
        {
            get => lblSub.Text;
            set => lblSub.Text = value;
        }

        public Image? IconImage
        {
            get => picIcon.Image;
            set => picIcon.Image = value;
        }

        public void PerformClick() => CardClicked?.Invoke(this, EventArgs.Empty);

        public SourceCard()
        {
            InitializeCustomComponents();
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.ListItem;
            WireClickEvents(this);

            lblSelectedBadge.Parent = picThumbnail;
            lblSelectedBadge.Location = new Point(4, 4);

            ApplyPalette(Palette.Light);
        }

        public SourceCard(ICaptureSource source) : this()
        {
            SetSource(source);
            AccessibleName = lblTitle.Text;
        }

        private void InitializeCustomComponents()
        {
            this.Size = new Size(210, 160);
            this.Cursor = Cursors.Hand;
            this.Margin = new Padding(8);
            this.Font = new Font("Segoe UI", 9F);

            pnlBorder = new Panel
            {
                BackColor = SystemColors.ControlLight,
                Dock = DockStyle.Fill,
                Padding = new Padding(1)
            };
            this.Controls.Add(pnlBorder);

            pnlInner = new Panel
            {
                BackColor = SystemColors.Window,
                Dock = DockStyle.Fill
            };
            pnlBorder.Controls.Add(pnlInner);

            picThumbnail = new PictureBox
            {
                BackColor = Color.FromArgb(24, 24, 28),
                Location = new Point(4, 4),
                RightToLeft = RightToLeft.No,
                Size = new Size(200, 106),
                SizeMode = PictureBoxSizeMode.Zoom,
                TabStop = false
            };
            pnlInner.Controls.Add(picThumbnail);

            lblSelectedBadge = new Label
            {
                AutoSize = true,
                BackColor = SystemColors.Highlight,
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                ForeColor = SystemColors.HighlightText,
                Location = new Point(4, 4),
                Padding = new Padding(3, 1, 3, 1),
                Text = LocalizationService.Get(StringKeys.SourceCardSelectedBadge),
                Visible = false
            };
            pnlInner.Controls.Add(lblSelectedBadge);

            picIcon = new PictureBox
            {
                Location = new Point(6, 114),
                Size = new Size(20, 20),
                SizeMode = PictureBoxSizeMode.Zoom,
                TabStop = false
            };
            pnlInner.Controls.Add(picIcon);

            lblTitle = new Label
            {
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                ForeColor = SystemColors.ControlText,
                Location = new Point(30, 112),
                Size = new Size(168, 18),
                Text = "Source Title"
            };
            pnlInner.Controls.Add(lblTitle);

            lblSub = new Label
            {
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = SystemColors.GrayText,
                Location = new Point(6, 134),
                Size = new Size(192, 16),
                Text = "Process Name • Resolution"
            };
            pnlInner.Controls.Add(lblSub);
        }

        public void SetSource(ICaptureSource source)
        {
            _source = source;

            if (source is WindowCaptureSource winSrc)
            {
                lblTitle.Text = !string.IsNullOrWhiteSpace(winSrc.Title) ? winSrc.Title : winSrc.ProcessName;
                var bounds = winSrc.Bounds;
                string sizeStr = bounds.Width > 0 && bounds.Height > 0 ? $"{bounds.Width}x{bounds.Height}" : "";
                lblSub.Text = !string.IsNullOrWhiteSpace(sizeStr)
                    ? $"{winSrc.ProcessName} • {sizeStr}"
                    : winSrc.ProcessName;

                if (winSrc.Icon != null)
                {
                    picIcon.Image = winSrc.Icon.ToBitmap();
                }
                else
                {
                    picIcon.Image = CreateAppIconBitmap();
                }
            }
            else if (source is ScreenCaptureSource scrSrc)
            {
                int idx = scrSrc.ScreenIndex + 1;
                lblTitle.Text = scrSrc.IsPrimary
                    ? LocalizationService.Format(StringKeys.SourceCardDisplayTitlePrimary, idx)
                    : LocalizationService.Format(StringKeys.SourceCardDisplayTitle, idx);

                var bounds = scrSrc.Bounds;
                lblSub.Text = LocalizationService.Format(StringKeys.SourceCardPhysicalDisplay, bounds.Width, bounds.Height);
                picIcon.Image = CreateDisplayIconBitmap();
            }
            else
            {
                lblTitle.Text = source.DisplayName;
                lblSub.Text = LocalizationService.Get(StringKeys.SourceCardVideoSource);
                picIcon.Image = CreateDisplayIconBitmap();
            }
        }

        public void UpdateThumbnail(Bitmap? thumbnail)
        {
            var oldImage = picThumbnail.Image;
            picThumbnail.Image = thumbnail;
            oldImage?.Dispose();
        }

        private void UpdateSelectionState()
        {
            if (_isSelected)
            {
                pnlBorder.BackColor = _colors.Action;
                pnlBorder.Padding = new Padding(2);
                lblSelectedBadge.Visible = true;
            }
            else
            {
                pnlBorder.BackColor = Focused ? _colors.Action : _colors.Line;
                pnlBorder.Padding = new Padding(1);
                lblSelectedBadge.Visible = false;
            }
        }

        private void WireClickEvents(Control root)
        {
            root.Click += (s, e) => CardClicked?.Invoke(this, EventArgs.Empty);

            root.MouseEnter += (s, e) =>
            {
                if (!_isSelected)
                {
                    pnlBorder.BackColor = _colors.Action;
                }
            };

            root.MouseLeave += (s, e) =>
            {
                if (!_isSelected)
                {
                    pnlBorder.BackColor = Focused ? _colors.Action : _colors.Line;
                }
            };

            foreach (Control child in root.Controls)
            {
                WireClickEvents(child);
            }
        }

        private static Bitmap CreateDisplayIconBitmap()
        {
            var bmp = new Bitmap(20, 20);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                using var pen = new Pen(SystemColors.ControlDarkDark, 1.5f);
                // Monitor outline
                g.DrawRectangle(pen, 2, 2, 15, 11);
                // Stand
                g.DrawLine(pen, 10, 13, 10, 16);
                g.DrawLine(pen, 6, 16, 14, 16);
            }
            return bmp;
        }

        private static Bitmap CreateAppIconBitmap()
        {
            var bmp = new Bitmap(20, 20);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                using var pen = new Pen(SystemColors.ControlDarkDark, 1.5f);
                // Window outline
                g.DrawRectangle(pen, 2, 2, 15, 14);
                // Titlebar
                g.DrawLine(pen, 2, 6, 17, 6);
            }
            return bmp;
        }
    }
}
