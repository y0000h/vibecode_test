using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace SheepHerdingGame
{
    public static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    // 1. MainForm: UI Rendering and Input
    public class MainForm : Form
    {
        private GameManager _gameManager;
        private System.Windows.Forms.Timer _gameLoopTimer;

        public MainForm()
        {
            this.Text = "Sheep Herding Game (FDS v1.0.0)";
            this.ClientSize = new Size(800, 600);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.DoubleBuffered = true; // Prevent flickering

            _gameManager = new GameManager(this.ClientSize);
            _gameManager.StartGame();

            _gameLoopTimer = new System.Windows.Forms.Timer();
            _gameLoopTimer.Interval = 16; // ~60 FPS
            _gameLoopTimer.Tick += (s, e) =>
            {
                _gameManager.UpdateGameLoop();
                this.Invalidate(); // Trigger redraw
            };
            _gameLoopTimer.Start();

            this.MouseDown += OnMouseDown;
            this.Paint += OnPaint;
        }

        private void OnMouseDown(object? sender, MouseEventArgs e)
        {
            _gameManager.HandleInput(e.Location);
        }

        private void OnPaint(object? sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Draw Background
            e.Graphics.Clear(Color.FromArgb(30, 30, 30)); // Dark Gray/Black

            // Draw Game Objects
            _gameManager.Render(e.Graphics);

            // Draw HUD
            DrawHUD(e.Graphics);
        }

        private void DrawHUD(Graphics g)
        {
            string hudText = $"Level: {_gameManager.CurrentLevel} | Target: {_gameManager.TargetCount} | Live: {_gameManager.ScoreCount} | Death: {_gameManager.DeadCount}";
            using (Font font = new Font("Arial", 14, FontStyle.Bold))
            {
                g.DrawString(hudText, font, Brushes.White, new PointF(10, 10));
            }
        }
    }

    // 2. GameManager: Game State and Loop Control
    public class GameManager
    {
        public int CurrentLevel { get; private set; }
        public int TargetCount { get; private set; }
        public int ScoreCount => _sheeps.Count(s => s.IsInZone);
        public int DeadCount { get; private set; }

        private Size _screenSize;
        private List<Sheep> _sheeps;
        private List<Wolf> _wolves;
        private TargetZone _targetZone;
        private Random _random = new Random();

        // Constants
        private const int MaxSheep = 10;
        private const int MaxWolves = 5;
        private const float BaseWolfSpeed = 2.0f;

        public GameManager(Size screenSize)
        {
            _screenSize = screenSize;
            _sheeps = new List<Sheep>();
            _wolves = new List<Wolf>();
            // Initialize with a dummy zone to avoid null warnings, will be overwritten in StartGame -> InitializeLevel
            _targetZone = new TargetZone(new PointF(screenSize.Width / 2, screenSize.Height / 2), 50);
        }

        public void StartGame()
        {
            CurrentLevel = 1;
            DeadCount = 0;
            InitializeLevel();
        }

        public void RestartLevel()
        {
             // Reset DeadCount for the current level attempt?
             // FDS says: "Game Over Condition: DeadCount >= TotalSheep * 0.3".
             // If we restart level, we should probably reset DeadCount to 0 for a fair retry,
             // but keep the level the same.
             DeadCount = 0;
             InitializeLevel();
        }

        public void LoadNextLevel()
        {
            CurrentLevel++;
            InitializeLevel();
        }

        private void InitializeLevel()
        {
            _sheeps.Clear();
            _wolves.Clear();

            // Init TargetZone
            // Level <= 10: 15-20% screen. Level > 10: 10-15%.
            // "Screen" usually refers to min dimension or area? Let's use min dimension for radius percentage.
            float minDim = Math.Min(_screenSize.Width, _screenSize.Height);
            float radiusPct = (CurrentLevel <= 10) ? (float)(0.15 + _random.NextDouble() * 0.05) : (float)(0.10 + _random.NextDouble() * 0.05);
            float zoneRadius = minDim * radiusPct;

            // Random position for zone, keeping it fully on screen
            float zoneX = (float)(zoneRadius + _random.NextDouble() * (_screenSize.Width - 2 * zoneRadius));
            float zoneY = (float)(zoneRadius + _random.NextDouble() * (_screenSize.Height - 2 * zoneRadius));
            _targetZone = new TargetZone(new PointF(zoneX, zoneY), zoneRadius);

            // Init Sheep
            // Start: 2, Level Up: +1, Max: 10.
            int sheepCount = Math.Min(2 + (CurrentLevel - 1), MaxSheep);
            for (int i = 0; i < sheepCount; i++)
            {
                SpawnSheep();
            }

            // Init Wolf
            // Level 1-4: 0. Level 5+: 1 start, +1 per level (Max 5).
            int wolfCount = 0;
            if (CurrentLevel >= 5)
            {
                wolfCount = Math.Min(1 + (CurrentLevel - 5), MaxWolves);
            }

            // Speed Increase: After 5 wolves (Max) reached (Level 9), next levels increase speed.
            // Level 9 has 5 wolves. Level 10 has 5 wolves + 0.1 speed, etc.
            // Formula: if wolfCount == MaxWolves and CurrentLevel > 9?
            // Actually "After 5 wolves (Max) to reach... level up movespeed 0.1 increase"
            // Let's assume Level 9 is the first level with 5 wolves. Level 10 starts getting speed boost.
            float speedBoost = 0f;
            if (CurrentLevel > 9)
            {
                speedBoost = (CurrentLevel - 9) * 0.1f;
            }

            for (int i = 0; i < wolfCount; i++)
            {
                SpawnWolf(BaseWolfSpeed + speedBoost);
            }

            // Target Count
            TargetCount = (int)Math.Ceiling(sheepCount * 0.7);
        }

        private void SpawnSheep()
        {
            // Position: Random not overlapping TargetZone.
            // FDS: "TargetZone and not overlapping random position"
            // Simple approach: Try random positions until one is outside.
            PointF pos;
            do
            {
                pos = new PointF((float)_random.NextDouble() * _screenSize.Width, (float)_random.NextDouble() * _screenSize.Height);
            } while (_targetZone.Contains(pos)); // Ensure center is not in zone initially? FDS doesn't strictly say center vs full body, but center is easier.

            _sheeps.Add(new Sheep(pos));
        }

        private void SpawnWolf(float speed)
        {
             // Spawn anywhere? FDS doesn't specify exclusion for spawn, but they can't enter target zone.
             // Best to spawn outside target zone to avoid instant stuck/glitch.
            PointF pos;
            do
            {
                pos = new PointF((float)_random.NextDouble() * _screenSize.Width, (float)_random.NextDouble() * _screenSize.Height);
            } while (_targetZone.Contains(pos));

            _wolves.Add(new Wolf(pos, speed));
        }

        public void HandleInput(Point clickPos)
        {
            // Check interaction for Sheeps
            foreach (var sheep in _sheeps)
            {
                sheep.CheckInteraction(clickPos);
            }
            // Check interaction for Wolves
            foreach (var wolf in _wolves)
            {
                wolf.CheckInteraction(clickPos);
            }
        }

        public void UpdateGameLoop()
        {
            // Move Entities
            foreach (var sheep in _sheeps)
            {
                sheep.Move(_screenSize, _targetZone);
                sheep.UpdateTimer();
            }

            foreach (var wolf in _wolves)
            {
                wolf.Move(_screenSize, _targetZone);
                wolf.UpdateTimer();
            }

            // Check Collisions (Wolf vs Sheep)
            for (int i = _sheeps.Count - 1; i >= 0; i--)
            {
                var sheep = _sheeps[i];
                foreach (var wolf in _wolves)
                {
                    if (IsColliding(sheep, wolf))
                    {
                        _sheeps.RemoveAt(i);
                        DeadCount++;
                        break; // Sheep dead, move to next sheep
                    }
                }
            }

            // Check Win/Loss
            CheckGameRules();
        }

        private bool IsColliding(Entity a, Entity b)
        {
            float dx = a.Position.X - b.Position.X;
            float dy = a.Position.Y - b.Position.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            return dist < (a.Radius + b.Radius);
        }

        private void CheckGameRules()
        {
            // Check Level Clear
            if (ScoreCount >= TargetCount)
            {
                // Pause not implemented in a complex way, just a MessageBox which blocks the thread (and timer)
                MessageBox.Show("Level Clear!", "Success", MessageBoxButtons.OK);
                LoadNextLevel();
            }
            // Check Game Over
            // Condition: DeadCount >= TotalSheep * 0.3
            // TotalSheep for this level needs to be tracked.
            // Calculation: The initial count.
            // We can infer initial count: _sheeps.Count + DeadCount.
            int totalSheep = _sheeps.Count + DeadCount;
            if (DeadCount >= totalSheep * 0.3 && totalSheep > 0)
            {
                MessageBox.Show("Game Over!", "Defeat", MessageBoxButtons.OK);
                RestartLevel();
            }
        }

        public void Render(Graphics g)
        {
            _targetZone.Render(g);
            foreach (var sheep in _sheeps) sheep.Render(g);
            foreach (var wolf in _wolves) wolf.Render(g);
        }
    }

    // 3. Entity (Base Class)
    public abstract class Entity
    {
        public PointF Position { get; set; }
        public PointF Velocity { get; set; }
        public float Radius { get; set; } = 15f;
        public Color Color { get; set; }
        public float MoveSpeed { get; set; }
        protected float BaseSpeed { get; set; }

        protected bool IsFleeing = false;
        private int _fleeTimer = 0; // Frames (60fps -> 60 frames = 1 sec)
        private const int FleeDuration = 60;

        public Entity(PointF startPos, Color color, float speed)
        {
            Position = startPos;
            Color = color;
            BaseSpeed = speed;
            MoveSpeed = speed;

            // Random initial velocity
            Random rnd = new Random();
            float angle = (float)(rnd.NextDouble() * Math.PI * 2);
            Velocity = new PointF((float)Math.Cos(angle) * MoveSpeed, (float)Math.Sin(angle) * MoveSpeed);
        }

        public virtual void Move(Size bounds, TargetZone zone)
        {
            // Update position
            Position = new PointF(Position.X + Velocity.X, Position.Y + Velocity.Y);

            // Bounce off screen edges
            if (Position.X - Radius < 0)
            {
                Position = new PointF(Radius, Position.Y);
                Velocity = new PointF(-Velocity.X, Velocity.Y);
            }
            else if (Position.X + Radius > bounds.Width)
            {
                Position = new PointF(bounds.Width - Radius, Position.Y);
                Velocity = new PointF(-Velocity.X, Velocity.Y);
            }

            if (Position.Y - Radius < 0)
            {
                Position = new PointF(Position.X, Radius);
                Velocity = new PointF(Velocity.X, -Velocity.Y);
            }
            else if (Position.Y + Radius > bounds.Height)
            {
                Position = new PointF(Position.X, bounds.Height - Radius);
                Velocity = new PointF(Velocity.X, -Velocity.Y);
            }
        }

        public void CheckInteraction(Point clickPos)
        {
            float dx = Position.X - clickPos.X;
            float dy = Position.Y - clickPos.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);

            if (dist <= Radius) // Direct Click
            {
                Flee(clickPos, true);
            }
            else if (dist <= Radius * 2) // Near Click
            {
                Flee(clickPos, false);
            }
        }

        public void Flee(Point clickPos, bool isDirectHit)
        {
            IsFleeing = true;
            MoveSpeed = BaseSpeed * 2;
            _fleeTimer = FleeDuration;

            float dx = Position.X - clickPos.X;
            float dy = Position.Y - clickPos.Y;

            if (isDirectHit)
            {
                // Random direction
                Random rnd = new Random();
                float angle = (float)(rnd.NextDouble() * Math.PI * 2);
                Velocity = new PointF((float)Math.Cos(angle) * MoveSpeed, (float)Math.Sin(angle) * MoveSpeed);
            }
            else
            {
                // Opposite direction
                // Normalize vector
                float length = (float)Math.Sqrt(dx * dx + dy * dy);
                if (length > 0)
                {
                    Velocity = new PointF((dx / length) * MoveSpeed, (dy / length) * MoveSpeed);
                }
            }
        }

        public void UpdateTimer()
        {
            if (IsFleeing)
            {
                _fleeTimer--;
                if (_fleeTimer <= 0)
                {
                    ResetSpeed();
                }
            }
        }

        public void ResetSpeed()
        {
            IsFleeing = false;
            MoveSpeed = BaseSpeed;
            // Normalize velocity to new speed
            float currentSpeed = (float)Math.Sqrt(Velocity.X * Velocity.X + Velocity.Y * Velocity.Y);
            if (currentSpeed > 0)
            {
                Velocity = new PointF((Velocity.X / currentSpeed) * MoveSpeed, (Velocity.Y / currentSpeed) * MoveSpeed);
            }
        }

        public virtual void Render(Graphics g)
        {
            using (Brush b = new SolidBrush(Color))
            {
                g.FillEllipse(b, Position.X - Radius, Position.Y - Radius, Radius * 2, Radius * 2);
            }
            // Text not requested for Entity base, but FDS says "Includes text 'Sheep', 'Wolf'".
            // We'll implement in subclasses or here.
        }
    }

    // 4. Sheep
    public class Sheep : Entity
    {
        public bool IsInZone { get; private set; } = false;

        public Sheep(PointF startPos) : base(startPos, Color.Blue, 2.0f) { }

        public override void Move(Size bounds, TargetZone zone)
        {
            PointF prevPos = Position;
            base.Move(bounds, zone); // Handle screen bounds

            // Logic for TargetZone
            bool currentlyInZone = zone.Contains(Position);

            if (IsInZone)
            {
                // If already in zone, cannot leave.
                if (!currentlyInZone)
                {
                    // Revert to edge of zone or bounce?
                    // FDS: "Cannot go out of TargetZone (Bounce at boundary)"
                    // Simple bounce: reverse velocity vector roughly?
                    // Or push back to circle edge.

                    // Vector from zone center to sheep
                    float dx = Position.X - zone.Center.X;
                    float dy = Position.Y - zone.Center.Y;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);

                    // Normalize
                    if (dist > 0)
                    {
                        dx /= dist;
                        dy /= dist;
                    }

                    // Set position to edge minus epsilon
                    float edgeDist = zone.Radius - Radius;
                    // Actually FDS says "Sheep center inside TargetZone means IsInZone".
                    // So we clamp center to zone radius.

                    Position = new PointF(zone.Center.X + dx * (zone.Radius - 1), zone.Center.Y + dy * (zone.Radius - 1));

                    // Bounce velocity: reflect against normal (which is the radial vector)
                    // V_new = V_old - 2(V_old . N) * N
                    // N is (dx, dy)
                    float dot = Velocity.X * dx + Velocity.Y * dy;
                    Velocity = new PointF(Velocity.X - 2 * dot * dx, Velocity.Y - 2 * dot * dy);
                }
            }
            else
            {
                if (currentlyInZone)
                {
                    IsInZone = true;
                }
            }
        }

        public override void Render(Graphics g)
        {
            base.Render(g);
            using (Font f = new Font("Arial", 8))
            {
                var size = g.MeasureString("Sheep", f);
                g.DrawString("Sheep", f, Brushes.White, Position.X - size.Width / 2, Position.Y - size.Height / 2);
            }
        }
    }

    // 5. Wolf
    public class Wolf : Entity
    {
        public Wolf(PointF startPos, float speed) : base(startPos, Color.Red, speed) { }

        public override void Move(Size bounds, TargetZone zone)
        {
            base.Move(bounds, zone);

            // Logic: Cannot enter TargetZone
            if (zone.Contains(Position))
            {
                // Bounce back
                // Vector from zone center to wolf
                float dx = Position.X - zone.Center.X;
                float dy = Position.Y - zone.Center.Y;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);

                if (dist > 0)
                {
                    dx /= dist;
                    dy /= dist;
                }

                // Push out
                Position = new PointF(zone.Center.X + dx * (zone.Radius + 1), zone.Center.Y + dy * (zone.Radius + 1));

                // Bounce
                float dot = Velocity.X * dx + Velocity.Y * dy;
                Velocity = new PointF(Velocity.X - 2 * dot * dx, Velocity.Y - 2 * dot * dy);
            }
        }

        public override void Render(Graphics g)
        {
            base.Render(g);
            using (Font f = new Font("Arial", 8))
            {
                var size = g.MeasureString("Wolf", f);
                g.DrawString("Wolf", f, Brushes.White, Position.X - size.Width / 2, Position.Y - size.Height / 2);
            }
        }
    }

    // 6. TargetZone
    public class TargetZone
    {
        public PointF Center { get; private set; }
        public float Radius { get; private set; }

        public TargetZone(PointF center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        public bool Contains(PointF p)
        {
            float dx = p.X - Center.X;
            float dy = p.Y - Center.Y;
            return (dx * dx + dy * dy) <= (Radius * Radius);
        }

        public void Render(Graphics g)
        {
            using (Brush b = new SolidBrush(Color.FromArgb(100, 0, 255, 0))) // Transparent Green
            using (Pen p = new Pen(Color.Green, 2))
            {
                g.FillEllipse(b, Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
                g.DrawEllipse(p, Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
            }

            using (Font f = new Font("Arial", 10, FontStyle.Bold))
            {
                var size = g.MeasureString("Target Zone", f);
                g.DrawString("Target Zone", f, Brushes.White, Center.X - size.Width / 2, Center.Y - size.Height / 2);
            }
        }
    }
}
