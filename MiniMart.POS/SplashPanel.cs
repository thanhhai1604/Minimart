using System.Drawing.Drawing2D;

namespace MiniMart.POS
{
    public sealed class SplashPanel : Panel
    {
        // ==================================================
        // 1. KHAI BÁO MÀU SẮC VÀ CONTROL
        // ==================================================

        private static readonly Color MauXanh =
            Color.FromArgb(25, 135, 84);

        private static readonly Color MauXanhHover =
            Color.FromArgb(21, 115, 71);

        private static readonly Color MauDo =
            Color.FromArgb(220, 53, 69);

        private static readonly Color MauDoHover =
            Color.FromArgb(187, 45, 59);

        private readonly Label _status = new()
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.DimGray,
            Font = new Font("Segoe UI", 15)
        };

        private readonly CartLoadingControl _progress = new()
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(45, 0, 45, 0)
        };

        private readonly TableLayoutPanel _actions = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };

        private readonly RoundedSplashButton _btnRetry;
        private readonly RoundedSplashButton _btnSettings;
        private readonly RoundedSplashButton _btnOffline;
        private readonly RoundedSplashButton _btnExit;

        // ==================================================
        // 2. KHAI BÁO SỰ KIỆN
        // ==================================================

        public event EventHandler? RetryRequested;

        public event EventHandler? SettingsRequested;

        public event EventHandler? OfflineRequested;

        public event EventHandler? ExitRequested;

        // ==================================================
        // 3. KHỞI TẠO SPLASH PANEL
        // ==================================================

        public SplashPanel()
        {
            BackColor = Color.FromArgb(244, 246, 245);

            // ==============================================
            // 3.1. KHUNG SPLASH
            // ==============================================

            var card = new RoundedSplashCard
            {
                AutoSize = false,
                Dock = DockStyle.None,
                Anchor = AnchorStyles.None,
                BackColor = Color.White,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(24),
                Margin = Padding.Empty
            };

            card.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100)
            );

            foreach (
                float percent in new[]
                {
                    37f, 13f, 13f, 13f, 16f, 8f
                }
            )
            {
                card.RowStyles.Add(
                    new RowStyle(SizeType.Percent, percent)
                );
            }

            // ==============================================
            // 3.2. LOGO MINIMART POS
            // ==============================================

            var logo = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = Padding.Empty
            };

            string path = Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "images",
                "branding",
                "Minimart_POS_Logo.png"
            );

            if (File.Exists(path))
            {
                try
                {
                    using var source = Image.FromFile(path);

                    logo.Image = new Bitmap(source);
                }
                catch
                {
                    // Không làm gián đoạn Splash nếu lỗi ảnh.
                }
            }

            logo.Disposed += (_, _) =>
                logo.Image?.Dispose();

            // ==============================================
            // 3.3. TIÊU ĐỀ
            // ==============================================

            var title = new Label
            {
                Text = "MINIMART POS",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(
                    "Segoe UI",
                    26,
                    FontStyle.Bold
                ),
                ForeColor = MauXanh,
                Margin = Padding.Empty
            };

            // ==============================================
            // 3.4. KHỞI TẠO NHÓM BUTTON
            // ==============================================

            for (int i = 0; i < 4; i++)
            {
                _actions.ColumnStyles.Add(
                    new ColumnStyle(
                        SizeType.Percent,
                        25f
                    )
                );
            }

            _actions.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100)
            );

            // Button Thử lại.

            _btnRetry = AddButton(
                "Thử lại",
                () => RetryRequested?.Invoke(
                    this,
                    EventArgs.Empty
                ),
                0,
                MauXanh,
                MauXanhHover
            );

            // Button Cài Đặt Máy Chủ.

            _btnSettings = AddButton(
                "Cài Đặt Máy Chủ",
                () => SettingsRequested?.Invoke(
                    this,
                    EventArgs.Empty
                ),
                1,
                MauXanh,
                MauXanhHover
            );

            // Button Đăng Nhập Ngoại Tuyến.

            _btnOffline = AddButton(
                "Đăng Nhập Ngoại Tuyến",
                () => OfflineRequested?.Invoke(
                    this,
                    EventArgs.Empty
                ),
                2,
                MauDo,
                MauDoHover
            );

            // Button Thoát.

            _btnExit = AddButton(
                "Thoát",
                () => ExitRequested?.Invoke(
                    this,
                    EventArgs.Empty
                ),
                3,
                MauDo,
                MauDoHover
            );

            // ==============================================
            // 3.5. THÊM CONTROL VÀO KHUNG SPLASH
            // ==============================================

            card.Controls.Add(logo, 0, 0);

            card.Controls.Add(title, 0, 1);

            card.Controls.Add(_status, 0, 2);

            card.Controls.Add(_progress, 0, 3);

            card.Controls.Add(_actions, 0, 4);

            // ==============================================
            // 3.6. CĂN CHỈNH NHÓM BUTTON
            // ==============================================

            void FitActionGroup()
            {
                int available =
                    card.ClientSize.Width -
                    card.Padding.Horizontal;

                int target = (int)Math.Round(
                    800 * card.DeviceDpi / 96f
                );

                int side = Math.Max(
                    0,
                    (available - target) / 2
                );

                _actions.Margin = new Padding(
                    side,
                    0,
                    side,
                    0
                );
            }

            card.SizeChanged += (_, _) =>
                FitActionGroup();

            card.HandleCreated += (_, _) =>
                FitActionGroup();

            // ==============================================
            // 3.7. FOOTER
            // ==============================================

            card.Controls.Add(
                new Label
                {
                    Text = "© 2026 MiniMart POS",
                    Dock = DockStyle.Fill,
                    TextAlign =
                        ContentAlignment.MiddleCenter,
                    ForeColor = Color.Gray,
                    Font = new Font("Segoe UI", 11),
                    Margin = Padding.Empty
                },
                0,
                5
            );

            Controls.Add(card);

            // ==============================================
            // 3.8. CĂN GIỮA SPLASH PANEL
            // ==============================================

            void CenterCard()
            {
                int w = Math.Max(
                    1,
                    Math.Min(
                        Width - 32,
                        Math.Max(
                            880,
                            Width * 48 / 100
                        )
                    )
                );

                int h = Math.Max(
                    1,
                    Math.Min(
                        Height - 32,
                        Math.Max(
                            480,
                            Height * 60 / 100
                        )
                    )
                );

                card.Bounds = new Rectangle(
                    (ClientSize.Width - w) / 2,
                    (ClientSize.Height - h) / 2,
                    w,
                    h
                );
            }

            Resize += (_, _) => CenterCard();

            CenterCard();

            // Trạng thái mặc định khi khởi động.

            ShowWaiting(
                "Đang khởi động MiniMart POS..."
            );
        }

        // ==================================================
        // 4. KHỞI TẠO BUTTON
        // ==================================================

        private RoundedSplashButton AddButton(
            string text,
            Action action,
            int column,
            Color backgroundColor,
            Color hoverColor
        )
        {
            var button = new RoundedSplashButton
            {
                Text = text,

                Anchor = AnchorStyles.None,

                Size = new Size(200, 44),

                AutoSize = false,

                Padding = Padding.Empty,

                TextAlign =
                    ContentAlignment.MiddleCenter,

                Margin = Padding.Empty,

                FlatStyle = FlatStyle.Flat,

                ForeColor = Color.White,

                BackColor = backgroundColor,

                Font = new Font(
                    "Segoe UI",
                    10.5f,
                    FontStyle.Bold
                ),

                UseVisualStyleBackColor = false,

                Cursor = Cursors.Hand
            };

            button.FlatAppearance.BorderSize = 0;

            button.FlatAppearance.MouseOverBackColor =
                hoverColor;

            button.FlatAppearance.MouseDownBackColor =
                hoverColor;

            // ==============================================
            // TÍNH KÍCH THƯỚC BUTTON THEO DPI VÀ CỘT
            // ==============================================

            void FitButton()
            {
                if (
                    _actions.ClientSize.Width <= 0 ||
                    _actions.ClientSize.Height <= 0
                )
                {
                    return;
                }

                int[] columnWidths =
                    _actions.GetColumnWidths();

                if (column >= columnWidths.Length)
                {
                    return;
                }

                float dpi = button.DeviceDpi / 96f;

                // Button ngoại tuyến cần rộng hơn
                // vì nội dung dài hơn.

                int maxWidth = column switch
                {
                    0 => 150,
                    1 => 200,
                    2 => 260,
                    3 => 150,
                    _ => 200
                };

                int w = Math.Min(
                    (int)Math.Round(maxWidth * dpi),
                    columnWidths[column] -
                    (int)Math.Round(12 * dpi)
                );

                int h = Math.Min(
                    (int)Math.Round(44 * dpi),
                    _actions.ClientSize.Height
                );

                if (
                    w > 0 &&
                    h > 0 &&
                    button.Size != new Size(w, h)
                )
                {
                    button.Size = new Size(w, h);
                }
            }

            _actions.Layout += (_, _) =>
                FitButton();

            button.HandleCreated += (_, _) =>
                FitButton();

            button.Click += (_, _) => action();

            _actions.Controls.Add(
                button,
                column,
                0
            );

            return button;
        }

        // ==================================================
        // 5. CẤU HÌNH TỶ LỆ CÁC CỘT BUTTON
        // ==================================================

        private void SetActionColumns(
            float column1,
            float column2,
            float column3,
            float column4
        )
        {
            _actions.ColumnStyles[0].Width = column1;

            _actions.ColumnStyles[1].Width = column2;

            _actions.ColumnStyles[2].Width = column3;

            _actions.ColumnStyles[3].Width = column4;
        }

        // ==================================================
        // 6. TRẠNG THÁI ĐANG KẾT NỐI MÁY CHỦ
        // ==================================================

        public void ShowWaiting(string message)
        {
            _status.ForeColor = Color.DimGray;

            _status.Text = message;

            _progress.Visible = true;

            _progress.StartAnimation();

            _actions.Visible = true;

            _actions.SuspendLayout();

            // Chỉ hiển thị hai button ở giữa.
            //
            // 10% | Cài Đặt | Ngoại Tuyến | 10%

            SetActionColumns(
                10f,
                40f,
                40f,
                10f
            );

            _btnRetry.Visible = false;

            _btnSettings.Visible = true;

            _btnOffline.Visible = true;

            _btnExit.Visible = false;

            _btnSettings.Enabled = true;

            _btnOffline.Enabled = true;

            _actions.ResumeLayout(true);
        }

        // ==================================================
        // 7. TRẠNG THÁI CHUẨN BỊ ĐĂNG NHẬP NGOẠI TUYẾN
        // ==================================================

        public void ShowOfflineWaiting(string message)
        {
            ShowWaiting(message);

            // Màu vàng đậm thể hiện trạng thái
            // đang chuẩn bị, không phải lỗi.

            _status.ForeColor =
                Color.FromArgb(133, 100, 4);

            // Ngăn người dùng gửi yêu cầu nhiều lần.

            _btnOffline.Enabled = false;
        }

        // ==================================================
        // 8. TRẠNG THÁI KẾT NỐI THẤT BẠI
        // ==================================================

        public void ShowFailure(string message)
        {
            _status.ForeColor = MauDo;

            _status.Text = message;

            _progress.StopAnimation();

            _progress.Visible = false;

            _actions.Visible = true;

            _actions.SuspendLayout();

            // Hiển thị đầy đủ bốn button.
            // Ưu tiên chiều rộng cho button có tên dài.

            SetActionColumns(
                19f,
                27f,
                35f,
                19f
            );

            _btnRetry.Visible = true;

            _btnSettings.Visible = true;

            _btnOffline.Visible = true;

            _btnExit.Visible = true;

            _btnRetry.Enabled = true;

            _btnSettings.Enabled = true;

            _btnOffline.Enabled = true;

            _btnExit.Enabled = true;

            _actions.ResumeLayout(true);
        }

        // ==================================================
        // 9. BẬT / TẮT BUTTON ĐĂNG NHẬP NGOẠI TUYẾN
        // ==================================================

        public void SetOfflineEnabled(bool enabled)
        {
            _btnOffline.Enabled = enabled;
        }
    }

    // ======================================================
    // 10. BUTTON BO GÓC
    // ======================================================

    internal sealed class RoundedSplashButton : Button
    {
        // WinForms mặc định đổi màu chữ khi nút bị vô hiệu hóa.
        // Tự vẽ trạng thái này để giữ chữ trắng và nền gốc.
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled)
            {
                base.OnPaint(e);
                return;
            }

            using var background = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(background, ClientRectangle);

            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                ForeColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis
            );
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);

            if (Width < 2 || Height < 2)
            {
                return;
            }

            float d = Math.Min(
                20f * DeviceDpi / 96f,
                Math.Min(Width, Height)
            );

            using var path = new GraphicsPath();

            path.AddArc(
                0,
                0,
                d,
                d,
                180,
                90
            );

            path.AddArc(
                Width - d,
                0,
                d,
                d,
                270,
                90
            );

            path.AddArc(
                Width - d,
                Height - d,
                d,
                d,
                0,
                90
            );

            path.AddArc(
                0,
                Height - d,
                d,
                d,
                90,
                90
            );

            path.CloseFigure();

            var old = Region;

            Region = new Region(path);

            old?.Dispose();
        }
    }

    // ======================================================
    // 11. KHUNG SPLASH BO GÓC
    // ======================================================

    internal sealed class RoundedSplashCard
        : TableLayoutPanel
    {
        public RoundedSplashCard()
        {
            DoubleBuffered = true;

            ResizeRedraw = true;
        }

        private GraphicsPath CreateOutline(float inset)
        {
            float w = Math.Max(
                1f,
                Width - 2 * inset
            );

            float h = Math.Max(
                1f,
                Height - 2 * inset
            );

            float d = Math.Min(
                64f * DeviceDpi / 96f,
                Math.Min(w, h)
            );

            var path = new GraphicsPath();

            path.AddArc(
                inset,
                inset,
                d,
                d,
                180,
                90
            );

            path.AddArc(
                inset + w - d,
                inset,
                d,
                d,
                270,
                90
            );

            path.AddArc(
                inset + w - d,
                inset + h - d,
                d,
                d,
                0,
                90
            );

            path.AddArc(
                inset,
                inset + h - d,
                d,
                d,
                90,
                90
            );

            path.CloseFigure();

            return path;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);

            if (Width < 2 || Height < 2)
            {
                return;
            }

            using var outline = CreateOutline(0);

            var oldRegion = Region;

            Region = new Region(outline);

            oldRegion?.Dispose();

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (Width < 4 || Height < 4)
            {
                return;
            }

            e.Graphics.SmoothingMode =
                SmoothingMode.AntiAlias;

            using var outline = CreateOutline(1.25f);

            using var border = new Pen(
                Color.FromArgb(83, 180, 112),
                1.5f
            );

            e.Graphics.DrawPath(
                border,
                outline
            );
        }
    }

    // ======================================================
    // 12. HIỆU ỨNG XE ĐẨY VÀ THANH LOADING
    // ======================================================

    internal sealed class CartLoadingControl : Control
    {
        private readonly System.Windows.Forms.Timer _timer =
            new()
            {
                Interval = 25
            };

        private readonly System.Diagnostics.Stopwatch _clock =
            new();

        private bool _running;

        private bool _disposed;

        public CartLoadingControl()
        {
            DoubleBuffered = true;

            ResizeRedraw = true;

            BackColor = Color.White;

            _timer.Tick += (_, _) => Invalidate();
        }

        // Bắt đầu hiệu ứng loading.

        public void StartAnimation()
        {
            _running = true;

            UpdateAnimation();
        }

        // Dừng hiệu ứng loading.

        public void StopAnimation()
        {
            _running = false;

            UpdateAnimation();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);

            UpdateAnimation();
        }

        private void UpdateAnimation()
        {
            if (_disposed)
            {
                return;
            }

            if (_running && Visible)
            {
                _clock.Start();

                _timer.Start();
            }
            else
            {
                _timer.Stop();

                _clock.Reset();
            }

            Invalidate();
        }

        // ==============================================
        // 12.1. VẼ THANH LOADING
        // ==============================================

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (Width < 20 || Height < 12)
            {
                return;
            }

            var g = e.Graphics;

            g.SmoothingMode =
                SmoothingMode.AntiAlias;

            float dpi = DeviceDpi / 96f;

            float thickness = Math.Min(
                18f * dpi,
                Height / 4f
            );

            float trackY =
                Height - thickness / 2f - 4f;

            float size = Math.Min(
                76f * dpi,
                Math.Min(
                    (trackY - 4f) * 76f / 54f,
                    Width / 3f
                )
            );

            if (size <= 0)
            {
                return;
            }

            float scale = size / 76f;

            float left =
                thickness / 2f + 3f;

            float right =
                Width - left;

            if (right - left < size)
            {
                return;
            }

            const double duration =
                2400.0 / 0.85;

            float phase = (float)(
                _clock.Elapsed.TotalMilliseconds %
                duration /
                duration
            );

            float x =
                left +
                phase * (right - left - size);

            float wheelCenter =
                x + 52f * scale;

            using var track = new Pen(
                Color.FromArgb(218, 242, 225),
                thickness
            )
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };

            using var fill = new Pen(
                Color.FromArgb(0, 140, 49),
                thickness
            )
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };

            g.DrawLine(
                track,
                left,
                trackY,
                right,
                trackY
            );

            g.DrawLine(
                fill,
                left,
                trackY,
                wheelCenter,
                trackY
            );

            // ==========================================
            // 12.2. VẼ XE ĐẨY
            // ==========================================

            // Vẽ xe sau thanh loading để bánh xe
            // nằm nổi phía trước.

            var state = g.Save();

            g.TranslateTransform(
                x,
                trackY - 49f * scale
            );

            g.ScaleTransform(
                scale,
                scale
            );

            Color cartColor =
                Color.FromArgb(0, 140, 49);

            using var green = new Pen(
                cartColor,
                4.5f
            )
            {
                LineJoin = LineJoin.Round,
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };

            using var speed = new Pen(
                Color.FromArgb(65, 180, 91),
                3f
            )
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };

            using var wheel =
                new SolidBrush(cartColor);

            using var white =
                new SolidBrush(Color.White);

            // Ba vạch tốc độ phía sau xe.

            g.DrawLine(
                speed,
                7, 17,
                23, 17
            );

            g.DrawLine(
                speed,
                2, 25,
                25, 25
            );

            g.DrawLine(
                speed,
                9, 33,
                27, 33
            );

            // Giỏ xe.

            PointF[] basket =
            [
                new(29, 12),
                new(72, 12),
                new(65, 35),
                new(36, 35)
            ];

            g.FillPolygon(
                white,
                basket
            );

            g.DrawPolygon(
                green,
                basket
            );

            // Tay cầm và khung xe.

            g.DrawLines(
                green,
                new PointF[]
                {
                    new(18, 5),
                    new(27, 5),
                    new(39, 41),
                    new(65, 41)
                }
            );

            g.DrawLine(
                green,
                33, 23,
                68, 23
            );

            g.DrawLine(
                green,
                43, 13,
                47, 34
            );

            g.DrawLine(
                green,
                59, 13,
                57, 34
            );

            // ==========================================
            // 12.3. VẼ BÁNH XE
            // ==========================================

            foreach (
                float cx in new[]
                {
                    40f,
                    64f
                }
            )
            {
                // Viền trắng tách bánh xe
                // khỏi thanh loading phía sau.

                g.FillEllipse(
                    white,
                    cx - 7,
                    42,
                    14,
                    14
                );

                g.FillEllipse(
                    wheel,
                    cx - 5,
                    44,
                    10,
                    10
                );

                g.FillEllipse(
                    white,
                    cx - 2,
                    47,
                    4,
                    4
                );
            }

            g.Restore(state);
        }

        // ==============================================
        // 12.4. GIẢI PHÓNG TÀI NGUYÊN
        // ==============================================

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;

                _timer.Stop();

                _timer.Dispose();

                _clock.Stop();
            }

            base.Dispose(disposing);
        }
    }
}