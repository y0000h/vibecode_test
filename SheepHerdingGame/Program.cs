using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace SheepHerdingGame
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    // 2.1. Classes - MainForm
    public class MainForm : Form
    {
        private GameManager gameManager;
        private System.Windows.Forms.Timer gameTimer;

        public MainForm()
        {
            // UI Initialization
            this.Text = "양몰이 게임 (Sheep Herding Game)";
            this.ClientSize = new Size(800, 600);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.DoubleBuffered = true; // Prevent flickering

            // Initialize Game Manager
            gameManager = new GameManager(this.ClientSize);

            // Initialize Timer
            gameTimer = new System.Windows.Forms.Timer();
            gameTimer.Interval = 16; // Approx 60 FPS
            gameTimer.Tick += (s, e) => gameManager.UpdateGameLoop(this);
            gameTimer.Start();

            // Start Game
            gameManager.StartGame();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Draw Background
            g.Clear(Color.FromArgb(30, 30, 30)); // Dark Gray/Black

            // Render Game Objects
            gameManager.Render(g);

            // Render HUD
            DrawHUD(g);
        }

        private void DrawHUD(Graphics g)
        {
            string hudText = $"Level: {gameManager.CurrentLevel} | Target: {gameManager.TargetCount} | Live: {gameManager.ScoreCount} | Death: {gameManager.DeadCount}";
            using (Font font = new Font("Arial", 14, FontStyle.Bold))
            {
                SizeF size = g.MeasureString(hudText, font);
                g.DrawString(hudText, font, Brushes.White, (this.ClientSize.Width - size.Width) / 2, 10);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            gameManager.HandleInput(e.Location);
        }

        public void StopGameLoop()
        {
            gameTimer.Stop();
        }

        public void StartGameLoop()
        {
            gameTimer.Start();
        }
    }

    // 2.1. Classes - GameManager
    public class GameManager
    {
        public int CurrentLevel { get; private set; }
        public int TargetCount { get; private set; }
        public int ScoreCount { get; private set; }
        public int DeadCount { get; private set; }

        private Size gameSize;
        private List<Entity> entities;
        private TargetZone targetZone = null!;
        private Random random = new Random();

        private const int TotalSheepBase = 2;
        private const int MaxSheep = 10;
        private const int MaxWolves = 5;

        private float wolfSpeedBonus = 0f;

        public GameManager(Size size)
        {
            this.gameSize = size;
            this.entities = new List<Entity>();
        }

        public void StartGame()
        {
            CurrentLevel = 1;
            wolfSpeedBonus = 0f;
            StartLevel();
        }

        private void StartLevel()
        {
            entities.Clear();
            DeadCount = 0;
            ScoreCount = 0;

            // Calculate Total Sheep
            // Level 1: 2 Sheep. Level increases -> +1 Sheep.
            // Formula: Base + (Level - 1). Max 10.
            int totalSheep = Math.Min(TotalSheepBase + (CurrentLevel - 1), MaxSheep);

            // Calculate Target Count
            TargetCount = (int)Math.Ceiling(totalSheep * 0.7);

            // Init Target Zone
            InitTargetZone();

            // Spawn Sheep
            for (int i = 0; i < totalSheep; i++)
            {
                SpawnSheep();
            }

            // Spawn Wolves
            // Level 1-4: 0. Level 5+: 1 + (Level - 5). Max 5.
            int wolfCount = 0;
            if (CurrentLevel >= 5)
            {
                wolfCount = Math.Min(1 + (CurrentLevel - 5), MaxWolves);
            }

            // Speed increase logic
            float currentWolfSpeed = 2.0f; // Base speed
             if (CurrentLevel > 9)
            {
                 wolfSpeedBonus = (CurrentLevel - 9) * 0.1f;
            }
            else
            {
                wolfSpeedBonus = 0f;
            }

            for (int i = 0; i < wolfCount; i++)
            {
                SpawnWolf(currentWolfSpeed + wolfSpeedBonus);
            }
        }

        public void LoadNextLevel()
        {
            CurrentLevel++;
            StartLevel();
        }

        public void RestartLevel()
        {
            StartLevel();
        }

        public void UpdateGameLoop(MainForm form)
        {
            // Update logic
            ScoreCount = 0; // Recalculate score

            // Use a reverse loop or separate list to allow removal
            for (int i = entities.Count - 1; i >= 0; i--)
            {
                var entity = entities[i];
                if (entity.IsDead) continue;

                entity.Move(gameSize, targetZone, entities);

                if (entity is Sheep sheep)
                {
                    // Update Score
                    if (IsInsideZone(sheep.Position, targetZone))
                    {
                        if (!sheep.IsInZone) sheep.IsInZone = true;
                        ScoreCount++;
                    }
                    else if (sheep.IsInZone)
                    {
                        // Even if strictly center is out, if IsInZone flag is set, count it?
                        // Logic in Sheep.Move keeps it in.
                        // IsInsideZone checks strictly center.
                        // If Sheep.Move constrained it correctly, center might be slightly on edge but inside logic.
                        // Let's rely on Sheep.IsInZone for persistent score?
                        // "현재 TargetZone 안에 있는 양의 수." -> Usually means physical presence.
                        // But if we force them to stay in, they are effectively in.
                        ScoreCount++;
                    }
                }
                else if (entity is Wolf wolf)
                {
                    // Check collision with Sheep
                    foreach (var other in entities)
                    {
                        if (!other.IsDead && other is Sheep s && IsColliding(wolf, s))
                        {
                            s.IsDead = true; // Mark as dead
                            DeadCount++;
                        }
                    }
                }
            }

            entities.RemoveAll(e => e.IsDead);

            // Check Game Rules
            int totalSheepStart = Math.Min(TotalSheepBase + (CurrentLevel - 1), MaxSheep);

            // Win Condition
            if (ScoreCount >= TargetCount)
            {
                form.StopGameLoop();
                form.Refresh();
                MessageBox.Show($"Level {CurrentLevel} Clear!", "레벨 클리어", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadNextLevel();
                form.StartGameLoop();
                return;
            }

            // Loss Condition
            if (DeadCount >= totalSheepStart * 0.3)
            {
                form.StopGameLoop();
                form.Refresh();
                if (MessageBox.Show("Game Over! Try again?", "게임 패배", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    RestartLevel();
                    form.StartGameLoop();
                }
                else
                {
                   RestartLevel();
                   form.StartGameLoop();
                }
                return;
            }

            form.Invalidate(); // Request redraw
        }

        public void Render(Graphics g)
        {
            targetZone.Render(g);
            foreach (var entity in entities)
            {
                entity.Render(g);
            }
        }

        public void HandleInput(Point clickPos)
        {
            foreach (var entity in entities)
            {
                float dist = Distance(entity.Position, clickPos);

                if (dist <= entity.Radius)
                {
                    // Direct Click
                    if (entity is Sheep s) s.Flee(clickPos, true);
                    if (entity is Wolf w) w.Flee(clickPos, true);
                }
                else if (dist <= entity.Radius * 2)
                {
                    // Near Click
                     if (entity is Sheep s) s.Flee(clickPos, false);
                     if (entity is Wolf w) w.Flee(clickPos, false);
                }
            }
        }

        private void SpawnSheep()
        {
            PointF pos;
            do
            {
                pos = new PointF(random.Next(20, gameSize.Width - 20), random.Next(20, gameSize.Height - 20));
            } while (IsInsideZone(pos, targetZone));

            entities.Add(new Sheep(pos));
        }

        private void SpawnWolf(float speed)
        {
            PointF pos;
            do
            {
                pos = new PointF(random.Next(20, gameSize.Width - 20), random.Next(20, gameSize.Height - 20));
            } while (IsInsideZone(pos, targetZone));

            var wolf = new Wolf(pos);
            wolf.BaseSpeed = speed;
            entities.Add(wolf);
        }

        private void InitTargetZone()
        {
            float minDim = Math.Min(gameSize.Width, gameSize.Height);
            float minPct, maxPct;

            if (CurrentLevel <= 10)
            {
                minPct = 0.15f; maxPct = 0.20f;
            }
            else
            {
                minPct = 0.10f; maxPct = 0.15f;
            }

            float radius = minDim * (float)(minPct + random.NextDouble() * (maxPct - minPct));

            float x = random.Next((int)radius, gameSize.Width - (int)radius);
            float y = random.Next((int)radius, gameSize.Height - (int)radius);

            targetZone = new TargetZone(new PointF(x, y), radius);
        }

        // Helper Methods
        private bool IsColliding(Entity a, Entity b)
        {
            return Distance(a.Position, b.Position) < (a.Radius + b.Radius);
        }

        private bool IsInsideZone(PointF p, TargetZone zone)
        {
            return Distance(p, zone.Position) < zone.Radius;
        }

        private float Distance(PointF a, PointF b)
        {
            return (float)Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        }

        private float Distance(PointF a, Point b)
        {
             return (float)Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        }
    }

    // 2.1. Classes - Entity
    public abstract class Entity
    {
        public PointF Position { get; set; }
        public PointF Velocity { get; set; }
        public float Radius { get; set; } = 15f;
        public Color Color { get; set; }
        public bool IsFleeing { get; protected set; }
        public bool IsDead { get; set; } = false;

        public float BaseSpeed { get; set; } = 1.0f;
        protected int FleeTimer = 0;
        protected const int FleeDuration = 60; // 1 sec at 60fps

        public Entity(PointF pos)
        {
            Position = pos;
            // Random initial velocity
            Random r = new Random(Guid.NewGuid().GetHashCode());
            double angle = r.NextDouble() * 2 * Math.PI;
            Velocity = new PointF((float)Math.Cos(angle), (float)Math.Sin(angle));
        }

        public virtual void Move(Size bounds, TargetZone zone, List<Entity> entities)
        {
            // Apply Velocity
            float speedMultiplier = IsFleeing ? 2.0f : 1.0f;

            // Normalize velocity to BaseSpeed * Multiplier
            float currentSpeed = (float)Math.Sqrt(Velocity.X * Velocity.X + Velocity.Y * Velocity.Y);
            if (currentSpeed > 0)
            {
                Position = new PointF(
                    Position.X + (Velocity.X / currentSpeed) * BaseSpeed * speedMultiplier,
                    Position.Y + (Velocity.Y / currentSpeed) * BaseSpeed * speedMultiplier
                );
            }

            // Screen Boundary Bounce
            if (Position.X - Radius < 0 || Position.X + Radius > bounds.Width)
            {
                Velocity = new PointF(-Velocity.X, Velocity.Y);
                // Clamp
                Position = new PointF(Math.Max(Radius, Math.Min(bounds.Width - Radius, Position.X)), Position.Y);
            }
            if (Position.Y - Radius < 0 || Position.Y + Radius > bounds.Height)
            {
                Velocity = new PointF(Velocity.X, -Velocity.Y);
                // Clamp
                Position = new PointF(Position.X, Math.Max(Radius, Math.Min(bounds.Height - Radius, Position.Y)));
            }

            // Flee Timer
            if (IsFleeing)
            {
                FleeTimer--;
                if (FleeTimer <= 0) ResetSpeed();
            }
        }

        public void Flee(Point clickPosition, bool isDirectHit)
        {
            IsFleeing = true;
            FleeTimer = FleeDuration;

            if (isDirectHit)
            {
                // Random Direction
                Random r = new Random();
                double angle = r.NextDouble() * 2 * Math.PI;
                Velocity = new PointF((float)Math.Cos(angle) * BaseSpeed * 2, (float)Math.Sin(angle) * BaseSpeed * 2);
            }
            else
            {
                // Opposite to click
                float dx = Position.X - clickPosition.X;
                float dy = Position.Y - clickPosition.Y;

                // If dx, dy is 0 (exact overlap), random
                if (Math.Abs(dx) < 0.1 && Math.Abs(dy) < 0.1)
                {
                    Random r = new Random();
                    double angle = r.NextDouble() * 2 * Math.PI;
                    Velocity = new PointF((float)Math.Cos(angle), (float)Math.Sin(angle));
                }
                else
                {
                    Velocity = new PointF(dx, dy);
                }
            }
        }

        public void ResetSpeed()
        {
            IsFleeing = false;
        }

        public virtual void Render(Graphics g)
        {
            using (Brush b = new SolidBrush(Color))
            {
                g.FillEllipse(b, Position.X - Radius, Position.Y - Radius, Radius * 2, Radius * 2);
            }
        }
    }

    // 2.1. Classes - Sheep
    public class Sheep : Entity
    {
        public bool IsInZone { get; set; } = false;

        public Sheep(PointF pos) : base(pos)
        {
            Color = Color.Blue;
            BaseSpeed = 2.0f;
        }

        public override void Move(Size bounds, TargetZone zone, List<Entity> entities)
        {
            base.Move(bounds, zone, entities);

            // Check if entered zone
            float dist = (float)Math.Sqrt(Math.Pow(Position.X - zone.Position.X, 2) + Math.Pow(Position.Y - zone.Position.Y, 2));
            if (dist <= zone.Radius)
            {
                IsInZone = true;
            }

            // Special Logic: TargetZone Constraint
            if (IsInZone)
            {
                // If moving out of zone, bounce back
                if (dist > zone.Radius)
                {
                    // Bounce off zone boundary
                    float nx = Position.X - zone.Position.X;
                    float ny = Position.Y - zone.Position.Y;
                    float len = (float)Math.Sqrt(nx*nx + ny*ny);
                    if (len > 0) { nx /= len; ny /= len; }

                    // Reflect velocity: V_new = V - 2(V . N)N
                    float dot = Velocity.X * nx + Velocity.Y * ny;
                    if (dot > 0) // Only reflect if moving outwards
                    {
                        Velocity = new PointF(Velocity.X - 2 * dot * nx, Velocity.Y - 2 * dot * ny);
                    }

                    // Clamp position to edge of zone
                    Position = new PointF(zone.Position.X + nx * (zone.Radius - 1f), zone.Position.Y + ny * (zone.Radius - 1f));
                }
            }
        }

        public override void Render(Graphics g)
        {
            base.Render(g);
             using (Font f = new Font("Arial", 8))
             {
                 SizeF s = g.MeasureString("양", f);
                 g.DrawString("양", f, Brushes.White, Position.X - s.Width/2, Position.Y - s.Height/2);
             }
        }
    }

    // 2.1. Classes - Wolf
    public class Wolf : Entity
    {
        public Wolf(PointF pos) : base(pos)
        {
            Color = Color.Red;
            BaseSpeed = 2.5f;
        }

        public override void Move(Size bounds, TargetZone zone, List<Entity> entities)
        {
            base.Move(bounds, zone, entities);

            // Wolf Logic: Cannot enter TargetZone
            float dist = (float)Math.Sqrt(Math.Pow(Position.X - zone.Position.X, 2) + Math.Pow(Position.Y - zone.Position.Y, 2));
            if (dist < zone.Radius + Radius) // Collision with zone
            {
                // Bounce off zone boundary (External)
                float nx = Position.X - zone.Position.X;
                float ny = Position.Y - zone.Position.Y;
                float len = (float)Math.Sqrt(nx*nx + ny*ny);
                if (len > 0) { nx /= len; ny /= len; }

                // Move out
                Position = new PointF(zone.Position.X + nx * (zone.Radius + Radius + 1), zone.Position.Y + ny * (zone.Radius + Radius + 1));

                 // Reflect
                float dot = Velocity.X * nx + Velocity.Y * ny;
                // Only reflect if moving towards zone (dot < 0)
                if (dot < 0)
                {
                     Velocity = new PointF(Velocity.X - 2 * dot * nx, Velocity.Y - 2 * dot * ny);
                }
            }
        }

        public override void Render(Graphics g)
        {
            base.Render(g);
            using (Font f = new Font("Arial", 8))
            {
                SizeF s = g.MeasureString("늑대", f);
                g.DrawString("늑대", f, Brushes.White, Position.X - s.Width/2, Position.Y - s.Height/2);
            }
        }
    }

    // 2.1. Classes - TargetZone
    public class TargetZone
    {
        public PointF Position { get; private set; }
        public float Radius { get; private set; }

        public TargetZone(PointF pos, float r)
        {
            Position = pos;
            Radius = r;
        }

        public void Render(Graphics g)
        {
            using (Brush b = new SolidBrush(Color.FromArgb(100, 0, 255, 0))) // Semi-transparent Green
            {
                g.FillEllipse(b, Position.X - Radius, Position.Y - Radius, Radius * 2, Radius * 2);
            }
            using (Pen p = new Pen(Color.Green, 2))
            {
                g.DrawEllipse(p, Position.X - Radius, Position.Y - Radius, Radius * 2, Radius * 2);
            }
            using (Font f = new Font("Arial", 10, FontStyle.Bold))
            {
                SizeF s = g.MeasureString("목표 구역", f);
                g.DrawString("목표 구역", f, Brushes.White, Position.X - s.Width/2, Position.Y - s.Height/2);
            }
        }
    }
}
