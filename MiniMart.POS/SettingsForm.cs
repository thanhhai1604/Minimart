using System.ComponentModel;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Threading;
using System.Windows.Forms;

namespace MiniMart.POS
{
    public sealed class SettingsForm : Form
    {
        private static readonly Color Green = Color.FromArgb(25, 135, 84);
        private static readonly Color Border = Color.FromArgb(190, 215, 199);
        private static readonly HttpClient Http = new(new HttpClientHandler
        {
            AllowAutoRedirect = false
        }) { Timeout = TimeSpan.FromSeconds(5) };

        private readonly TextBox _txtUrl = new() { BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 12F) };
        private readonly StatusLabel _status = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Button _btnTest = MakeButton("Kiểm tra kết nối", false);
        private readonly Button _btnSave = MakeButton("Lưu cấu hình", true);
        private readonly Button _btnCancel = MakeButton("Hủy", false);
        private readonly CancellationTokenSource _closing = new();
        private bool _testing;
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PosSettings SavedSettings { get; private set; }

        public SettingsForm(PosSettings current)
        {
            SavedSettings = new PosSettings { PosUrl = current.PosUrl };
            Text = "Cài đặt kết nối máy chủ";
            Font = new Font("Segoe UI", 11F);
            AutoScaleMode = AutoScaleMode.None;
            SuspendLayout();
            ClientSize = new Size(540, 344);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = Color.White;
            DoubleBuffered = true;

            var header = new Panel { BackColor = Green, Bounds = new Rectangle(1, 1, 538, 48), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var title = new Label { Text = "CÀI ĐẶT KẾT NỐI MÁY CHỦ", ForeColor = Color.White, Font = new Font("Segoe UI", 13F, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(52, 0, 0, 0) };
            var close = new Button { Text = "×", Dock = DockStyle.Right, Width = 54, FlatStyle = FlatStyle.Flat, BackColor = Green, ForeColor = Color.White, Font = new Font("Segoe UI", 20F), Cursor = Cursors.Hand, TabStop = false };
            close.FlatAppearance.BorderSize = 0;
            close.Click += (_, _) => Close();
            header.Controls.Add(title);
            header.Controls.Add(close);
            close.BringToFront();
            // Nền trắng giúp logo xanh/cam nổi bật trên header xanh.
            var logo = new Panel { BackColor = Color.White, Bounds = new Rectangle(16, 10, 28, 28) };
            logo.Paint += (_, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Rounded(new RectangleF(0, 0, logo.Width, logo.Height), 8);
                using var brush = new SolidBrush(Color.White);
                e.Graphics.FillPath(brush, path);
                var icon = Owner?.Icon ?? Icon;
                if (icon != null) {
                    int side = Math.Min(logo.Width, logo.Height) * 3 / 4;
                    e.Graphics.DrawIcon(icon, new Rectangle((logo.Width-side)/2, (logo.Height-side)/2, side, side));
                }
            };
            logo.Resize += (_, _) => {
                using var path = Rounded(new RectangleF(0, 0, logo.Width, logo.Height), 8);
                var old = logo.Region; logo.Region = new Region(path); old?.Dispose();
            };
            header.Controls.Add(logo);
            logo.BringToFront();
            close.BringToFront();
            Controls.Add(header);

            Controls.Add(new Label { Text = "URL máy chủ (*)", Location = new Point(30, 69), AutoSize = true, Font = new Font("Segoe UI", 11F, FontStyle.Bold) });
            var input = new RoundedPanel { Bounds = new Rectangle(30, 102, 480, 52), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _txtUrl.Bounds = new Rectangle(14, 14, 452, 28);
            _txtUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _txtUrl.PlaceholderText = "https://localhost:7013";
            _txtUrl.Text = current.PosUrl;
            input.Controls.Add(_txtUrl);
            Controls.Add(input);

            _btnTest.Bounds = new Rectangle(30, 170, 160, 40);
            _status.Bounds = new Rectangle(30, 218, 480, 54);
            _status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_btnTest);
            Controls.Add(_status);
            var divider = new Panel { BackColor = Color.FromArgb(229, 231, 235), Bounds = new Rectangle(1, 272, 538, 1), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(divider);
            _btnCancel.Bounds = new Rectangle(246, 286, 100, 44);
            _btnSave.Bounds = new Rectangle(358, 286, 152, 44);
            _btnCancel.Anchor = _btnSave.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            Controls.Add(_btnCancel);
            Controls.Add(_btnSave);
            AcceptButton = _btnSave;
            CancelButton = _btnCancel;
            _btnCancel.DialogResult = DialogResult.Cancel;
            _btnCancel.Click += (_, _) => Close();
            _btnSave.Click += (_, _) => SaveClicked();
            _btnTest.Click += async (_, _) => await TestConnectionAsync();
            _txtUrl.TextChanged += (_, _) => SetStatus(string.Empty, Green);
            FormClosing += (_, _) => _closing.Cancel();
            ResumeLayout(false);
            Shown += (_, _) => {
                // Scale the entire layout once, using the actual monitor DPI.
                float factor = DeviceDpi / 96f;
                if (factor > 0 && Math.Abs(factor - 1f) > 0.01f)
                {
                    Scale(new SizeF(factor, factor));
                }
                ApplyShape();
                using (var logoPath = Rounded(new RectangleF(0, 0, logo.Width, logo.Height), Math.Min(6f * DeviceDpi / 96f, logo.Height / 2f)))
                {
                    var oldLogoRegion = logo.Region;
                    logo.Region = new Region(logoPath);
                    oldLogoRegion?.Dispose();
                }
                logo.Invalidate();
                if (Owner != null) CenterToParent();
                _txtUrl.Focus();
                _txtUrl.SelectionStart = _txtUrl.TextLength;
            };
            Resize += (_, _) => ApplyShape();
        }

        private static RoundedButton MakeButton(string text, bool primary)
        {
            return new RoundedButton(text, primary);
        }

        // Vẽ nút bo tròn, giữ hành vi Button chuẩn (Enter, Tab, Click).
        private sealed class RoundedButton : Button
        {
            private readonly bool _primary;
            private bool _hover;
            private bool _pressed;

            public RoundedButton(string text, bool primary)
            {
                _primary = primary;
                Text = text;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                BackColor = Color.White;
                ForeColor = primary ? Color.White : Green;
                Font = new Font("Segoe UI", 10F, FontStyle.Bold);
                Cursor = Cursors.Hand;
                DoubleBuffered = true;
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = _pressed = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 4 || Height < 4) return;
                var g = e.Graphics;
                g.Clear(Parent?.BackColor ?? Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float radius = Math.Min(10f * DeviceDpi / 96f, (Height - 3) / 2f);
                using var path = Rounded(new RectangleF(1, 1, Width - 2, Height - 2), radius);
                Color fill = !Enabled ? Color.FromArgb(235, 238, 236) : _primary
                    ? (_pressed ? Color.FromArgb(15, 95, 59) : _hover ? Color.FromArgb(20, 115, 70) : Green)
                    : (_pressed ? Color.FromArgb(215, 238, 225) : _hover ? Color.FromArgb(239, 248, 242) : Color.White);
                using var brush = new SolidBrush(fill);
                using var pen = new Pen(Enabled ? Green : Color.LightGray, 1.2f);
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
                TextRenderer.DrawText(g, Text, Font, ClientRectangle,
                    !Enabled ? Color.Gray : ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -6, -6));
            }
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void ApplyShape()
        {
            if (Width < 32 || Height < 32) return;
            using var path = Rounded(new RectangleF(0, 0, Width, Height), 16 * DeviceDpi / 96f);
            var old = Region;
            Region = new Region(path);
            old?.Dispose();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 16 * DeviceDpi / 96f);
            using var pen = new Pen(Border, 2);
            e.Graphics.DrawPath(pen, path);
        }

        private sealed class RoundedPanel : Panel
        {
            public RoundedPanel() { DoubleBuffered = true; BackColor = Color.White; }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 8);
                using var pen = new Pen(Border, 1.5f);
                e.Graphics.DrawPath(pen, path);
            }
        }

        private sealed class StatusLabel : Label
        {
            [Browsable(false)]
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Result { get; set; }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (string.IsNullOrEmpty(Text)) return;
                int d = Math.Max(18, (int)(20 * DeviceDpi / 96f));
                int offset = Result == 0 ? 0 : d + 10;
                if (Result != 0)
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    float y = (Height - d) / 2f;
                    using var brush = new SolidBrush(ForeColor);
                    using var pen = new Pen(Color.White, d * .105f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    e.Graphics.FillEllipse(brush, 0, y, d, d);
                    if (Result > 0)
                        e.Graphics.DrawLines(pen, new PointF[] { new(d*.25f,y+d*.51f), new(d*.43f,y+d*.69f), new(d*.76f,y+d*.32f) });
                    else {
                        e.Graphics.DrawLine(pen,d*.32f,y+d*.32f,d*.68f,y+d*.68f);
                        e.Graphics.DrawLine(pen,d*.68f,y+d*.32f,d*.32f,y+d*.68f);
                    }
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(offset, 0, Math.Max(1, Width-offset), Height), ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }

        private void SetStatus(string text, Color color)
        {
            _status.Result = string.IsNullOrEmpty(text) || text.StartsWith("Đang") ? 0 : color == Green ? 1 : -1;
            _status.Text = text;
            _status.ForeColor = color;
            _status.Invalidate();
        }

        private bool TryGetUrl(out string url)
        {
            if (PosSettings.TryNormalizeUrl(_txtUrl.Text, out url) &&
                Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                !string.IsNullOrWhiteSpace(uri.Host) && string.IsNullOrEmpty(uri.UserInfo) &&
                uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment))
                return true;
            SetStatus("Vui lòng nhập URL máy chủ HTTP hoặc HTTPS hợp lệ.", Color.Firebrick);
            _txtUrl.Focus();
            return false;
        }

        private async System.Threading.Tasks.Task TestConnectionAsync()
        {
            if (_testing || !TryGetUrl(out var url)) return;
            _testing = true;
            _btnTest.Enabled = _btnSave.Enabled = _txtUrl.Enabled = false;
            SetStatus("Đang kiểm tra kết nối máy chủ...", Green);
            try
            {
                var endpoint = new UriBuilder(url) { Path = "/POSClient/Login", Query = "", Fragment = "" }.Uri;
                using var response = await Http.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead, _closing.Token);
                if (!_closing.IsCancellationRequested)
                    SetStatus(response.IsSuccessStatusCode ? "Kết nối máy chủ thành công" : $"Không thể tải Login POS (HTTP {(int)response.StatusCode}).", response.IsSuccessStatusCode ? Green : Color.Firebrick);
            }
            catch (OperationCanceledException) { if (!_closing.IsCancellationRequested) SetStatus("Quá thời gian kiểm tra kết nối.", Color.Firebrick); }
            catch (HttpRequestException) { if (!_closing.IsCancellationRequested) SetStatus("Không thể kết nối máy chủ. Kiểm tra URL và Server.", Color.Firebrick); }
            finally
            {
                _testing = false;
                if (!_closing.IsCancellationRequested && !IsDisposed) _btnTest.Enabled = _btnSave.Enabled = _txtUrl.Enabled = true;
            }
        }

        private void SaveClicked()
        {
            if (_testing || !TryGetUrl(out var url)) return;
            var next = new PosSettings { PosUrl = url };
            try { next.Save(); }
            catch (Exception) { SetStatus("Không thể lưu cấu hình trên máy tính.", Color.Firebrick); return; }
            SavedSettings = next;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
