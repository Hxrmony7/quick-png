using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QuickPNG
{
    public class MainForm : Form
    {
        // Sleek Obsidian + Cyan Palette
        private static readonly Color BgWindow = Color.FromArgb(16, 16, 20);
        private static readonly Color BgCard = Color.FromArgb(24, 24, 30);
        private static readonly Color BgInput = Color.FromArgb(16, 16, 21);
        private static readonly Color BorderSubtle = Color.FromArgb(44, 44, 56);
        private static readonly Color TextPrimary = Color.FromArgb(244, 244, 250);
        private static readonly Color TextMuted = Color.FromArgb(132, 134, 150);
        private static readonly Color AccentCyan = Color.FromArgb(14, 165, 233);
        private static readonly Color AccentCyanHover = Color.FromArgb(2, 132, 199);
        private static readonly Color SuccessGreen = Color.FromArgb(34, 197, 94);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int WM_HOTKEY = 0x0312;
        private const int WM_CLIPBOARDUPDATE = 0x031D;
        private const int HOTKEY_PASTE_ID = 0x5150;
        private const long DiscordMaxBytes = 7900 * 1024; // ~7.9 MB safe limit
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_V = 0x56;
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupAppName = "QuickPNG";

        private const int MaxRecent = 4;
        private const int Pad = 14;
        private const int ContentW = 332;

        private class SnipItem
        {
            public Bitmap Image;
            public Bitmap UndoImage;
            public string DefaultName;
        }

        private readonly List<SnipItem> _recentSnips = new List<SnipItem>();
        private readonly List<ThumbnailSlot> _thumbSlots = new List<ThumbnailSlot>();
        private int _activeSnipIndex = -1;

        private ExportFormat _format = ExportFormat.Png;
        private int _targetW;
        private int _targetH;
        private int _jpgQuality = 90;
        private string _saveFolder;
        private string _lastSavedPath = "";
        private bool _updatingInputs;
        private bool _allowVisible = true;
        private bool _hotkeyRegistered;
        private bool _clipboardListenerActive;
        private bool _ignoreNextClipboard;

        // Toggleable QoL features
        private bool _autoSaveClipboard;
        private bool _discordFit;
        private bool _batchDropConvert = true;

        // Controls
        private ImagePreviewBox _previewBox;
        private RoundedPanel _exportCard;
        private SegmentedBar _formatBar;
        private SegmentedBar _scaleBar;
        private TextBox _widthBox;
        private TextBox _heightBox;
        private Label _qualityTitle;
        private QualitySlider _qualitySlider;
        private Label _qualityPctLabel;
        private RoundedPanel _nameWrap;
        private TextBox _fileNameBox;
        private Label _extBadge;
        private SleekButton _folderBtn;

        private SleekButton _saveBtn;
        private SleekButton _saveAsBtn;
        private SleekButton _openFolderBtn;

        private SleekButton _pasteBtn;
        private SleekButton _rotateBtn;
        private SleekButton _copyBackBtn;
        private SleekButton _moreBtn;
        private SleekButton _pinBtn;

        private Panel _dropOverlay;
        private ToolTip _toolTip;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _optionsMenu;
        private ToolStripMenuItem _miCrop;
        private ToolStripMenuItem _miTrim;
        private ToolStripMenuItem _miFlipH;
        private ToolStripMenuItem _miFlipV;
        private ToolStripMenuItem _miUndo;
        private ToolStripMenuItem _miBase64;
        private ToolStripMenuItem _miCopyPath;
        private ToolStripMenuItem _miAutoSave;
        private ToolStripMenuItem _miDiscordFit;
        private ToolStripMenuItem _miBatchDrop;
        private ToolStripMenuItem _trayAutoSave;
        private ToolStripMenuItem _trayDiscordFit;
        private ToolStripMenuItem _startupMenuItem;
        private System.Windows.Forms.Timer _estimateTimer;
        private System.Windows.Forms.Timer _feedbackTimer;

        public MainForm(bool startInTray = false)
        {
            Text = "QuickPNG";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            AllowDrop = true;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(ContentW + Pad * 2, 444);
            KeyPreview = true;
            Icon = LoadAppIcon();

            _saveFolder = GetDefaultDownloadsFolder();
            LoadSettings();

            _toolTip = new ToolTip { InitialDelay = 280, ReshowDelay = 120, AutoPopDelay = 3000 };

            BuildUi();
            BuildTrayIcon();
            LayoutDynamicSections();
            UpdateControlsState();

            if (startInTray)
            {
                _allowVisible = false;
                ShowInTaskbar = false;
                CreateHandle();
            }
            else
            {
                TryLoadFromClipboard(true);
            }
        }

        private static string GetDefaultDownloadsFolder()
        {
            string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(dl)) return dl;
            return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ico != null) return ico;
            }
            catch { }
            return SystemIcons.Application;
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowVisible && value)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            EnableDarkTitleBar();
            if (!_hotkeyRegistered)
                _hotkeyRegistered = RegisterHotKey(Handle, HOTKEY_PASTE_ID, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_V);
            if (!_clipboardListenerActive)
                _clipboardListenerActive = AddClipboardFormatListener(Handle);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_clipboardListenerActive && IsHandleCreated)
            {
                RemoveClipboardFormatListener(Handle);
                _clipboardListenerActive = false;
            }
            if (_hotkeyRegistered && IsHandleCreated)
            {
                UnregisterHotKey(Handle, HOTKEY_PASTE_ID);
                _hotkeyRegistered = false;
            }
            base.OnHandleDestroyed(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                ShowInTaskbar = false;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SaveSettings();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            foreach (var snip in _recentSnips)
            {
                if (snip.Image != null) snip.Image.Dispose();
                if (snip.UndoImage != null) snip.UndoImage.Dispose();
            }
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_PASTE_ID)
            {
                RestoreFromTray();
                TryLoadFromClipboard(false);
                return;
            }
            if (m.Msg == WM_CLIPBOARDUPDATE)
            {
                if (_ignoreNextClipboard)
                {
                    _ignoreNextClipboard = false;
                }
                else if (_autoSaveClipboard)
                {
                    HandleAutoSaveClipboard();
                }
                return;
            }
            if (Program.ShowWindowMessage != 0 && m.Msg == (int)Program.ShowWindowMessage)
            {
                RestoreFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        private void EnableDarkTitleBar()
        {
            try
            {
                int useDark = 1;
                if (DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
            }
            catch { }
        }

        private void BuildTrayIcon()
        {
            var menu = new ContextMenuStrip();

            var openItem = new ToolStripMenuItem("Open QuickPNG") { Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            openItem.Click += (s, e) => RestoreFromTray();
            menu.Items.Add(openItem);

            var pasteItem = new ToolStripMenuItem("Quick Paste from Clipboard   Ctrl+Alt+V");
            pasteItem.Click += (s, e) => { RestoreFromTray(); TryLoadFromClipboard(false); };
            menu.Items.Add(pasteItem);

            var folderItem = new ToolStripMenuItem("Open Save Folder");
            folderItem.Click += (s, e) => OpenSaveFolder();
            menu.Items.Add(folderItem);

            menu.Items.Add(new ToolStripSeparator());

            _trayAutoSave = new ToolStripMenuItem("Auto-Save Clipboard Snips")
            {
                CheckOnClick = true,
                Checked = _autoSaveClipboard
            };
            _trayAutoSave.Click += (s, e) => SetAutoSaveClipboard(_trayAutoSave.Checked);
            menu.Items.Add(_trayAutoSave);

            _trayDiscordFit = new ToolStripMenuItem("Discord Fit (< 8 MB)")
            {
                CheckOnClick = true,
                Checked = _discordFit
            };
            _trayDiscordFit.Click += (s, e) => SetDiscordFit(_trayDiscordFit.Checked);
            menu.Items.Add(_trayDiscordFit);

            menu.Items.Add(new ToolStripSeparator());

            _startupMenuItem = new ToolStripMenuItem("Start with Windows (Tray)")
            {
                CheckOnClick = true,
                Checked = IsStartupEnabled()
            };
            _startupMenuItem.Click += (s, e) => SetStartupEnabled(_startupMenuItem.Checked);
            menu.Items.Add(_startupMenuItem);

            menu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (s, e) => Close();
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = Icon,
                Text = "QuickPNG (Ctrl+Alt+V to quick-paste)",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) RestoreFromTray();
            };
        }

        private void RestoreFromTray()
        {
            _allowVisible = true;
            ShowInTaskbar = true;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        private void BuildUi()
        {
            // 1. Hero Image Preview Box (with built-in dimensions/size pill + drag-out + crop!)
            _previewBox = new ImagePreviewBox
            {
                Location = new Point(Pad, 14),
                Size = new Size(ContentW, 182),
                PrepareDragOutFile = PrepareTempDragFile,
                CropCompleted = ApplyCropRect
            };
            BuildOptionsMenu();
            _previewBox.ContextMenuStrip = _optionsMenu;
            Controls.Add(_previewBox);

            // 2. Clean Export Card
            _exportCard = new RoundedPanel
            {
                Location = new Point(Pad, 208),
                Size = new Size(ContentW, 126),
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                CornerRadius = 12f
            };
            Controls.Add(_exportCard);

            int innerW = ContentW - 20; // 312px

            // Format Selector
            _formatBar = new SegmentedBar("PNG", "JPG", "BMP", "ICO")
            {
                Location = new Point(10, 10),
                Size = new Size(innerW, 28),
                SelectedIndex = (int)_format
            };
            _formatBar.SelectedIndexChanged += (s, e) =>
            {
                _format = (ExportFormat)_formatBar.SelectedIndex;
                LayoutDynamicSections();
                UpdateControlsState();
                ScheduleSizeEstimate();
                SaveSettings();
            };
            _exportCard.Controls.Add(_formatBar);

            // Scale Selector + W x H
            _scaleBar = new SegmentedBar("100%", "75%", "50%", "25%")
            {
                Location = new Point(10, 46),
                Size = new Size(182, 28),
                SelectedIndex = 0
            };
            _scaleBar.SelectedIndexChanged += (s, e) => ApplyScalePreset(_scaleBar.SelectedIndex);
            _exportCard.Controls.Add(_scaleBar);

            _widthBox = MakeSmallNumericBox(_exportCard, 198, 47, 54);
            _widthBox.TextChanged += OnWidthBoxChanged;
            _toolTip.SetToolTip(_widthBox, "Output width (px)");

            var xLbl = new Label
            {
                Text = "×",
                Location = new Point(252, 48),
                Size = new Size(16, 24),
                ForeColor = TextMuted,
                BackColor = BgCard,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5f)
            };
            _exportCard.Controls.Add(xLbl);

            _heightBox = MakeSmallNumericBox(_exportCard, 268, 47, 54);
            _heightBox.TextChanged += OnHeightBoxChanged;
            _toolTip.SetToolTip(_heightBox, "Output height (px)");

            // Dynamic JPG Quality Row (only visible when JPG is selected)
            _qualityTitle = new Label
            {
                Text = "Quality",
                Location = new Point(10, 84),
                Size = new Size(46, 20),
                ForeColor = TextMuted,
                BackColor = BgCard,
                Font = new Font("Segoe UI Semibold", 8.2f)
            };
            _exportCard.Controls.Add(_qualityTitle);

            _qualitySlider = new QualitySlider
            {
                Location = new Point(56, 83),
                Size = new Size(218, 20),
                Value = _jpgQuality
            };
            _qualitySlider.ValueChanged += (s, e) =>
            {
                _jpgQuality = _qualitySlider.Value;
                _qualityPctLabel.Text = _jpgQuality + "%";
                ScheduleSizeEstimate();
            };
            _exportCard.Controls.Add(_qualitySlider);

            _qualityPctLabel = new Label
            {
                Text = _jpgQuality + "%",
                Location = new Point(276, 84),
                Size = new Size(46, 20),
                ForeColor = TextPrimary,
                BackColor = BgCard,
                Font = new Font("Consolas", 8.5f),
                TextAlign = ContentAlignment.MiddleRight
            };
            _exportCard.Controls.Add(_qualityPctLabel);

            // Filename + Extension Badge + Folder Pill
            _nameWrap = new RoundedPanel
            {
                Location = new Point(10, 84),
                Size = new Size(198, 30),
                FillColor = BgInput,
                BorderColor = BorderSubtle,
                CornerRadius = 8f
            };
            _fileNameBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = BgInput,
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 9.2f),
                Location = new Point(9, 7),
                Width = 148,
                Text = "snip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")
            };
            _fileNameBox.Enter += (s, e) => { _nameWrap.BorderColor = AccentCyan; _nameWrap.Invalidate(); };
            _fileNameBox.Leave += (s, e) => { _nameWrap.BorderColor = BorderSubtle; _nameWrap.Invalidate(); };
            _fileNameBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    QuickSaveCurrent();
                }
            };
            _nameWrap.Controls.Add(_fileNameBox);

            _extBadge = new Label
            {
                Text = ".png",
                Location = new Point(158, 6),
                Size = new Size(34, 18),
                ForeColor = TextMuted,
                BackColor = BgInput,
                Font = new Font("Consolas", 8.5f),
                TextAlign = ContentAlignment.MiddleRight
            };
            _nameWrap.Controls.Add(_extBadge);
            _exportCard.Controls.Add(_nameWrap);

            _folderBtn = new SleekButton
            {
                Location = new Point(214, 84),
                Size = new Size(108, 30),
                CornerRadius = 8f,
                Glyph = ButtonGlyph.Folder,
                Text = GetShortFolderName(_saveFolder),
                Font = new Font("Segoe UI Semibold", 8.2f),
                NormalBackColor = Color.FromArgb(34, 34, 44),
                HoverBackColor = Color.FromArgb(46, 46, 58),
                BorderColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _folderBtn.Click += (s, e) => ChooseSaveFolder();
            _toolTip.SetToolTip(_folderBtn, "Change save folder (" + _saveFolder + ")");
            _exportCard.Controls.Add(_folderBtn);

            // 3. Primary Actions Row
            _saveBtn = new SleekButton
            {
                Size = new Size(200, 38),
                CornerRadius = 10f,
                Glyph = ButtonGlyph.Save,
                Text = "Save PNG",
                Font = new Font("Segoe UI Semibold", 9.6f),
                NormalBackColor = AccentCyan,
                HoverBackColor = AccentCyanHover,
                PressedBackColor = Color.FromArgb(3, 105, 161),
                BorderColor = AccentCyan,
                ForeColor = Color.White
            };
            _saveBtn.Click += (s, e) => QuickSaveCurrent();
            _toolTip.SetToolTip(_saveBtn, "Quick save to folder (Ctrl+S)");
            Controls.Add(_saveBtn);

            _saveAsBtn = new SleekButton
            {
                Size = new Size(82, 38),
                CornerRadius = 10f,
                Text = "Save As",
                Font = new Font("Segoe UI Semibold", 8.8f),
                NormalBackColor = BgCard,
                HoverBackColor = Color.FromArgb(38, 38, 48),
                BorderColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _saveAsBtn.Click += (s, e) => SaveAsCurrent();
            Controls.Add(_saveAsBtn);

            _openFolderBtn = new SleekButton
            {
                Size = new Size(38, 38),
                CornerRadius = 10f,
                Glyph = ButtonGlyph.Folder,
                NormalBackColor = BgCard,
                HoverBackColor = Color.FromArgb(38, 38, 48),
                BorderColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _openFolderBtn.Click += (s, e) => OpenSaveFolder();
            _toolTip.SetToolTip(_openFolderBtn, "Open save folder in Explorer");
            Controls.Add(_openFolderBtn);

            // 4. Minimal Footer: 4 Recent Snip Thumbnails + 5 Quick Tool Buttons
            for (int i = 0; i < MaxRecent; i++)
            {
                int idx = i;
                var slot = new ThumbnailSlot { Size = new Size(40, 30) };
                slot.Click += (s, e) =>
                {
                    if (idx < _recentSnips.Count) SelectSnip(idx);
                };
                _thumbSlots.Add(slot);
                Controls.Add(slot);
            }

            _pasteBtn = MakeToolIconBtn(ButtonGlyph.Paste, "Paste from clipboard (Ctrl+V / Ctrl+Alt+V)");
            _pasteBtn.Click += (s, e) => TryLoadFromClipboard(false);
            Controls.Add(_pasteBtn);

            _rotateBtn = MakeToolIconBtn(ButtonGlyph.Rotate, "Rotate 90° clockwise");
            _rotateBtn.Click += (s, e) => RotateCurrentImage();
            Controls.Add(_rotateBtn);

            _copyBackBtn = MakeToolIconBtn(ButtonGlyph.Copy, "Copy resized image to clipboard (Ctrl+Shift+C)");
            _copyBackBtn.Click += (s, e) => CopyOutputToClipboard();
            Controls.Add(_copyBackBtn);

            _moreBtn = MakeToolIconBtn(ButtonGlyph.More, "Tools & toggleable options (Crop, Trim, Auto-Save, Discord Fit...)");
            _moreBtn.Click += (s, e) =>
            {
                SyncMenuStates();
                _optionsMenu.Show(_moreBtn, new Point(0, _moreBtn.Height + 4));
            };
            Controls.Add(_moreBtn);

            _pinBtn = MakeToolIconBtn(ButtonGlyph.Pin, "Always on top: On");
            _pinBtn.Active = true;
            _pinBtn.Click += (s, e) =>
            {
                TopMost = !TopMost;
                _pinBtn.Active = TopMost;
                _toolTip.SetToolTip(_pinBtn, TopMost ? "Always on top: On" : "Always on top: Off");
            };
            Controls.Add(_pinBtn);

            // Drop Overlay
            _dropOverlay = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(238, 16, 16, 22),
                Visible = false
            };
            _dropOverlay.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                GraphicsHelper.SetHighQuality(g);
                var r = new RectangleF(14, 14, _dropOverlay.Width - 28, _dropOverlay.Height - 28);
                using (var path = GraphicsHelper.RoundedRect(r, 12f))
                using (var fill = new SolidBrush(Color.FromArgb(28, 14, 165, 233)))
                using (var pen = new Pen(AccentCyan, 2f) { DashStyle = DashStyle.Dash })
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }
                using (var f = new Font("Segoe UI Semibold", 11f))
                    GraphicsHelper.DrawCenteredText(g, "Drop image into QuickPNG", f, r, TextPrimary);
            };
            Controls.Add(_dropOverlay);
            _dropOverlay.BringToFront();

            // Timers
            _estimateTimer = new System.Windows.Forms.Timer { Interval = 160 };
            _estimateTimer.Tick += (s, e) => { _estimateTimer.Stop(); UpdateSizeEstimateNow(); };

            _feedbackTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            _feedbackTimer.Tick += (s, e) =>
            {
                _feedbackTimer.Stop();
                ResetSaveButtonAppearance();
            };
        }

        private void LayoutDynamicSections()
        {
            bool isJpg = (_format == ExportFormat.Jpg);
            _qualityTitle.Visible = isJpg;
            _qualitySlider.Visible = isJpg;
            _qualityPctLabel.Visible = isJpg;

            int fileRowY = isJpg ? 114 : 84;
            _nameWrap.Top = fileRowY;
            _folderBtn.Top = fileRowY;

            _exportCard.Height = fileRowY + 40;

            int actY = _exportCard.Bottom + 12;
            _saveBtn.Location = new Point(Pad, actY);
            _saveAsBtn.Location = new Point(Pad + 206, actY);
            _openFolderBtn.Location = new Point(Pad + 294, actY);

            int footY = actY + 38 + 14;
            for (int i = 0; i < _thumbSlots.Count; i++)
            {
                _thumbSlots[i].Location = new Point(Pad + i * 45, footY);
            }

            int rightX = Pad + ContentW;
            _pinBtn.Location = new Point(rightX - 28, footY + 1);
            _moreBtn.Location = new Point(rightX - 60, footY + 1);
            _copyBackBtn.Location = new Point(rightX - 92, footY + 1);
            _rotateBtn.Location = new Point(rightX - 124, footY + 1);
            _pasteBtn.Location = new Point(rightX - 156, footY + 1);

            ClientSize = new Size(ContentW + Pad * 2, footY + 30 + 14);
        }

        private void BuildOptionsMenu()
        {
            _optionsMenu = new ContextMenuStrip();
            _optionsMenu.Opening += (s, e) => SyncMenuStates();

            _miCrop = new ToolStripMenuItem("Crop Image   (C)");
            _miCrop.Click += (s, e) => { if (ActiveImage != null) _previewBox.CropMode = !_previewBox.CropMode; };
            _optionsMenu.Items.Add(_miCrop);

            _miTrim = new ToolStripMenuItem("Auto-Trim Borders");
            _miTrim.Click += (s, e) => AutoTrimCurrent();
            _optionsMenu.Items.Add(_miTrim);

            _miFlipH = new ToolStripMenuItem("Flip Horizontal");
            _miFlipH.Click += (s, e) => FlipCurrent(true);
            _optionsMenu.Items.Add(_miFlipH);

            _miFlipV = new ToolStripMenuItem("Flip Vertical");
            _miFlipV.Click += (s, e) => FlipCurrent(false);
            _optionsMenu.Items.Add(_miFlipV);

            _miUndo = new ToolStripMenuItem("Undo Last Edit   (Ctrl+Z)");
            _miUndo.Click += (s, e) => UndoLastEdit();
            _optionsMenu.Items.Add(_miUndo);

            _optionsMenu.Items.Add(new ToolStripSeparator());

            _miBase64 = new ToolStripMenuItem("Copy as Base64 Data URI");
            _miBase64.Click += (s, e) => CopyAsBase64();
            _optionsMenu.Items.Add(_miBase64);

            _miCopyPath = new ToolStripMenuItem("Copy Last Saved File Path");
            _miCopyPath.Click += (s, e) => CopyLastSavedPath();
            _optionsMenu.Items.Add(_miCopyPath);

            _optionsMenu.Items.Add(new ToolStripSeparator());

            _miAutoSave = new ToolStripMenuItem("Auto-Save Clipboard Snips")
            {
                CheckOnClick = true,
                Checked = _autoSaveClipboard
            };
            _miAutoSave.Click += (s, e) => SetAutoSaveClipboard(_miAutoSave.Checked);
            _optionsMenu.Items.Add(_miAutoSave);

            _miDiscordFit = new ToolStripMenuItem("Discord Fit (< 8 MB)")
            {
                CheckOnClick = true,
                Checked = _discordFit
            };
            _miDiscordFit.Click += (s, e) => SetDiscordFit(_miDiscordFit.Checked);
            _optionsMenu.Items.Add(_miDiscordFit);

            _miBatchDrop = new ToolStripMenuItem("Batch Convert Multi-File Drop")
            {
                CheckOnClick = true,
                Checked = _batchDropConvert
            };
            _miBatchDrop.Click += (s, e) => { _batchDropConvert = _miBatchDrop.Checked; SaveSettings(); };
            _optionsMenu.Items.Add(_miBatchDrop);
        }

        private void SyncMenuStates()
        {
            bool hasImg = ActiveImage != null;
            bool hasUndo = hasImg && _recentSnips[_activeSnipIndex].UndoImage != null;
            if (_miCrop != null)
            {
                _miCrop.Enabled = hasImg;
                _miCrop.Checked = _previewBox.CropMode;
            }
            if (_miTrim != null) _miTrim.Enabled = hasImg;
            if (_miFlipH != null) _miFlipH.Enabled = hasImg;
            if (_miFlipV != null) _miFlipV.Enabled = hasImg;
            if (_miUndo != null) _miUndo.Enabled = hasUndo;
            if (_miBase64 != null) _miBase64.Enabled = hasImg;
            if (_miCopyPath != null) _miCopyPath.Enabled = !string.IsNullOrEmpty(_lastSavedPath) && File.Exists(_lastSavedPath);
            if (_miAutoSave != null) _miAutoSave.Checked = _autoSaveClipboard;
            if (_miDiscordFit != null) _miDiscordFit.Checked = _discordFit;
            if (_miBatchDrop != null) _miBatchDrop.Checked = _batchDropConvert;
            if (_trayAutoSave != null) _trayAutoSave.Checked = _autoSaveClipboard;
            if (_trayDiscordFit != null) _trayDiscordFit.Checked = _discordFit;
        }

        private void SetAutoSaveClipboard(bool enable)
        {
            _autoSaveClipboard = enable;
            SyncMenuStates();
            SaveSettings();
            if (Visible)
                FlashButtonFeedback(enable ? "Auto-Save: On" : "Auto-Save: Off", enable ? SuccessGreen : BgCard, ButtonGlyph.Check);
        }

        private void SetDiscordFit(bool enable)
        {
            _discordFit = enable;
            SyncMenuStates();
            SaveSettings();
            ScheduleSizeEstimate();
        }

        private SleekButton MakeToolIconBtn(ButtonGlyph glyph, string tip)
        {
            var btn = new SleekButton
            {
                Size = new Size(28, 28),
                CornerRadius = 7f,
                Glyph = glyph,
                NormalBackColor = BgCard,
                HoverBackColor = Color.FromArgb(40, 40, 50),
                BorderColor = BorderSubtle,
                ForeColor = TextMuted
            };
            _toolTip.SetToolTip(btn, tip);
            return btn;
        }

        private TextBox MakeSmallNumericBox(Control parent, int x, int y, int width)
        {
            var wrap = new RoundedPanel
            {
                Location = new Point(x, y),
                Size = new Size(width, 26),
                FillColor = BgInput,
                BorderColor = BorderSubtle,
                CornerRadius = 7f
            };
            var tb = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = BgInput,
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 8.8f),
                TextAlign = HorizontalAlignment.Center,
                Location = new Point(4, 5),
                Width = width - 8,
                MaxLength = 5
            };
            tb.Enter += (s, e) => { wrap.BorderColor = AccentCyan; wrap.Invalidate(); };
            tb.Leave += (s, e) => { wrap.BorderColor = BorderSubtle; wrap.Invalidate(); };
            wrap.Controls.Add(tb);
            parent.Controls.Add(wrap);
            return tb;
        }

        private Bitmap ActiveImage
        {
            get { return (_activeSnipIndex >= 0 && _activeSnipIndex < _recentSnips.Count) ? _recentSnips[_activeSnipIndex].Image : null; }
        }

        #region Image Loading & Recent Snips

        private void TryLoadFromClipboard(bool silentIfEmpty)
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    using (Image raw = Clipboard.GetImage())
                    {
                        if (raw != null)
                        {
                            AddNewSnip(new Bitmap(raw), "snip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                            return;
                        }
                    }
                }
                if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    foreach (string f in files)
                    {
                        if (ImageProcessor.IsSupportedImageFile(f))
                        {
                            LoadImageFile(f);
                            return;
                        }
                    }
                }
                if (!silentIfEmpty)
                {
                    FlashButtonFeedback("No image on clipboard", Color.FromArgb(220, 68, 68), ButtonGlyph.None);
                }
            }
            catch { }
        }

        private void LoadImageFile(string path)
        {
            try
            {
                Bitmap bmp = ImageProcessor.LoadBitmapUnlocked(path);
                string baseName = Path.GetFileNameWithoutExtension(path);
                AddNewSnip(bmp, baseName);
            }
            catch
            {
                FlashButtonFeedback("Couldn't open file", Color.FromArgb(220, 68, 68), ButtonGlyph.None);
            }
        }

        private void AddNewSnip(Bitmap bmp, string defaultName)
        {
            _recentSnips.Insert(0, new SnipItem { Image = bmp, DefaultName = defaultName });
            while (_recentSnips.Count > MaxRecent)
            {
                var last = _recentSnips[_recentSnips.Count - 1];
                if (last.Image != null) last.Image.Dispose();
                _recentSnips.RemoveAt(_recentSnips.Count - 1);
            }
            SelectSnip(0);
        }

        private void SelectSnip(int index)
        {
            if (index < 0 || index >= _recentSnips.Count) return;
            _activeSnipIndex = index;
            SnipItem item = _recentSnips[index];

            _previewBox.PreviewImage = item.Image;
            _targetW = item.Image.Width;
            _targetH = item.Image.Height;

            _updatingInputs = true;
            _scaleBar.SetSelectedIndexSilent(0);
            _widthBox.Text = _targetW.ToString();
            _heightBox.Text = _targetH.ToString();
            _fileNameBox.Text = item.DefaultName;
            _updatingInputs = false;

            RefreshThumbnailStrip();
            UpdateControlsState();
            ScheduleSizeEstimate();
        }

        private void RefreshThumbnailStrip()
        {
            for (int i = 0; i < _thumbSlots.Count; i++)
            {
                if (i < _recentSnips.Count)
                {
                    _thumbSlots[i].Thumbnail = _recentSnips[i].Image;
                    _thumbSlots[i].Selected = (i == _activeSnipIndex);
                    _toolTip.SetToolTip(_thumbSlots[i], _recentSnips[i].DefaultName);
                }
                else
                {
                    _thumbSlots[i].Thumbnail = null;
                    _thumbSlots[i].Selected = false;
                    _toolTip.SetToolTip(_thumbSlots[i], "");
                }
            }
        }

        private void ApplyEditWithUndo(Bitmap edited, string feedback)
        {
            if (edited == null || _activeSnipIndex < 0 || _activeSnipIndex >= _recentSnips.Count) return;
            var item = _recentSnips[_activeSnipIndex];
            if (item.UndoImage != null) item.UndoImage.Dispose();
            item.UndoImage = item.Image;
            item.Image = edited;
            SelectSnip(_activeSnipIndex);
            if (!string.IsNullOrEmpty(feedback))
                FlashButtonFeedback(feedback, AccentCyan, ButtonGlyph.Check);
        }

        private void RotateCurrentImage()
        {
            if (ActiveImage == null) return;
            ApplyEditWithUndo(ImageProcessor.Rotate90Clockwise(ActiveImage), null);
        }

        private void ApplyCropRect(Rectangle imgRect)
        {
            if (ActiveImage == null) return;
            ApplyEditWithUndo(ImageProcessor.CropImage(ActiveImage, imgRect), "Cropped!");
        }

        private void AutoTrimCurrent()
        {
            if (ActiveImage == null) return;
            Bitmap trimmed = ImageProcessor.AutoTrimBorders(ActiveImage);
            if (trimmed == null) return;
            if (trimmed.Width == ActiveImage.Width && trimmed.Height == ActiveImage.Height)
            {
                trimmed.Dispose();
                FlashButtonFeedback("No border to trim", BgCard, ButtonGlyph.None);
                return;
            }
            ApplyEditWithUndo(trimmed, "Trimmed borders!");
        }

        private void FlipCurrent(bool horizontal)
        {
            if (ActiveImage == null) return;
            ApplyEditWithUndo(ImageProcessor.FlipImage(ActiveImage, horizontal), null);
        }

        private void UndoLastEdit()
        {
            if (_activeSnipIndex < 0 || _activeSnipIndex >= _recentSnips.Count) return;
            var item = _recentSnips[_activeSnipIndex];
            if (item.UndoImage == null) return;
            Bitmap prev = item.UndoImage;
            item.UndoImage = null;
            if (item.Image != null) item.Image.Dispose();
            item.Image = prev;
            SelectSnip(_activeSnipIndex);
            FlashButtonFeedback("Undone", BgCard, ButtonGlyph.Check);
        }

        private void CopyOutputToClipboard()
        {
            if (ActiveImage == null) return;
            try
            {
                _ignoreNextClipboard = true;
                using (Bitmap output = ImageProcessor.RenderOutputBitmap(ActiveImage, _targetW, _targetH))
                {
                    Clipboard.SetImage(output);
                }
                FlashButtonFeedback("Copied to clipboard", SuccessGreen, ButtonGlyph.Check);
            }
            catch { _ignoreNextClipboard = false; }
        }

        private void CopyAsBase64()
        {
            if (ActiveImage == null) return;
            try
            {
                string uri = ImageProcessor.ToBase64DataUri(ActiveImage, _targetW, _targetH, _format, _jpgQuality);
                Clipboard.SetText(uri);
                FlashButtonFeedback("Copied Base64 URI", SuccessGreen, ButtonGlyph.Check);
            }
            catch { }
        }

        private void CopyLastSavedPath()
        {
            if (string.IsNullOrEmpty(_lastSavedPath)) return;
            try
            {
                Clipboard.SetText(_lastSavedPath);
                FlashButtonFeedback("Copied file path", SuccessGreen, ButtonGlyph.Check);
            }
            catch { }
        }

        private void HandleAutoSaveClipboard()
        {
            try
            {
                if (!Clipboard.ContainsImage()) return;
                using (Image raw = Clipboard.GetImage())
                {
                    if (raw == null) return;
                    var bmp = new Bitmap(raw);
                    string name = "snip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    AddNewSnip(bmp, name);

                    long limit = _discordFit ? DiscordMaxBytes : 0;
                    string saved = ImageProcessor.SaveToFolder(
                        ActiveImage, _targetW, _targetH, _format, _jpgQuality, _saveFolder, name, limit);
                    _lastSavedPath = saved;

                    if (Visible)
                    {
                        FlashButtonFeedback("Auto-saved!", SuccessGreen, ButtonGlyph.Check);
                    }
                    else if (_trayIcon != null)
                    {
                        _trayIcon.ShowBalloonTip(1500, "QuickPNG", "Auto-saved " + Path.GetFileName(saved), ToolTipIcon.None);
                    }
                }
            }
            catch { }
        }

        #endregion

        #region Resize, Format & Export

        private void ApplyScalePreset(int index)
        {
            if (ActiveImage == null || _updatingInputs) return;
            double[] scales = { 1.0, 0.75, 0.5, 0.25 };
            if (index < 0 || index >= scales.Length) return;

            _targetW = Math.Max(1, (int)Math.Round(ActiveImage.Width * scales[index]));
            _targetH = Math.Max(1, (int)Math.Round(ActiveImage.Height * scales[index]));

            _updatingInputs = true;
            _widthBox.Text = _targetW.ToString();
            _heightBox.Text = _targetH.ToString();
            _updatingInputs = false;

            ScheduleSizeEstimate();
        }

        private void OnWidthBoxChanged(object sender, EventArgs e)
        {
            if (_updatingInputs || ActiveImage == null) return;
            int w;
            if (int.TryParse(_widthBox.Text, out w) && w > 0 && w <= 16384)
            {
                _targetW = w;
                _targetH = Math.Max(1, (int)Math.Round((double)w * ActiveImage.Height / ActiveImage.Width));
                _updatingInputs = true;
                _heightBox.Text = _targetH.ToString();
                _scaleBar.SetSelectedIndexSilent(-1);
                _updatingInputs = false;
                ScheduleSizeEstimate();
            }
        }

        private void OnHeightBoxChanged(object sender, EventArgs e)
        {
            if (_updatingInputs || ActiveImage == null) return;
            int h;
            if (int.TryParse(_heightBox.Text, out h) && h > 0 && h <= 16384)
            {
                _targetH = h;
                _targetW = Math.Max(1, (int)Math.Round((double)h * ActiveImage.Width / ActiveImage.Height));
                _updatingInputs = true;
                _widthBox.Text = _targetW.ToString();
                _scaleBar.SetSelectedIndexSilent(-1);
                _updatingInputs = false;
                ScheduleSizeEstimate();
            }
        }

        private void UpdateControlsState()
        {
            bool hasImg = ActiveImage != null;
            _rotateBtn.Enabled = hasImg;
            _copyBackBtn.Enabled = hasImg;
            _saveBtn.Enabled = hasImg;
            _saveAsBtn.Enabled = hasImg;
            _extBadge.Text = ImageProcessor.GetExtension(_format);

            ResetSaveButtonAppearance();
            if (!hasImg) _previewBox.InfoPill = "";
        }

        private void ResetSaveButtonAppearance()
        {
            _saveBtn.Glyph = ButtonGlyph.Save;
            _saveBtn.Text = "Save " + _format.ToString().ToUpperInvariant();
            _saveBtn.NormalBackColor = AccentCyan;
            _saveBtn.BorderColor = AccentCyan;
            _saveBtn.Invalidate();
        }

        private void FlashButtonFeedback(string message, Color color, ButtonGlyph glyph)
        {
            _saveBtn.Glyph = glyph;
            _saveBtn.Text = message;
            _saveBtn.NormalBackColor = color;
            _saveBtn.BorderColor = color;
            _saveBtn.Invalidate();
            _feedbackTimer.Stop();
            _feedbackTimer.Start();
        }

        private void ScheduleSizeEstimate()
        {
            if (ActiveImage == null) return;
            _previewBox.InfoPill = string.Format("{0} × {1}", _targetW, _targetH);
            _estimateTimer.Stop();
            _estimateTimer.Start();
        }

        private void UpdateSizeEstimateNow()
        {
            if (ActiveImage == null) return;
            try
            {
                long limit = _discordFit ? DiscordMaxBytes : 0;
                byte[] bytes = limit > 0
                    ? ImageProcessor.EncodeWithLimit(ActiveImage, _targetW, _targetH, _format, _jpgQuality, limit)
                    : ImageProcessor.EncodeToBytes(ActiveImage, _targetW, _targetH, _format, _jpgQuality);
                string tag = _discordFit ? "  ·  <8MB" : "";
                _previewBox.InfoPill = string.Format("{0} × {1}  ·  {2}{3}", _targetW, _targetH, ImageProcessor.FormatFileSize(bytes.Length), tag);
            }
            catch
            {
                _previewBox.InfoPill = string.Format("{0} × {1}", _targetW, _targetH);
            }
        }

        private string PrepareTempDragFile()
        {
            if (ActiveImage == null) return null;
            try
            {
                long limit = _discordFit ? DiscordMaxBytes : 0;
                return ImageProcessor.WriteDragTempFile(ActiveImage, _targetW, _targetH, _format, _jpgQuality, _fileNameBox.Text, limit);
            }
            catch { return null; }
        }

        private void QuickSaveCurrent()
        {
            if (ActiveImage == null) return;
            try
            {
                long limit = _discordFit ? DiscordMaxBytes : 0;
                string saved = ImageProcessor.SaveToFolder(
                    ActiveImage, _targetW, _targetH, _format, _jpgQuality, _saveFolder, _fileNameBox.Text, limit);
                _lastSavedPath = saved;
                FlashButtonFeedback("Saved to " + GetShortFolderName(_saveFolder), SuccessGreen, ButtonGlyph.Check);
            }
            catch
            {
                FlashButtonFeedback("Save failed", Color.FromArgb(220, 68, 68), ButtonGlyph.None);
            }
        }

        private void SaveAsCurrent()
        {
            if (ActiveImage == null) return;
            using (var dlg = new SaveFileDialog())
            {
                string ext = ImageProcessor.GetExtension(_format);
                dlg.InitialDirectory = Directory.Exists(_saveFolder) ? _saveFolder : GetDefaultDownloadsFolder();
                dlg.FileName = ImageProcessor.SanitizeFileName(_fileNameBox.Text) + ext;
                dlg.Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg)|*.jpg|Bitmap (*.bmp)|*.bmp|Windows Icon (*.ico)|*.ico";
                dlg.FilterIndex = (int)_format + 1;

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        ExportFormat chosen = (ExportFormat)Math.Max(0, Math.Min(3, dlg.FilterIndex - 1));
                        byte[] data = ImageProcessor.EncodeToBytes(ActiveImage, _targetW, _targetH, chosen, _jpgQuality);
                        File.WriteAllBytes(dlg.FileName, data);
                        _lastSavedPath = dlg.FileName;
                        FlashButtonFeedback("Saved!", SuccessGreen, ButtonGlyph.Check);
                    }
                    catch
                    {
                        FlashButtonFeedback("Save failed", Color.FromArgb(220, 68, 68), ButtonGlyph.None);
                    }
                }
            }
        }

        private void ChooseSaveFolder()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Choose default save folder for QuickPNG";
                dlg.SelectedPath = Directory.Exists(_saveFolder) ? _saveFolder : GetDefaultDownloadsFolder();
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    _saveFolder = dlg.SelectedPath;
                    _folderBtn.Text = GetShortFolderName(_saveFolder);
                    _folderBtn.Invalidate();
                    _toolTip.SetToolTip(_folderBtn, "Change save folder (" + _saveFolder + ")");
                    SaveSettings();
                }
            }
        }

        private void OpenSaveFolder()
        {
            try
            {
                if (!string.IsNullOrEmpty(_lastSavedPath) && File.Exists(_lastSavedPath))
                    Process.Start("explorer.exe", "/select,\"" + _lastSavedPath + "\"");
                else if (Directory.Exists(_saveFolder))
                    Process.Start("explorer.exe", "\"" + _saveFolder + "\"");
            }
            catch { }
        }

        private static string GetShortFolderName(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "Folder";
            string name = Path.GetFileName(path.TrimEnd('\\', '/'));
            return string.IsNullOrWhiteSpace(name) ? path : name;
        }

        #endregion

        #region Drag-Drop & Keyboard Shortcuts

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            if (GetDroppedImageFile(e.Data) != null)
            {
                e.Effect = DragDropEffects.Copy;
                _dropOverlay.Visible = true;
                _dropOverlay.BringToFront();
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            _dropOverlay.Visible = false;
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            _dropOverlay.Visible = false;
            List<string> files = GetDroppedImageFiles(e.Data);
            if (files.Count == 0) return;

            if (files.Count > 1 && _batchDropConvert)
            {
                BatchConvertFiles(files);
            }
            else
            {
                LoadImageFile(files[0]);
            }
        }

        private void BatchConvertFiles(List<string> files)
        {
            int converted = 0;
            long limit = _discordFit ? DiscordMaxBytes : 0;
            double[] scales = { 1.0, 0.75, 0.5, 0.25 };
            double scale = (_scaleBar.SelectedIndex >= 0 && _scaleBar.SelectedIndex < scales.Length)
                ? scales[_scaleBar.SelectedIndex] : 1.0;

            foreach (string f in files)
            {
                try
                {
                    using (Bitmap bmp = ImageProcessor.LoadBitmapUnlocked(f))
                    {
                        int w = Math.Max(1, (int)Math.Round(bmp.Width * scale));
                        int h = Math.Max(1, (int)Math.Round(bmp.Height * scale));
                        string baseName = Path.GetFileNameWithoutExtension(f);
                        _lastSavedPath = ImageProcessor.SaveToFolder(bmp, w, h, _format, _jpgQuality, _saveFolder, baseName, limit);
                        converted++;
                    }
                }
                catch { }
            }

            if (converted > 0)
            {
                LoadImageFile(files[files.Count - 1]);
                FlashButtonFeedback(string.Format("Converted {0} files!", converted), SuccessGreen, ButtonGlyph.Check);
            }
        }

        private static string GetDroppedImageFile(IDataObject data)
        {
            var list = GetDroppedImageFiles(data);
            return list.Count > 0 ? list[0] : null;
        }

        private static List<string> GetDroppedImageFiles(IDataObject data)
        {
            var result = new List<string>();
            if (data == null || !data.GetDataPresent(DataFormats.FileDrop)) return result;
            string[] files = data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return result;
            foreach (string f in files)
            {
                if (ImageProcessor.IsSupportedImageFile(f)) result.Add(f);
            }
            return result;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.KeyCode == Keys.Escape && _previewBox.CropMode)
            {
                _previewBox.CropMode = false;
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                QuickSaveCurrent();
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.C)
            {
                e.SuppressKeyPress = true;
                CopyOutputToClipboard();
                return;
            }

            bool typing = _fileNameBox.Focused || _widthBox.Focused || _heightBox.Focused;
            if (e.Control && e.KeyCode == Keys.Z && !typing)
            {
                e.SuppressKeyPress = true;
                UndoLastEdit();
                return;
            }

            if (e.Control && e.KeyCode == Keys.V)
            {
                if (!typing || Clipboard.ContainsImage())
                {
                    e.SuppressKeyPress = true;
                    TryLoadFromClipboard(false);
                }
                return;
            }

            if (!typing && !e.Control && !e.Alt && e.KeyCode == Keys.C && ActiveImage != null)
            {
                _previewBox.CropMode = !_previewBox.CropMode;
                e.SuppressKeyPress = true;
                return;
            }

            if (!typing && !e.Control && !e.Alt && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D4)
            {
                _formatBar.SelectedIndex = e.KeyCode - Keys.D1;
                e.SuppressKeyPress = true;
            }
        }

        #endregion

        #region Settings & Startup

        private static string GetSettingsPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "QuickPNG", "settings.ini");
        }

        private void LoadSettings()
        {
            try
            {
                string path = GetSettingsPath();
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "SaveFolder" && Directory.Exists(v)) _saveFolder = v;
                    else if (k == "Format")
                    {
                        int fi;
                        if (int.TryParse(v, out fi) && fi >= 0 && fi <= 3) _format = (ExportFormat)fi;
                    }
                    else if (k == "JpgQuality")
                    {
                        int q;
                        if (int.TryParse(v, out q)) _jpgQuality = Math.Max(10, Math.Min(100, q));
                    }
                    else if (k == "AutoSaveClipboard") bool.TryParse(v, out _autoSaveClipboard);
                    else if (k == "DiscordFit") bool.TryParse(v, out _discordFit);
                    else if (k == "BatchDropConvert") bool.TryParse(v, out _batchDropConvert);
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                string path = GetSettingsPath();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllLines(path, new[]
                {
                    "SaveFolder=" + _saveFolder,
                    "Format=" + (int)_format,
                    "JpgQuality=" + _jpgQuality,
                    "AutoSaveClipboard=" + _autoSaveClipboard,
                    "DiscordFit=" + _discordFit,
                    "BatchDropConvert=" + _batchDropConvert
                });
            }
            catch { }
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(StartupAppName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch { return false; }
        }

        private static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key == null) return;
                    if (enable) key.SetValue(StartupAppName, "\"" + Application.ExecutablePath + "\" --tray");
                    else key.DeleteValue(StartupAppName, false);
                }
            }
            catch { }
        }

        #endregion
    }
}
