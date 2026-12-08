using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TreinSnake
{
    enum GameState { Ready, Running, Paused, Over, Won }

    /// <summary>Paneel met double buffering, zodat het spel niet flikkert.</summary>
    class BoardPanel : Panel
    {
        public BoardPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    class GameForm : Form
    {
        // Speelveld
        const int Cols = 28;
        const int Rows = 20;
        const int StartLength = 3;

        // NS-achtige kleuren
        static readonly Color NsYellow = Color.FromArgb(255, 201, 23);
        static readonly Color NsYellowDark = Color.FromArgb(224, 168, 0);
        static readonly Color NsBlue = Color.FromArgb(0, 48, 130);
        static readonly Color NsBlueLight = Color.FromArgb(0, 99, 211);
        static readonly Color WindowColor = Color.FromArgb(38, 44, 64);
        static readonly Color FieldColor = Color.FromArgb(244, 244, 240);
        static readonly Color GridColor = Color.FromArgb(226, 226, 220);

        static readonly Color MarginColor = Color.FromArgb(0, 34, 96);

        readonly float scale;
        int cell;            // wordt bij elk tekenen opnieuw bepaald uit de venstergrootte

        readonly BoardPanel board;
        readonly Label lblTime;
        readonly Label lblLogos;
        readonly Label lblSpeed;
        readonly TrackBar speedBar;
        readonly Button btnNew;
        readonly Button btnMusic;
        readonly Music music = new Music();

        readonly Timer gameTimer = new Timer();
        readonly Timer clockTimer = new Timer();
        readonly Stopwatch clock = new Stopwatch();
        readonly Random rng = new Random();

        readonly List<Point> train = new List<Point>();   // index 0 = locomotief
        readonly Queue<Point> pendingDirs = new Queue<Point>();
        Point dir = new Point(1, 0);
        Point logo;
        int eaten;
        GameState state;

        public GameForm()
        {
            using (Graphics g = CreateGraphics())
                scale = g.DpiX / 96f;
            int topH = S(64);
            int bottomH = S(30);
            int minClientW = S(840);

            // Beginformaat: zo groot mogelijk tot 30 px per vakje, maar passend op het scherm.
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int fitH = (wa.Height - S(60) - topH - bottomH) / Rows;
            int fitW = (wa.Width - S(40)) / Cols;
            cell = Math.Max(S(12), Math.Min(S(30), Math.Min(fitH, fitW)));

            Text = "Trein Snake";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = NsBlue;
            KeyPreview = true;
            Icon = MakeIcon();

            int boardW = Math.Max(Cols * cell, minClientW);
            int boardH = Rows * cell;
            ClientSize = new Size(boardW, topH + boardH + bottomH);
            // Kleiner dan dit past de bovenbalk niet meer.
            MinimumSize = new Size(Width - ClientSize.Width + minClientW,
                                   Height - ClientSize.Height + topH + bottomH + Rows * S(12));

            // --- Speelveld (als eerste toegevoegd, zodat Dock.Fill de restruimte krijgt) ---
            board = new BoardPanel();
            board.Dock = DockStyle.Fill;
            board.BackColor = MarginColor;
            board.Paint += OnBoardPaint;
            Controls.Add(board);

            // --- Bovenbalk -------------------------------------------------
            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = topH;
            top.Width = boardW;
            top.BackColor = NsBlue;
            Controls.Add(top);

            lblTime = MakeLabel("Tijd: 00:00", S(14), S(18), S(150));
            lblLogos = MakeLabel("Logo's: 0", S(168), S(18), S(150));
            top.Controls.Add(lblTime);
            top.Controls.Add(lblLogos);

            lblSpeed = new Label();
            lblSpeed.ForeColor = NsYellow;
            lblSpeed.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblSpeed.AutoSize = false;
            lblSpeed.SetBounds(S(330), S(6), S(220), S(18));
            top.Controls.Add(lblSpeed);

            speedBar = new TrackBar();
            speedBar.Minimum = 1;
            speedBar.Maximum = 10;
            speedBar.Value = 4;
            speedBar.TickStyle = TickStyle.BottomRight;
            speedBar.TickFrequency = 1;
            speedBar.LargeChange = 1;
            speedBar.AutoSize = false;
            speedBar.BackColor = NsBlue;
            speedBar.SetBounds(S(324), S(24), S(230), S(34));
            speedBar.ValueChanged += delegate { ApplySpeed(); };
            top.Controls.Add(speedBar);

            btnNew = new Button();
            btnNew.Text = "Nieuw spel";
            btnNew.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnNew.FlatStyle = FlatStyle.Flat;
            btnNew.FlatAppearance.BorderSize = 0;
            btnNew.BackColor = NsYellow;
            btnNew.ForeColor = NsBlue;
            btnNew.SetBounds(boardW - S(130), S(16), S(116), S(32));
            btnNew.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnNew.TabStop = false;
            btnNew.Click += delegate { ResetGame(); ActiveControl = null; };
            top.Controls.Add(btnNew);

            btnMusic = new Button();
            btnMusic.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnMusic.FlatStyle = FlatStyle.Flat;
            btnMusic.FlatAppearance.BorderColor = NsYellow;
            btnMusic.FlatAppearance.BorderSize = 2;
            btnMusic.BackColor = NsBlue;
            btnMusic.ForeColor = NsYellow;
            btnMusic.SetBounds(boardW - S(130) - S(140), S(16), S(128), S(32));
            btnMusic.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnMusic.TabStop = false;
            btnMusic.Click += delegate { ToggleMusic(); ActiveControl = null; };
            top.Controls.Add(btnMusic);

            // --- Onderbalk met uitleg ----------------------------------------
            Label hint = new Label();
            hint.Text = "Pijltjes / WASD: sturen    ·    Spatie: pauze    ·    Enter: nieuw spel    ·    M: muziek";
            hint.ForeColor = Color.White;
            hint.Font = new Font("Segoe UI", 9f);
            hint.TextAlign = ContentAlignment.MiddleCenter;
            hint.Dock = DockStyle.Bottom;
            hint.Height = bottomH;
            Controls.Add(hint);

            FormClosed += delegate { music.Dispose(); };
            Shown += delegate { SetMusic(true); };

            gameTimer.Tick += delegate { Step(); };
            clockTimer.Interval = 200;
            clockTimer.Tick += delegate { UpdateLabels(); };
            clockTimer.Start();

            ApplySpeed();
            ResetGame();
        }

        int S(float v) { return (int)Math.Round(v * scale); }

        Label MakeLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = Color.White;
            l.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            l.AutoSize = false;
            l.SetBounds(x, y, w, S(30));
            return l;
        }

        // ================================================================
        //  Spellogica
        // ================================================================

        void ResetGame()
        {
            gameTimer.Stop();
            clock.Reset();
            train.Clear();
            pendingDirs.Clear();
            int y = Rows / 2;
            for (int i = 0; i < StartLength; i++)
                train.Add(new Point(6 - i, y));
            dir = new Point(1, 0);
            eaten = 0;
            PlaceLogo();
            state = GameState.Ready;
            UpdateLabels();
            board.Invalidate();
        }

        /// <summary>Snelheid komt alleen van de slider: het spel versnelt nooit vanzelf.</summary>
        void ApplySpeed()
        {
            int s = speedBar.Value;
            gameTimer.Interval = 300 - (s - 1) * 27;   // 1 = 300 ms per stap, 10 = 57 ms
            lblSpeed.Text = "Snelheid: " + s + " / 10";
        }

        bool PlaceLogo()
        {
            var free = new List<Point>();
            var occupied = new HashSet<Point>(train);
            for (int x = 0; x < Cols; x++)
                for (int y = 0; y < Rows; y++)
                {
                    Point p = new Point(x, y);
                    if (!occupied.Contains(p)) free.Add(p);
                }
            if (free.Count == 0) return false;
            logo = free[rng.Next(free.Count)];
            return true;
        }

        void Step()
        {
            if (state != GameState.Running) return;

            if (pendingDirs.Count > 0)
                dir = pendingDirs.Dequeue();

            Point head = train[0];
            Point next = new Point(head.X + dir.X, head.Y + dir.Y);

            if (next.X < 0 || next.Y < 0 || next.X >= Cols || next.Y >= Rows)
            {
                EndGame(GameState.Over);
                return;
            }

            bool eating = next == logo;
            // Het laatste wagonnetje schuift op, tenzij de trein groeit.
            int checkCount = eating ? train.Count : train.Count - 1;
            for (int i = 0; i < checkCount; i++)
            {
                if (train[i] == next)
                {
                    EndGame(GameState.Over);
                    return;
                }
            }

            train.Insert(0, next);
            if (eating)
            {
                eaten++;
                if (!PlaceLogo())
                {
                    EndGame(GameState.Won);
                    return;
                }
            }
            else
            {
                train.RemoveAt(train.Count - 1);
            }

            UpdateLabels();
            board.Invalidate();
        }

        void EndGame(GameState endState)
        {
            gameTimer.Stop();
            clock.Stop();
            state = endState;
            UpdateLabels();
            board.Invalidate();
        }

        void Steer(int dx, int dy)
        {
            if (state == GameState.Over || state == GameState.Won) return;

            Point last = pendingDirs.Count > 0 ? LastPending() : dir;
            Point wanted = new Point(dx, dy);
            bool reverse = wanted.X == -last.X && wanted.Y == -last.Y;
            if (reverse) return;
            if (wanted != last && pendingDirs.Count < 2) pendingDirs.Enqueue(wanted);

            // Elke pijl (behalve achteruit) laat de trein vertrekken, ook die in de huidige rijrichting.
            if (state == GameState.Ready)
            {
                state = GameState.Running;
                clock.Start();
                gameTimer.Start();
                board.Invalidate();
            }
        }

        Point LastPending()
        {
            Point p = dir;
            foreach (Point q in pendingDirs) p = q;
            return p;
        }

        void TogglePause()
        {
            if (state == GameState.Running)
            {
                state = GameState.Paused;
                gameTimer.Stop();
                clock.Stop();
            }
            else if (state == GameState.Paused)
            {
                state = GameState.Running;
                clock.Start();
                gameTimer.Start();
            }
            UpdateLabels();
            board.Invalidate();
        }

        void UpdateLabels()
        {
            lblTime.Text = "Tijd: " + FormatTime(clock.Elapsed);
            lblLogos.Text = "Logo's: " + eaten;
        }

        static string FormatTime(TimeSpan t)
        {
            return string.Format("{0:00}:{1:00}", (int)t.TotalMinutes, t.Seconds);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Up:
                case Keys.W:
                    Steer(0, -1); return true;
                case Keys.Down:
                case Keys.S:
                    Steer(0, 1); return true;
                case Keys.Left:
                case Keys.A:
                    Steer(-1, 0); return true;
                case Keys.Right:
                case Keys.D:
                    Steer(1, 0); return true;
                case Keys.Space:
                case Keys.P:
                    TogglePause(); return true;
                case Keys.Enter:
                case Keys.R:
                case Keys.F2:
                    ResetGame(); return true;
                case Keys.M:
                    ToggleMusic(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ToggleMusic()
        {
            SetMusic(!music.IsPlaying);
        }

        void SetMusic(bool on)
        {
            try
            {
                if (on) music.Play();
                else music.Stop();
            }
            catch (Exception)
            {
                // Geen geluidsapparaat o.i.d.: gewoon zonder muziek verder spelen.
            }
            btnMusic.Text = music.IsPlaying ? "♪ Muziek: aan" : "♪ Muziek: uit";
        }

        // ================================================================
        //  Tekenen
        // ================================================================

        void OnBoardPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(MarginColor);

            // Het veld schaalt mee met het venster en blijft gecentreerd.
            int cw = board.ClientSize.Width, ch = board.ClientSize.Height;
            cell = Math.Min(cw / Cols, ch / Rows);
            if (cell < 4) return;   // bijv. geminimaliseerd
            int fieldW = Cols * cell, fieldH = Rows * cell;
            int ox = (cw - fieldW) / 2, oy = (ch - fieldH) / 2;

            g.TranslateTransform(ox, oy);
            using (Brush b = new SolidBrush(FieldColor))
                g.FillRectangle(b, 0, 0, fieldW, fieldH);

            using (Pen gridPen = new Pen(GridColor, 1f))
            {
                for (int x = 1; x < Cols; x++)
                    g.DrawLine(gridPen, x * cell, 0, x * cell, fieldH);
                for (int y = 1; y < Rows; y++)
                    g.DrawLine(gridPen, 0, y * cell, fieldW, y * cell);
            }

            DrawLogo(g, CellCenter(logo), cell * 0.86f);
            DrawTrain(g);
            g.ResetTransform();

            DrawOverlay(g, new Rectangle(ox, oy, fieldW, fieldH));
        }

        PointF CellCenter(Point p)
        {
            return new PointF(p.X * cell + cell / 2f, p.Y * cell + cell / 2f);
        }

        void DrawTrain(Graphics g)
        {
            // Koppelingen tussen de wagons
            using (Pen coupling = new Pen(Color.FromArgb(70, 70, 80), cell * 0.16f))
            {
                for (int i = 1; i < train.Count; i++)
                    g.DrawLine(coupling, CellCenter(train[i]), CellCenter(train[i - 1]));
            }

            // Wagons van achter naar voren, zodat de locomotief bovenop ligt.
            for (int i = train.Count - 1; i >= 0; i--)
            {
                Point facing;
                if (i == 0) facing = dir;
                else facing = new Point(train[i - 1].X - train[i].X, train[i - 1].Y - train[i].Y);

                float angle = (float)(Math.Atan2(facing.Y, facing.X) * 180.0 / Math.PI);
                PointF c = CellCenter(train[i]);

                GraphicsState saved = g.Save();
                g.TranslateTransform(c.X, c.Y);
                g.RotateTransform(angle);
                if (i == 0) DrawLocomotive(g);
                else DrawCarriage(g);
                g.Restore(saved);
            }
        }

        /// <summary>Wagon, getekend rond (0,0) en rijdend naar +x.</summary>
        void DrawCarriage(Graphics g)
        {
            float L = cell * 0.86f;
            float W = cell * 0.74f;
            RectangleF body = new RectangleF(-L / 2, -W / 2, L, W);

            using (GraphicsPath path = RoundedRect(body, W * 0.22f))
            {
                using (Brush b = new SolidBrush(NsYellow)) g.FillPath(b, path);

                // Blauwe band onderaan
                Region oldClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (Brush b = new SolidBrush(NsBlue))
                    g.FillRectangle(b, -L / 2, W * 0.18f, L, W * 0.16f);
                g.Clip = oldClip;

                using (Pen p = new Pen(NsYellowDark, Math.Max(1f, cell * 0.04f))) g.DrawPath(p, path);
            }

            // Ramen
            using (Brush b = new SolidBrush(WindowColor))
            {
                float wy = -W * 0.30f, wh = W * 0.34f, ww = L * 0.30f;
                FillRounded(g, b, new RectangleF(-L * 0.38f, wy, ww, wh), wh * 0.25f);
                FillRounded(g, b, new RectangleF(L * 0.08f, wy, ww, wh), wh * 0.25f);
            }
        }

        /// <summary>Locomotief met blauwe neus, getekend rond (0,0) en rijdend naar +x.</summary>
        void DrawLocomotive(Graphics g)
        {
            float L = cell * 0.92f;
            float W = cell * 0.80f;
            RectangleF body = new RectangleF(-L / 2, -W / 2, L, W);

            using (GraphicsPath path = new GraphicsPath())
            {
                // Achterkant recht-afgerond, voorkant extra rond (neus).
                float rBack = W * 0.18f;
                float rFront = W * 0.48f;
                path.AddArc(body.Left, body.Top, rBack * 2, rBack * 2, 180, 90);
                path.AddArc(body.Right - rFront * 2, body.Top, rFront * 2, rFront * 2, 270, 90);
                path.AddArc(body.Right - rFront * 2, body.Bottom - rFront * 2, rFront * 2, rFront * 2, 0, 90);
                path.AddArc(body.Left, body.Bottom - rBack * 2, rBack * 2, rBack * 2, 90, 90);
                path.CloseFigure();

                using (Brush b = new SolidBrush(NsYellow)) g.FillPath(b, path);

                Region oldClip = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (Brush b = new SolidBrush(NsBlue))
                {
                    g.FillRectangle(b, L * 0.12f, -W / 2, L, W);          // blauwe neus
                    g.FillRectangle(b, -L / 2, W * 0.18f, L, W * 0.16f);   // blauwe band
                }
                g.Clip = oldClip;

                using (Pen p = new Pen(NsYellowDark, Math.Max(1f, cell * 0.04f))) g.DrawPath(p, path);
            }

            // Voorruit (licht, zodat hij afsteekt tegen de blauwe neus)
            using (Brush b = new SolidBrush(Color.FromArgb(160, 200, 240)))
                FillRounded(g, b, new RectangleF(L * 0.17f, -W * 0.30f, L * 0.13f, W * 0.60f), L * 0.04f);

            using (Brush b = new SolidBrush(WindowColor))
            {
                // Zijraam cabine
                FillRounded(g, b, new RectangleF(-L * 0.34f, -W * 0.30f, L * 0.36f, W * 0.34f), W * 0.08f);
            }

            // Koplampen
            using (Brush b = new SolidBrush(Color.FromArgb(255, 250, 215)))
            {
                float d = cell * 0.12f;
                g.FillEllipse(b, L * 0.36f, -W * 0.30f, d, d);
                g.FillEllipse(b, L * 0.36f, W * 0.30f - d, d, d);
            }
        }

        /// <summary>Gestileerd NS-achtig logo: geel bordje met twee tegengestelde pijlen.</summary>
        void DrawLogo(Graphics g, PointF c, float size)
        {
            RectangleF r = new RectangleF(c.X - size / 2, c.Y - size / 2, size, size);
            using (Brush shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                FillRounded(g, shadow, new RectangleF(r.X + size * 0.05f, r.Y + size * 0.07f, size, size), size * 0.22f);
            using (Brush b = new SolidBrush(NsYellow))
                FillRounded(g, b, r, size * 0.22f);

            float s = size;
            float t = s * 0.10f;   // lijndikte
            using (Pen p = new Pen(NsBlue, t))
            using (Brush blue = new SolidBrush(NsBlue))
            {
                p.StartCap = LineCap.Flat;
                p.EndCap = LineCap.Flat;
                p.LineJoin = LineJoin.Round;

                float x1 = c.X - s * 0.30f, x2 = c.X + s * 0.30f;
                float yTop = c.Y - s * 0.17f, yBot = c.Y + s * 0.17f;
                float head = s * 0.16f;

                // Bovenste pijl naar rechts, onderste pijl naar links, verbonden door een schuine lijn.
                g.DrawLine(p, x1 + s * 0.08f, yTop, x2 - head, yTop);
                g.DrawLine(p, x1 + head, yBot, x2 - s * 0.08f, yBot);
                g.DrawLine(p, x1 + s * 0.08f, yTop, x2 - s * 0.08f, yBot);

                g.FillPolygon(blue, new PointF[] {
                    new PointF(x2, yTop), new PointF(x2 - head, yTop - head * 0.75f), new PointF(x2 - head, yTop + head * 0.75f) });
                g.FillPolygon(blue, new PointF[] {
                    new PointF(x1, yBot), new PointF(x1 + head, yBot - head * 0.75f), new PointF(x1 + head, yBot + head * 0.75f) });
            }
        }

        void DrawOverlay(Graphics g, Rectangle field)
        {
            string title, sub;
            switch (state)
            {
                case GameState.Ready:
                    title = "Instappen!";
                    sub = "Druk op een pijltjestoets om te vertrekken";
                    break;
                case GameState.Paused:
                    title = "Gepauzeerd";
                    sub = "Druk op spatie om verder te rijden";
                    break;
                case GameState.Over:
                    title = "Botsing!";
                    sub = eaten + " logo's in " + FormatTime(clock.Elapsed) + "   ·   Enter = nieuw spel";
                    break;
                case GameState.Won:
                    title = "Het hele veld is trein!";
                    sub = eaten + " logo's in " + FormatTime(clock.Elapsed) + "   ·   Enter = nieuw spel";
                    break;
                default:
                    return;
            }

            // Alles schaalt mee met de vakjesgrootte, dus ook met het venster.
            float w = cell * 17f, h = cell * 4.2f;
            // In het bovenste deel, zodat de trein (die in het midden start) zichtbaar blijft.
            RectangleF box = new RectangleF(field.X + (field.Width - w) / 2, field.Y + field.Height * 0.12f, w, h);
            using (Brush b = new SolidBrush(Color.FromArgb(235, NsBlue)))
                FillRounded(g, b, box, cell * 0.55f);

            using (Font fTitle = new Font("Segoe UI", cell * 1.05f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font fSub = new Font("Segoe UI", cell * 0.55f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Brush yellow = new SolidBrush(NsYellow))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(title, fTitle, yellow, new RectangleF(box.X, box.Y + h * 0.06f, box.Width, h * 0.52f), sf);
                g.DrawString(sub, fSub, Brushes.White, new RectangleF(box.X, box.Y + h * 0.56f, box.Width, h * 0.36f), sf);
            }
        }

        // ================================================================
        //  Hulpjes
        // ================================================================

        static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        static void FillRounded(Graphics g, Brush b, RectangleF r, float radius)
        {
            using (GraphicsPath path = RoundedRect(r, radius)) g.FillPath(b, path);
        }

        Icon MakeIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    DrawLogo(g, new PointF(16, 16), 30);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
