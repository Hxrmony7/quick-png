using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickPNG
{
    internal static class GraphicsHelper
    {
        public static void SetHighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            if (radius <= 0f)
            {
                path.AddRectangle(bounds);
                return path;
            }
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Bitmap CreateCheckerBitmap(int cellSize)
        {
            var bmp = new Bitmap(cellSize * 2, cellSize * 2);
            using (var g = Graphics.FromImage(bmp))
            using (var light = new SolidBrush(Color.FromArgb(36, 36, 44)))
            using (var dark = new SolidBrush(Color.FromArgb(24, 24, 30)))
            {
                g.FillRectangle(dark, 0, 0, cellSize * 2, cellSize * 2);
                g.FillRectangle(light, 0, 0, cellSize, cellSize);
                g.FillRectangle(light, cellSize, cellSize, cellSize, cellSize);
            }
            return bmp;
        }

        public static void DrawCenteredText(Graphics g, string text, Font font, RectangleF rect, Color color)
        {
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                g.DrawString(text, font, brush, rect, sf);
            }
        }
    }

    public class RoundedPanel : Panel
    {
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public float CornerRadius { get; set; }

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            FillColor = Color.FromArgb(26, 26, 32);
            BorderColor = Color.FromArgb(46, 46, 56);
            CornerRadius = 10f;
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GraphicsHelper.SetHighQuality(g);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = GraphicsHelper.RoundedRect(rect, CornerRadius))
            using (var fill = new SolidBrush(FillColor))
            using (var border = new Pen(BorderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
        }
    }

    public class SegmentedBar : Control
    {
        private readonly string[] _items;
        private int _selectedIndex;
        private int _hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value >= -1 && value < _items.Length && _selectedIndex != value)
                {
                    _selectedIndex = value;
                    Invalidate();
                    var h = SelectedIndexChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public void SetSelectedIndexSilent(int idx)
        {
            if (idx >= -1 && idx < _items.Length)
            {
                _selectedIndex = idx;
                Invalidate();
            }
        }

        public SegmentedBar(params string[] items)
        {
            _items = items;
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 8.25f);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTest(e.X);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                int idx = HitTest(e.X);
                if (idx >= 0) SelectedIndex = idx;
            }
        }

        private int HitTest(int x)
        {
            if (_items.Length == 0 || Width <= 0) return -1;
            int idx = (int)((double)x / Width * _items.Length);
            return Math.Max(0, Math.Min(_items.Length - 1, idx));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GraphicsHelper.SetHighQuality(g);

            var trackRect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var trackPath = GraphicsHelper.RoundedRect(trackRect, 7f))
            using (var trackBg = new SolidBrush(Color.FromArgb(16, 16, 20)))
            {
                g.FillPath(trackBg, trackPath);
            }

            float segW = (Width - 4f) / _items.Length;
            for (int i = 0; i < _items.Length; i++)
            {
                var segRect = new RectangleF(2f + i * segW, 2f, segW, Height - 4f);
                bool active = (i == _selectedIndex);
                bool hover = (i == _hoverIndex && !active);

                if (active)
                {
                    using (var pill = GraphicsHelper.RoundedRect(segRect, 5.5f))
                    using (var fill = new SolidBrush(Color.FromArgb(46, 46, 58)))
                    using (var border = new Pen(Color.FromArgb(72, 72, 88), 1f))
                    {
                        g.FillPath(fill, pill);
                        g.DrawPath(border, pill);
                    }
                }
                else if (hover)
                {
                    using (var pill = GraphicsHelper.RoundedRect(segRect, 5.5f))
                    using (var fill = new SolidBrush(Color.FromArgb(28, 28, 36)))
                    {
                        g.FillPath(fill, pill);
                    }
                }

                Color fg = active
                    ? Color.FromArgb(246, 246, 250)
                    : (hover ? Color.FromArgb(204, 204, 214) : Color.FromArgb(128, 128, 144));
                GraphicsHelper.DrawCenteredText(g, _items[i], Font, segRect, fg);
            }
        }
    }

    public class QualitySlider : Control
    {
        private int _value = 90;
        private bool _dragging;

        public event EventHandler ValueChanged;

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(10, Math.Min(100, value));
                if (_value != v)
                {
                    _value = v;
                    Invalidate();
                }
            }
        }

        public QualitySlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GraphicsHelper.SetHighQuality(g);

            int pad = 7;
            int barH = 8;
            int barY = (Height - barH) / 2;
            float barW = Math.Max(1f, Width - pad * 2f);
            var barRect = new RectangleF(pad, barY, barW, barH);

            double ratio = (_value - 10.0) / 90.0;
            float fillW = (float)(barW * ratio);

            using (var trackPath = GraphicsHelper.RoundedRect(barRect, barH / 2f))
            using (var trackBg = new SolidBrush(Color.FromArgb(16, 16, 20)))
            {
                g.FillPath(trackBg, trackPath);
            }

            if (fillW > 2f)
            {
                var fillRect = new RectangleF(pad, barY, fillW, barH);
                using (var fillPath = GraphicsHelper.RoundedRect(fillRect, barH / 2f))
                using (var fillBrush = new SolidBrush(Enabled ? Color.FromArgb(56, 189, 248) : Color.FromArgb(62, 62, 74)))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }

            float tx = pad + fillW;
            float ty = Height / 2f;
            using (var fill = new SolidBrush(Enabled ? Color.White : Color.FromArgb(110, 110, 124)))
            using (var shadow = new Pen(Color.FromArgb(150, 0, 0, 0), 1.8f))
            {
                g.FillEllipse(fill, tx - 5.5f, ty - 5.5f, 11f, 11f);
                g.DrawEllipse(shadow, tx - 6f, ty - 6f, 12f, 12f);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _dragging = true;
                UpdateFromX(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && Enabled) UpdateFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Enabled) return;
            int step = (ModifierKeys & Keys.Shift) != 0 ? 1 : 5;
            Value = _value + Math.Sign(e.Delta) * step;
            var h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private void UpdateFromX(int x)
        {
            int pad = 7;
            double usable = Math.Max(1.0, Width - pad * 2);
            double ratio = Math.Max(0.0, Math.Min(1.0, (x - pad) / usable));
            int next = (int)Math.Round(10.0 + ratio * 90.0);
            if (next != _value)
            {
                _value = next;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }
    }

    public enum ButtonGlyph
    {
        None,
        Paste,
        Rotate,
        Copy,
        Pin,
        Folder,
        Save,
        Check,
        More
    }

    public class SleekButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private bool _active;

        public Color NormalBackColor { get; set; }
        public Color HoverBackColor { get; set; }
        public Color PressedBackColor { get; set; }
        public Color ActiveBackColor { get; set; }
        public Color BorderColor { get; set; }
        public Color ActiveBorderColor { get; set; }
        public Color ActiveForeColor { get; set; }
        public float CornerRadius { get; set; }
        public ButtonGlyph Glyph { get; set; }

        public bool Active
        {
            get { return _active; }
            set { _active = value; Invalidate(); }
        }

        public SleekButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 9f);
            NormalBackColor = Color.FromArgb(34, 34, 42);
            HoverBackColor = Color.FromArgb(48, 48, 58);
            PressedBackColor = Color.FromArgb(58, 58, 70);
            ActiveBackColor = Color.FromArgb(14, 165, 233);
            BorderColor = Color.FromArgb(52, 52, 64);
            ActiveBorderColor = Color.FromArgb(56, 189, 248);
            ForeColor = Color.FromArgb(234, 234, 242);
            ActiveForeColor = Color.White;
            CornerRadius = 8f;
            Glyph = ButtonGlyph.None;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GraphicsHelper.SetHighQuality(g);

            Color bg = !Enabled
                ? Color.FromArgb(26, 26, 32)
                : (_active
                    ? (_hover ? ControlPaint.Light(ActiveBackColor, 0.08f) : ActiveBackColor)
                    : (_pressed ? PressedBackColor : (_hover ? HoverBackColor : NormalBackColor)));
            Color border = !Enabled ? Color.FromArgb(38, 38, 46) : (_active ? ActiveBorderColor : BorderColor);
            Color fg = !Enabled ? Color.FromArgb(90, 90, 102) : (_active ? ActiveForeColor : ForeColor);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = GraphicsHelper.RoundedRect(rect, CornerRadius))
            using (var fill = new SolidBrush(bg))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            if (Glyph != ButtonGlyph.None && string.IsNullOrEmpty(Text))
            {
                DrawGlyph(g, Glyph, Width / 2f, Height / 2f, fg);
            }
            else if (Glyph != ButtonGlyph.None)
            {
                SizeF sz = g.MeasureString(Text, Font);
                float totalW = 16f + 6f + sz.Width;
                float startX = (Width - totalW) / 2f;
                DrawGlyph(g, Glyph, startX + 7f, Height / 2f, fg);
                GraphicsHelper.DrawCenteredText(g, Text, Font, new RectangleF(startX + 18f, 0f, sz.Width + 4f, Height), fg);
            }
            else
            {
                GraphicsHelper.DrawCenteredText(g, Text, Font, ClientRectangle, fg);
            }
        }

        private static void DrawGlyph(Graphics g, ButtonGlyph glyph, float cx, float cy, Color color)
        {
            using (var pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (glyph)
                {
                    case ButtonGlyph.Paste:
                        g.DrawRectangle(pen, cx - 4.5f, cy - 3.5f, 9f, 9.5f);
                        g.DrawLine(pen, cx - 2.5f, cy - 5.5f, cx + 2.5f, cy - 5.5f);
                        g.DrawLine(pen, cx - 2.5f, cy - 5.5f, cx - 2.5f, cy - 3.5f);
                        g.DrawLine(pen, cx + 2.5f, cy - 5.5f, cx + 2.5f, cy - 3.5f);
                        break;

                    case ButtonGlyph.Rotate:
                        g.DrawArc(pen, cx - 5f, cy - 5f, 10f, 10f, -60, 290);
                        g.DrawLine(pen, cx + 2.5f, cy - 6.5f, cx + 5f, cy - 3.5f);
                        g.DrawLine(pen, cx + 1.5f, cy - 2.5f, cx + 5f, cy - 3.5f);
                        break;

                    case ButtonGlyph.Copy:
                        g.DrawRectangle(pen, cx - 2.5f, cy - 5.5f, 7.5f, 8.5f);
                        g.DrawLine(pen, cx - 5f, cy - 2.5f, cx - 5f, cy + 5.5f);
                        g.DrawLine(pen, cx - 5f, cy + 5.5f, cx + 2.5f, cy + 5.5f);
                        break;

                    case ButtonGlyph.Pin:
                        g.DrawLine(pen, cx - 3.5f, cy - 4.5f, cx + 3.5f, cy - 4.5f);
                        g.DrawLine(pen, cx - 2.2f, cy - 4.5f, cx - 3.2f, cy + 0.5f);
                        g.DrawLine(pen, cx + 2.2f, cy - 4.5f, cx + 3.2f, cy + 0.5f);
                        g.DrawLine(pen, cx - 4.5f, cy + 0.5f, cx + 4.5f, cy + 0.5f);
                        g.DrawLine(pen, cx, cy + 0.5f, cx, cy + 5.5f);
                        break;

                    case ButtonGlyph.Folder:
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - 6f, cy - 4.5f),
                            new PointF(cx - 1.5f, cy - 4.5f),
                            new PointF(cx, cy - 2.5f),
                            new PointF(cx + 6f, cy - 2.5f),
                            new PointF(cx + 6f, cy + 4.5f),
                            new PointF(cx - 6f, cy + 4.5f),
                            new PointF(cx - 6f, cy - 4.5f)
                        });
                        break;

                    case ButtonGlyph.Save:
                        g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 2.5f);
                        g.DrawLine(pen, cx - 3.5f, cy - 0.5f, cx, cy + 3f);
                        g.DrawLine(pen, cx + 3.5f, cy - 0.5f, cx, cy + 3f);
                        g.DrawLine(pen, cx - 5.5f, cy + 5.5f, cx + 5.5f, cy + 5.5f);
                        break;

                    case ButtonGlyph.Check:
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - 5f, cy + 0.5f),
                            new PointF(cx - 1.5f, cy + 4f),
                            new PointF(cx + 5.5f, cy - 3.5f)
                        });
                        break;

                    case ButtonGlyph.More:
                        using (var dotBrush = new SolidBrush(color))
                        {
                            g.FillEllipse(dotBrush, cx - 6f, cy - 1.4f, 2.8f, 2.8f);
                            g.FillEllipse(dotBrush, cx - 1.4f, cy - 1.4f, 2.8f, 2.8f);
                            g.FillEllipse(dotBrush, cx + 3.2f, cy - 1.4f, 2.8f, 2.8f);
                        }
                        break;
                }
            }
        }
    }

    public class ImagePreviewBox : Control
    {
        private Bitmap _image;
        private string _infoPill = "";
        private bool _hover;
        private bool _mouseDown;
        private Point _mouseDownPt;
        private bool _cropMode;
        private bool _cropping;
        private Point _cropStart;
        private Point _cropEnd;
        private RectangleF _renderedImageRect;

        public Func<string> PrepareDragOutFile;
        public Action<Rectangle> CropCompleted;

        public Bitmap PreviewImage
        {
            get { return _image; }
            set { _image = value; _cropMode = false; _cropping = false; Invalidate(); }
        }

        public string InfoPill
        {
            get { return _infoPill; }
            set { _infoPill = value ?? ""; Invalidate(); }
        }

        public bool CropMode
        {
            get { return _cropMode; }
            set
            {
                _cropMode = value && _image != null;
                _cropping = false;
                Cursor = _cropMode ? Cursors.Cross : (_hover && _image != null ? Cursors.Hand : Cursors.Default);
                Invalidate();
            }
        }

        public ImagePreviewBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Cursor = _cropMode ? Cursors.Cross : (_image != null ? Cursors.Hand : Cursors.Default);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _mouseDown = false;
            if (!_cropping) Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && _image != null)
            {
                if (_cropMode)
                {
                    _cropping = true;
                    _cropStart = ClampToRenderedImage(e.Location);
                    _cropEnd = _cropStart;
                    Invalidate();
                    return;
                }
                _mouseDown = true;
                _mouseDownPt = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_cropping && _image != null)
            {
                _cropEnd = ClampToRenderedImage(e.Location);
                Invalidate();
                return;
            }
            if (_mouseDown && _image != null && PrepareDragOutFile != null)
            {
                int dx = Math.Abs(e.X - _mouseDownPt.X);
                int dy = Math.Abs(e.Y - _mouseDownPt.Y);
                if (dx > 5 || dy > 5)
                {
                    _mouseDown = false;
                    string tempPath = PrepareDragOutFile();
                    if (!string.IsNullOrEmpty(tempPath))
                    {
                        var data = new DataObject(DataFormats.FileDrop, new[] { tempPath });
                        DoDragDrop(data, DragDropEffects.Copy);
                    }
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_cropping && _image != null)
            {
                _cropping = false;
                RectangleF sel = GetSelectionRect();
                if (sel.Width >= 8f && sel.Height >= 8f && _renderedImageRect.Width > 1f && _renderedImageRect.Height > 1f)
                {
                    double rx = (sel.X - _renderedImageRect.X) / _renderedImageRect.Width;
                    double ry = (sel.Y - _renderedImageRect.Y) / _renderedImageRect.Height;
                    double rw = sel.Width / _renderedImageRect.Width;
                    double rh = sel.Height / _renderedImageRect.Height;

                    var imgRect = new Rectangle(
                        (int)Math.Round(rx * _image.Width),
                        (int)Math.Round(ry * _image.Height),
                        Math.Max(2, (int)Math.Round(rw * _image.Width)),
                        Math.Max(2, (int)Math.Round(rh * _image.Height)));

                    _cropMode = false;
                    Cursor = _hover ? Cursors.Hand : Cursors.Default;
                    if (CropCompleted != null) CropCompleted(imgRect);
                }
                Invalidate();
                return;
            }
            _mouseDown = false;
        }

        private Point ClampToRenderedImage(Point pt)
        {
            if (_renderedImageRect.Width <= 0f) return pt;
            int x = (int)Math.Max(_renderedImageRect.Left, Math.Min(_renderedImageRect.Right, pt.X));
            int y = (int)Math.Max(_renderedImageRect.Top, Math.Min(_renderedImageRect.Bottom, pt.Y));
            return new Point(x, y);
        }

        private RectangleF GetSelectionRect()
        {
            float x = Math.Min(_cropStart.X, _cropEnd.X);
            float y = Math.Min(_cropStart.Y, _cropEnd.Y);
            float w = Math.Abs(_cropEnd.X - _cropStart.X);
            float h = Math.Abs(_cropEnd.Y - _cropStart.Y);
            return new RectangleF(x, y, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GraphicsHelper.SetHighQuality(g);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = GraphicsHelper.RoundedRect(rect, 12f))
            {
                if (_image != null)
                {
                    using (var checkerBmp = GraphicsHelper.CreateCheckerBitmap(8))
                    using (var checkerBrush = new TextureBrush(checkerBmp, WrapMode.Tile))
                        g.FillPath(checkerBrush, path);

                    float pad = 12f;
                    float availW = Math.Max(1f, Width - pad * 2f);
                    float availH = Math.Max(1f, Height - pad * 2f - 18f);
                    double scale = Math.Min(availW / _image.Width, availH / _image.Height);
                    float dw = (float)(_image.Width * scale);
                    float dh = (float)(_image.Height * scale);
                    float dx = (Width - dw) / 2f;
                    float dy = (Height - 16f - dh) / 2f;
                    _renderedImageRect = new RectangleF(dx, dy, dw, dh);

                    g.DrawImage(_image, _renderedImageRect);

                    if (_cropMode)
                    {
                        if (_cropping)
                        {
                            RectangleF sel = GetSelectionRect();
                            using (var dim = new SolidBrush(Color.FromArgb(130, 0, 0, 0)))
                            {
                                Region rgn = new Region(_renderedImageRect);
                                rgn.Exclude(sel);
                                g.FillRegion(dim, rgn);
                                rgn.Dispose();
                            }
                            using (var selPen = new Pen(Color.FromArgb(255, 56, 189, 248), 1.6f))
                                g.DrawRectangle(selPen, sel.X, sel.Y, sel.Width, sel.Height);
                        }

                        var cropPill = new RectangleF(Width - 134f, 8f, 124f, 20f);
                        using (var cp = GraphicsHelper.RoundedRect(cropPill, 7f))
                        using (var cb = new SolidBrush(Color.FromArgb(225, 14, 165, 233)))
                        using (var cf = new Font("Segoe UI Semibold", 7.6f))
                        {
                            g.FillPath(cb, cp);
                            GraphicsHelper.DrawCenteredText(g, "Drag to crop · Esc", cf, cropPill, Color.White);
                        }
                    }

                    // Bottom-left dimensions & size glass pill
                    if (!string.IsNullOrEmpty(_infoPill))
                    {
                        using (var bf = new Font("Segoe UI Semibold", 7.8f))
                        {
                            SizeF sz = g.MeasureString(_infoPill, bf);
                            float pw = (float)Math.Ceiling(sz.Width) + 14f;
                            var pill = new RectangleF(10f, Height - 28f, pw, 20f);
                            using (var bp = GraphicsHelper.RoundedRect(pill, 7f))
                            using (var bb = new SolidBrush(Color.FromArgb(205, 14, 14, 20)))
                            using (var brim = new Pen(Color.FromArgb(45, 255, 255, 255), 1f))
                            {
                                g.FillPath(bb, bp);
                                g.DrawPath(brim, bp);
                                GraphicsHelper.DrawCenteredText(g, _infoPill, bf, pill, Color.FromArgb(228, 232, 240));
                            }
                        }
                    }

                    // Bottom-right drag-out hint on hover
                    if (_hover && !_cropMode)
                    {
                        var badge = new RectangleF(Width - 104f, Height - 28f, 94f, 20f);
                        using (var bp = GraphicsHelper.RoundedRect(badge, 7f))
                        using (var bb = new SolidBrush(Color.FromArgb(215, 14, 165, 233)))
                        using (var bf = new Font("Segoe UI Semibold", 7.6f))
                        {
                            g.FillPath(bb, bp);
                            GraphicsHelper.DrawCenteredText(g, "Drag out file", bf, badge, Color.White);
                        }
                    }
                }
                else
                {
                    using (var bg = new SolidBrush(Color.FromArgb(22, 22, 28)))
                        g.FillPath(bg, path);

                    var innerRect = new RectangleF(14f, 14f, Width - 28f, Height - 28f);
                    using (var dashPath = GraphicsHelper.RoundedRect(innerRect, 9f))
                    using (var dashPen = new Pen(Color.FromArgb(54, 54, 68), 1.3f) { DashStyle = DashStyle.Dash })
                        g.DrawPath(dashPen, dashPath);

                    // Minimalist centered image icon
                    float icx = Width / 2f;
                    float icy = Height / 2f - 22f;
                    using (var iconPen = new Pen(Color.FromArgb(90, 148, 163, 184), 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    using (var frameP = GraphicsHelper.RoundedRect(new RectangleF(icx - 14f, icy - 11f, 28f, 22f), 5f))
                    {
                        g.DrawPath(iconPen, frameP);
                        g.DrawEllipse(iconPen, icx - 7f, icy - 6f, 4f, 4f);
                        g.DrawLines(iconPen, new[]
                        {
                            new PointF(icx - 10f, icy + 7f),
                            new PointF(icx - 2f, icy - 1f),
                            new PointF(icx + 4f, icy + 4f),
                            new PointF(icx + 8f, icy + 1f),
                            new PointF(icx + 11f, icy + 7f)
                        });
                    }

                    using (var fTitle = new Font("Segoe UI Semibold", 9.8f))
                    using (var fSub = new Font("Segoe UI", 8.3f))
                    {
                        GraphicsHelper.DrawCenteredText(g, "Paste screenshot (Ctrl+V)", fTitle,
                            new RectangleF(0, Height / 2f + 2f, Width, 20f), Color.FromArgb(230, 232, 240));
                        GraphicsHelper.DrawCenteredText(g, "or drop any image file here", fSub,
                            new RectangleF(0, Height / 2f + 22f, Width, 18f), Color.FromArgb(124, 126, 142));
                    }
                }

                Color borderCol = (_hover && _image != null)
                    ? Color.FromArgb(110, 56, 189, 248)
                    : Color.FromArgb(46, 46, 58);
                using (var border = new Pen(borderCol, 1f))
                {
                    g.DrawPath(border, path);
                }
            }
        }
    }

    public class ThumbnailSlot : Control
    {
        private Bitmap _thumb;
        private bool _hover;
        private bool _selected;

        public Bitmap Thumbnail
        {
            get { return _thumb; }
            set { _thumb = value; Cursor = value != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        public ThumbnailSlot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            GraphicsHelper.SetHighQuality(g);

            var rect = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            using (var path = GraphicsHelper.RoundedRect(rect, 7f))
            {
                using (var bg = new SolidBrush(Color.FromArgb(24, 24, 30)))
                    g.FillPath(bg, path);

                if (_thumb != null)
                {
                    using (var scaled = new Bitmap(Width, Height))
                    {
                        using (var sg = Graphics.FromImage(scaled))
                        {
                            sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            sg.Clear(Color.FromArgb(24, 24, 30));
                            double s = Math.Max((double)Width / _thumb.Width, (double)Height / _thumb.Height);
                            int w = (int)Math.Round(_thumb.Width * s);
                            int h = (int)Math.Round(_thumb.Height * s);
                            sg.DrawImage(_thumb, (Width - w) / 2, (Height - h) / 2, w, h);
                        }
                        using (var tex = new TextureBrush(scaled, WrapMode.Clamp))
                        {
                            g.FillPath(tex, path);
                        }
                    }
                }

                Color border = _selected
                    ? Color.FromArgb(56, 189, 248)
                    : (_hover && _thumb != null ? Color.FromArgb(160, 255, 255, 255) : Color.FromArgb(46, 46, 56));
                using (var pen = new Pen(border, _selected ? 1.8f : 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
