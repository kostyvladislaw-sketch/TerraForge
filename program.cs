using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace TerraClone
{
    public enum Block
    {
        Air = 0, Dirt = 1, Grass = 2, Stone = 3, Wood = 4,
        Leaves = 5, Sand = 6, Coal = 7, Iron = 8, Gold = 9,
        Torch = 10, Planks = 11, Stick = 12,
        Snow = 13, Crystal = 14
    }

    public enum ToolType { Hand = 0, Pickaxe = 1 }

    public class Player
    {
        public float X, Y, VX, VY;
        public bool OnGround;
        public const int W = 32, H = 56;
    }

    public class Mob
    {
        public float X, Y, VX, VY;
        public float JumpTimer = 1f;
        public float DamageCooldown;
        public bool OnGround;
        public float HP = 30;
        public bool Dead;
        public int Facing = 1;
        public const int W = 22, H = 16;
    }

    public class Zombie
    {
        public float X, Y, VX, VY;
        public bool OnGround;
        public float HP, MaxHP;
        public int Type;
        public bool Dead;
        public float DeathTimer;
        public float DamageCooldown;
        public float JumpCooldown;
        public int Facing = 1;
        public float WalkPhase;
        public const int W = 28, H = 52;
    }

    public class InvSlot
    {
        public Block block = Block.Air;
        public int count = 0;
        public ToolType? tool = null;
        public InvSlot() { }
        public InvSlot(Block b, int c) { block = b; count = c; }
        public static InvSlot Tool(ToolType t) => new InvSlot { tool = t };

        public bool IsEmpty() => tool == null && (block == Block.Air || count <= 0);
        public bool IsBlock() => tool == null;
    }

    public enum GameState { Menu, Settings, Playing, Inventory }

    public class GameForm : Form
    {
        const int TILE = 32;
        const int WORLD_W = 800;
        const int WORLD_H = 300;
        const float uiScale = 1.5f;
        const float DAY_LENGTH = 240f;
        const float MAX_MINE_RANGE = 5.5f;

        GameState state = GameState.Menu;
        GameState settingsReturnState = GameState.Menu;

        enum GraphicsQuality { Minimum = 0, Low = 1, Medium = 2, High = 3, Ultra = 4 }
        GraphicsQuality graphicsQuality = GraphicsQuality.High;
        static readonly string[] GraphicsNames = { "Минимум", "Низкие", "Средние", "Высокие", "Ультра" };

        bool settingShowFps = true;

        Rectangle btnPlay, btnSettings, btnQuit;
        Rectangle btnBack;
        Rectangle btnFpsToggle;
        Rectangle btnGraphicsMinus, btnGraphicsPlus, btnGraphicsBox;
        Rectangle btnInvSettings;
        Rectangle btnInvMainMenu;
        bool hoverPlay, hoverSettings, hoverQuit, hoverBack, hoverFps, hoverInvSettings, hoverInvMainMenu;
        bool hoverGraphicsMinus, hoverGraphicsPlus;
        float menuTime = 0f;

        struct Particle { public float X, Y, VX, VY, Life; public Color Color; }
        List<Particle> particles = new List<Particle>();
        Random rnd = new Random();

        InvSlot[] invSlots = new InvSlot[24];
        int selectedSlot = 0;
        InvSlot heldSlot = null;
        Rectangle[] invRects = new Rectangle[24];
        Rectangle[] hotRects = new Rectangle[10];

        // === Крафт ===
        InvSlot[] craftSlots = new InvSlot[4]; // 2x2
        InvSlot craftResultSlot = new InvSlot();
        Rectangle[] craftRects = new Rectangle[4];
        Rectangle craftResultRect;
        Rectangle craftLabelRect;
        bool craftResultDirty = true;

        class Recipe
        {
            public Block[] needs;   // shapeless
            public int[] counts;
            public Block resultBlock;
            public int resultCount;
            public string name;
        }
        List<Recipe> recipes = new List<Recipe>();

        int miningTx = -1, miningTy = -1;
        float miningProgress = 0f;
        float miningRequired = 1f;

        Block[,] world;
        int[] surfaceY;
        Player player;
        float camX, camY;
        float walkTime;
        int facing = 1;

        int playerHP = 100;
        const int maxHP = 100;
        float invulnTimer;
        float timeSinceLastDamage = 10f;
        float hpRegenAccum;
        float knockbackTimer;

        List<Mob> mobs = new List<Mob>();
        float mobSpawnTimer;
        float attackCooldown;

        // Зомби
        List<Zombie> zombies = new List<Zombie>();
        float zombieSpawnTimer;
        Bitmap[][] zombieWalkFrames = new Bitmap[5][]; // 4 кадра ходьбы на тип
        Bitmap[] zombieDeadFrames = new Bitmap[5];     // 1 кадр трупа
        Bitmap[] zombieSprites = new Bitmap[5];        // одиночные zombie1..5.png (фолбэк)

        static readonly int[] ZombieHP = { 40, 30, 80, 130, 60 };
        static readonly int[] ZombieDamage = { 8, 10, 12, 18, 15 };
        static readonly float[] ZombieSpeed = { 90f, 170f, 100f, 70f, 140f };
        static readonly Color[] ZombieColor = {
            Color.FromArgb(90, 140, 70),
            Color.FromArgb(150, 160, 90),
            Color.FromArgb(90, 110, 140),
            Color.FromArgb(150, 70, 70),
            Color.FromArgb(130, 90, 170)
        };

        HashSet<Keys> pressed = new HashSet<Keys>();
        bool leftDown, rightDown;

        Timer timer;
        DateTime lastTick;
        DateTime startTime = DateTime.Now;

        Dictionary<Block, Bitmap[]> texVariants = new Dictionary<Block, Bitmap[]>();

        LinearGradientBrush skyBrush;
        float lastSkyLight = -1f;
        SolidBrush[] shadeBrushes;
        SolidBrush caveBgBrush;

        float fpsTimer = 0f;
        int fpsFrames = 0;
        int fpsDisplay = 0;
        float particleTimer = 0f;

        // Визуальный полиш (используемые поля)
        float titlePulse = 0f;
        float damageFlash = 0f;
        string floatingText = "";
        float floatingTextTimer = 0f;
        float floatingTextY = 0f;
        Color floatingTextColor = Color.White;

        public GameForm()
        {
            Text = "TerraForge — 2D Sandbox";
            ClientSize = new Size(1920, 1080);
            DoubleBuffered = true;
            KeyPreview = true;

            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint, true);

            shadeBrushes = new SolidBrush[141];
            for (int i = 0; i <= 140; i++)
                shadeBrushes[i] = new SolidBrush(Color.FromArgb(i, 6, 8, 14));
            caveBgBrush = new SolidBrush(Color.FromArgb(24, 20, 18));

            for (int i = 0; i < invSlots.Length; i++) invSlots[i] = new InvSlot();
            for (int i = 0; i < 4; i++) craftSlots[i] = new InvSlot();
            InitInventory();
            InitRecipes();
            LayoutAll();
            LoadTextures();
            LoadSettings();
            GenerateWorld();
            SpawnPlayer();

            lastTick = DateTime.Now;
            timer = new Timer { Interval = 15 };
            timer.Tick += (s, e) => GameUpdate();
            timer.Start();
        }

        // ================= НАСТРОЙКИ =================
        string SettingsPath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");

        void LoadSettings()
        {
            try
            {
                string p = SettingsPath();
                if (!File.Exists(p)) return;
                foreach (string line in File.ReadAllLines(p))
                {
                    if (line.StartsWith("quality="))
                    {
                        if (int.TryParse(line.Substring(8).Trim(), out int q))
                            graphicsQuality = (GraphicsQuality)Clamp(q, 0, 4);
                    }
                    else if (line.StartsWith("showfps="))
                        settingShowFps = line.Substring(8).Trim() == "1";
                }
            }
            catch { }
        }

        void SaveSettings()
        {
            try
            {
                File.WriteAllLines(SettingsPath(), new[]
                {
                    "quality=" + (int)graphicsQuality,
                    "showfps=" + (settingShowFps ? "1" : "0")
                });
            }
            catch { }
        }

        int Q => (int)graphicsQuality;
        int LogicalW => (int)(ClientSize.Width / uiScale);
        int LogicalH => (int)(ClientSize.Height / uiScale);

        Point LogicalPoint(Point p) => new Point((int)(p.X / uiScale), (int)(p.Y / uiScale));
        Point LogicalMouse() => LogicalPoint(PointToClient(MousePosition));
        bool UseParticles => Q >= 2;
        bool UseClouds => Q >= 1;
        bool UseStars => Q >= 2;
        bool UseSunMoonGlow => Q >= 2;
        bool UseHills => Q >= 2;
        bool UseDepthShade => Q >= 2;
        bool UseTextureVariants => Q >= 1;
        bool UseHighQualityInterp => Q >= 3;
        bool UseParallaxClouds => Q >= 2;
        bool UseSkyGradient => Q >= 2;
        bool UseCloudDetails => Q >= 3;
        bool UseSunCore => Q >= 3;
        bool UseMoonCore => Q >= 3;
        int MaxParticles => Q == 2 ? 40 : Q == 3 ? 100 : Q == 4 ? 200 : 0;
        int StarCount => Q == 2 ? 40 : Q == 3 ? 80 : Q == 4 ? 160 : 0;
        int CloudCount => Q == 1 ? 2 : Q == 2 ? 3 : Q == 3 ? 5 : 8;

        // ================= ИНВЕНТАРЬ =================
        void InitInventory()
        {
            invSlots[0] = InvSlot.Tool(ToolType.Pickaxe);
            invSlots[1] = new InvSlot(Block.Dirt, 40);
            invSlots[2] = new InvSlot(Block.Stone, 20);
            invSlots[3] = new InvSlot(Block.Wood, 15);
            invSlots[4] = new InvSlot(Block.Grass, 0);
            invSlots[5] = new InvSlot(Block.Sand, 0);
            invSlots[6] = new InvSlot(Block.Coal, 0);
            invSlots[7] = new InvSlot(Block.Iron, 0);
            invSlots[8] = new InvSlot(Block.Gold, 0);
            invSlots[9] = new InvSlot(Block.Leaves, 0);
            invSlots[10] = new InvSlot(Block.Torch, 8);
        }

        void InitRecipes()
        {
            recipes.Clear();

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Wood },
                counts = new[] { 1 },
                resultBlock = Block.Planks,
                resultCount = 4,
                name = "Доски ×4"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Planks },
                counts = new[] { 2 },
                resultBlock = Block.Stick,
                resultCount = 4,
                name = "Палки ×4"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Coal, Block.Stick },
                counts = new[] { 1, 1 },
                resultBlock = Block.Torch,
                resultCount = 4,
                name = "Факел ×4"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Coal, Block.Wood },
                counts = new[] { 1, 1 },
                resultBlock = Block.Torch,
                resultCount = 4,
                name = "Факел ×4 (из дерева)"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Leaves },
                counts = new[] { 4 },
                resultBlock = Block.Wood,
                resultCount = 1,
                name = "Дерево из листвы"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Sand },
                counts = new[] { 2 },
                resultBlock = Block.Stone,
                resultCount = 1,
                name = "Камень из песка"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Stone },
                counts = new[] { 8 },
                resultBlock = Block.Coal,
                resultCount = 1,
                name = "Уголь из камня"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Crystal },
                counts = new[] { 4 },
                resultBlock = Block.Gold,
                resultCount = 1,
                name = "Золото из кристаллов"
            });

            recipes.Add(new Recipe
            {
                needs = new[] { Block.Crystal },
                counts = new[] { 2 },
                resultBlock = Block.Iron,
                resultCount = 1,
                name = "Железо из кристаллов"
            });
        }

        void LayoutAll()
        {
            int W = LogicalW, H = LogicalH;

            int cx = W / 2;
            int bw = 280, bh = 64, gap = 16;
            int startY = 380;
            btnPlay = new Rectangle(cx - bw / 2, startY, bw, bh);
            btnSettings = new Rectangle(cx - bw / 2, startY + (bh + gap), bw, bh);
            btnQuit = new Rectangle(cx - bw / 2, startY + (bh + gap) * 2, bw, bh);

            btnFpsToggle = new Rectangle(cx - 220, 260, 440, 56);
            btnGraphicsBox = new Rectangle(cx - 220, 360, 440, 56);
            btnGraphicsMinus = new Rectangle(cx - 220, 360, 56, 56);
            btnGraphicsPlus = new Rectangle(cx + 164, 360, 56, 56);

            btnBack = new Rectangle(40, H - 84, 240, 56);
            btnInvMainMenu = new Rectangle(300, H - 84, 280, 56);

            int slot = 60, sgap = 6;
            int cols = 6;
            int invX = 24, invY = 24;
            for (int i = 0; i < 24; i++)
            {
                int r = i / cols;
                int c = i % cols;
                invRects[i] = new Rectangle(invX + c * (slot + sgap), invY + r * (slot + sgap), slot, slot);
            }

            int craftX = invX + cols * (slot + sgap) + 40;
            int craftY = invY + 30;
            for (int i = 0; i < 4; i++)
            {
                int r = i / 2;
                int c = i % 2;
                craftRects[i] = new Rectangle(craftX + c * (slot + sgap), craftY + r * (slot + sgap), slot, slot);
            }
            craftResultRect = new Rectangle(craftX + 2 * (slot + sgap) + 20, craftY + (slot + sgap) / 2, slot, slot);
            craftLabelRect = new Rectangle(craftX, invY, 200, 24);

            btnInvSettings = new Rectangle(24, H - 84, 240, 56);

            int hSlot = 56, hGap = 6;
            int hTotal = 10 * hSlot + 9 * hGap;
            int hStartX = (W - hTotal) / 2;
            int hY = H - hSlot - 16;
            for (int i = 0; i < 10; i++)
                hotRects[i] = new Rectangle(hStartX + i * (hSlot + hGap), hY, hSlot, hSlot);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        // ================= ТЕКСТУРЫ =================
        void LoadTextures()
        {
            string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");

            RegisterFromFileOrMake(Block.Grass, Path.Combine(assets, "grass.png"), MakeGrassTexture);
            RegisterFromFileOrMake(Block.Dirt, Path.Combine(assets, "dirt.png"), () => MakeNoisyTexture(Color.FromArgb(139, 90, 43), Color.FromArgb(108, 68, 30), 11));
            RegisterFromFileOrMake(Block.Stone, Path.Combine(assets, "stone.png"), () => MakeNoisyTexture(Color.FromArgb(128, 128, 132), Color.FromArgb(100, 100, 106), 12));
            RegisterFromFileOrMake(Block.Wood, Path.Combine(assets, "wood.png"), MakeWoodTexture);
            RegisterFromFileOrMake(Block.Leaves, Path.Combine(assets, "leaves.png"), () => MakeNoisyTexture(Color.FromArgb(40, 130, 40), Color.FromArgb(72, 172, 72), 55));
            RegisterFromFileOrMake(Block.Sand, Path.Combine(assets, "sand.png"), () => MakeNoisyTexture(Color.FromArgb(224, 198, 160), Color.FromArgb(194, 166, 126), 21));
            RegisterFromFileOrMake(Block.Coal, Path.Combine(assets, "coal.png"), () => MakeOreTexture(Color.FromArgb(42, 42, 48), 31));
            RegisterFromFileOrMake(Block.Iron, Path.Combine(assets, "iron.png"), () => MakeOreTexture(Color.FromArgb(205, 172, 136), 41));
            RegisterFromFileOrMake(Block.Gold, Path.Combine(assets, "gold.png"), () => MakeOreTexture(Color.FromArgb(250, 208, 60), 51));
            RegisterFromFileOrMake(Block.Torch, Path.Combine(assets, "torch.png"), MakeTorchTexture);
            RegisterFromFileOrMake(Block.Planks, Path.Combine(assets, "planks.png"), MakePlanksTexture);
            RegisterFromFileOrMake(Block.Stick, Path.Combine(assets, "stick.png"), MakeStickTexture);
            RegisterFromFileOrMake(Block.Snow, Path.Combine(assets, "snow.png"), () => MakeNoisyTexture(Color.FromArgb(240, 245, 250), Color.FromArgb(210, 220, 235), 71));
            RegisterFromFileOrMake(Block.Crystal, Path.Combine(assets, "crystal.png"), () => MakeOreTexture(Color.FromArgb(180, 120, 240), 61));

            string sheetPath = Path.Combine(assets, "zombies.png");
            if (File.Exists(sheetPath))
            {
                try
                {
                    using (var sheet = new Bitmap(sheetPath))
                        LoadZombieSheet(sheet);
                }
                catch { }
            }

            if (zombieWalkFrames[0] == null && zombieDeadFrames[0] == null && zombieSprites[0] == null)
            {
                for (int i = 0; i < 5; i++)
                {
                    string zpath = Path.Combine(assets, "zombie" + (i + 1) + ".png");
                    if (File.Exists(zpath))
                    {
                        try { zombieSprites[i] = new Bitmap(zpath); } catch { }
                    }
                }
            }
        }

        void LoadZombieSheet(Bitmap sheet)
        {
            int W = sheet.Width, H = sheet.Height;
            int spriteZoneStart = (int)(W * 0.25f);
            int spriteZoneW = W - spriteZoneStart;

            int rows = 5, cols = 5;
            float cellW = spriteZoneW / (float)cols;
            float cellH = H / (float)rows;

            for (int r = 0; r < rows; r++)
            {
                zombieWalkFrames[r] = new Bitmap[4];
                for (int c = 0; c < 4; c++)
                {
                    int x0 = spriteZoneStart + (int)(c * cellW);
                    int x1 = spriteZoneStart + (int)((c + 1) * cellW);
                    int y0 = (int)(r * cellH);
                    int y1 = (int)((r + 1) * cellH);
                    zombieWalkFrames[r][c] = CropZombieCell(sheet, x0, y0, x1, y1, Zombie.W, Zombie.H);
                }
                {
                    int x0 = spriteZoneStart + (int)(4 * cellW);
                    int x1 = W;
                    int y0 = (int)(r * cellH);
                    int y1 = (int)((r + 1) * cellH);
                    zombieDeadFrames[r] = CropZombieCell(sheet, x0, y0, x1, y1, Zombie.W, Zombie.H);
                }
            }
        }

        static Bitmap CropZombieCell(Bitmap sheet, int x0, int y0, int x1, int y1, int targetW, int targetH)
        {
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0);
            x1 = Math.Min(sheet.Width, x1); y1 = Math.Min(sheet.Height, y1);

            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = -1, maxY = -1;

            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    Color p = sheet.GetPixel(x, y);
                    if (p.A < 20) continue;
                    if (p.R > 235 && p.G > 235 && p.B > 235) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

            if (maxX < minX || maxY < minY) return null;

            int srcW = maxX - minX + 1;
            int srcH = maxY - minY + 1;
            float scale = Math.Min(targetW / (float)srcW, targetH / (float)srcH);
            int drawW = Math.Max(1, (int)(srcW * scale));
            int drawH = Math.Max(1, (int)(srcH * scale));
            int dx = (targetW - drawW) / 2;
            int dy = targetH - drawH;

            var dst = new Bitmap(targetW, targetH);
            using (var g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Transparent);
                for (int ty = 0; ty < drawH; ty++)
                    for (int tx = 0; tx < drawW; tx++)
                    {
                        int sx = minX + (int)(tx / scale);
                        int sy = minY + (int)(ty / scale);
                        if (sx < x0 || sx >= x1 || sy < y0 || sy >= y1) continue;
                        Color p = sheet.GetPixel(sx, sy);
                        if (p.A < 20) continue;
                        if (p.R > 238 && p.G > 238 && p.B > 238) continue;
                        dst.SetPixel(dx + tx, dy + ty, p);
                    }
            }
            return dst;
        }

        void RegisterFromFileOrMake(Block b, string path, Func<Bitmap> makeFallback)
        {
            Bitmap bmp = null;
            if (File.Exists(path))
            {
                try { bmp = new Bitmap(path); } catch { bmp = null; }
            }
            if (bmp == null) bmp = makeFallback();

            if (b == Block.Grass || b == Block.Torch)
            {
                var f1 = new Bitmap(bmp); f1.RotateFlip(RotateFlipType.RotateNoneFlipX);
                texVariants[b] = new[] { bmp, f1 };
            }
            else
            {
                var f1 = new Bitmap(bmp); f1.RotateFlip(RotateFlipType.RotateNoneFlipX);
                var f2 = new Bitmap(bmp); f2.RotateFlip(RotateFlipType.RotateNoneFlipY);
                var f3 = new Bitmap(bmp); f3.RotateFlip(RotateFlipType.Rotate180FlipNone);
                texVariants[b] = new[] { bmp, f1, f2, f3 };
            }
        }

        static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        static int Clamp255(int v) => v < 0 ? 0 : (v > 255 ? 255 : v);

        static Bitmap MakeNoisyTexture(Color baseCol, Color speckCol, int seed)
        {
            var rnd = new Random(seed);
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int v = rnd.Next(-10, 11);
                    bmp.SetPixel(x, y, Color.FromArgb(Clamp255(baseCol.R + v), Clamp255(baseCol.G + v), Clamp255(baseCol.B + v)));
                }
            for (int c = 0; c < 5; c++)
            {
                int cx = rnd.Next(1, 15), cy = rnd.Next(1, 15);
                for (int i = 0; i < 3; i++)
                {
                    int px = Clamp(cx + rnd.Next(-1, 2), 0, 15);
                    int py = Clamp(cy + rnd.Next(-1, 2), 0, 15);
                    int v = rnd.Next(-12, 13);
                    bmp.SetPixel(px, py, Color.FromArgb(Clamp255(speckCol.R + v), Clamp255(speckCol.G + v), Clamp255(speckCol.B + v)));
                }
            }
            return bmp;
        }

        static Bitmap MakeOreTexture(Color oreCol, int seed)
        {
            var rnd = new Random(seed);
            var bmp = MakeNoisyTexture(Color.FromArgb(128, 128, 132), Color.FromArgb(100, 100, 106), seed + 1000);
            for (int c = 0; c < 4; c++)
            {
                int cx = rnd.Next(1, 15), cy = rnd.Next(1, 15);
                for (int dx = 0; dx <= 1; dx++)
                    for (int dy = 0; dy <= 1; dy++)
                    {
                        if (rnd.Next(100) < 25) continue;
                        int px = Clamp(cx + dx, 0, 15);
                        int py = Clamp(cy + dy, 0, 15);
                        int v = rnd.Next(-14, 15);
                        bmp.SetPixel(px, py, Color.FromArgb(Clamp255(oreCol.R + v), Clamp255(oreCol.G + v), Clamp255(oreCol.B + v)));
                    }
            }
            return bmp;
        }

        static Bitmap MakeGrassTexture()
        {
            var rnd = new Random(77);
            Color dirt = Color.FromArgb(139, 90, 43);
            Color grass = Color.FromArgb(62, 168, 62);
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color c;
                    if (y < 3) c = grass;
                    else if (y == 3) c = rnd.Next(100) < 55 ? grass : dirt;
                    else c = dirt;
                    int v = rnd.Next(-10, 11);
                    bmp.SetPixel(x, y, Color.FromArgb(Clamp255(c.R + v), Clamp255(c.G + v), Clamp255(c.B + v)));
                }
            return bmp;
        }

        static Bitmap MakeWoodTexture()
        {
            var rnd = new Random(88);
            Color wood = Color.FromArgb(103, 68, 34);
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int v = rnd.Next(-8, 9);
                    if (x % 5 == 2 || x % 7 == 5) v -= 22;
                    bmp.SetPixel(x, y, Color.FromArgb(Clamp255(wood.R + v), Clamp255(wood.G + v), Clamp255(wood.B + v)));
                }
            return bmp;
        }

        static Bitmap MakeTorchTexture()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    bmp.SetPixel(x, y, Color.Transparent);

            for (int y = 6; y < 15; y++)
            {
                bmp.SetPixel(7, y, Color.FromArgb(100, 70, 40));
                bmp.SetPixel(8, y, Color.FromArgb(90, 60, 35));
            }
            for (int y = 2; y < 7; y++)
                for (int x = 6; x < 10; x++)
                {
                    int dy = Math.Abs(y - 4);
                    int dx = Math.Abs(x - 7);
                    if (dx + dy > 3) continue;
                    Color c = (dy <= 1 && dx == 0) ? Color.FromArgb(255, 240, 180) :
                              (dy <= 2) ? Color.FromArgb(255, 180, 40) :
                                           Color.FromArgb(230, 100, 20);
                    bmp.SetPixel(x, y, c);
                }
            return bmp;
        }

        static Bitmap MakePlanksTexture()
        {
            var rnd = new Random(99);
            Color light = Color.FromArgb(190, 150, 90);
            Color dark = Color.FromArgb(150, 110, 60);
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    bool stripe = (y / 4) % 2 == 0;
                    Color c = stripe ? light : dark;
                    int v = rnd.Next(-12, 13);
                    if (y % 4 == 0) v -= 30;
                    bmp.SetPixel(x, y, Color.FromArgb(Clamp255(c.R + v), Clamp255(c.G + v), Clamp255(c.B + v)));
                }
            return bmp;
        }

        static Bitmap MakeStickTexture()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    bmp.SetPixel(x, y, Color.Transparent);

            for (int y = 2; y < 14; y++)
            {
                int x = 7 + (y - 8) / 4;
                if (x < 0 || x > 15) continue;
                bmp.SetPixel(x, y, Color.FromArgb(140, 95, 45));
                if (x + 1 <= 15) bmp.SetPixel(x + 1, y, Color.FromArgb(110, 70, 30));
            }
            return bmp;
        }

        float GetBlockMineTime(Block b)
        {
            switch (b)
            {
                case Block.Dirt: return 0.4f;
                case Block.Grass: return 0.5f;
                case Block.Sand: return 0.35f;
                case Block.Leaves: return 0.3f;
                case Block.Wood: return 0.7f;
                case Block.Planks: return 0.5f;
                case Block.Stick: return 0.1f;
                case Block.Stone: return 1.0f;
                case Block.Coal: return 1.2f;
                case Block.Iron: return 1.7f;
                case Block.Gold: return 2.2f;
                case Block.Torch: return 0.15f;
                case Block.Snow: return 0.4f;
                case Block.Crystal: return 2.5f;
                default: return 1f;
            }
        }

        // ================= ВВОД =================
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (state == GameState.Playing) { DropHeld(); craftResultDirty = true; state = GameState.Inventory; }
                else if (state == GameState.Inventory) { DropHeld(); state = GameState.Playing; }
                else if (state == GameState.Settings) { state = settingsReturnState; }
                return;
            }

            if (state == GameState.Playing)
            {
                pressed.Add(e.KeyCode);
                if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9) selectedSlot = e.KeyCode - Keys.D1;
                if (e.KeyCode == Keys.D0) selectedSlot = 9;
            }
            else if (state == GameState.Inventory)
            {
                if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9) selectedSlot = e.KeyCode - Keys.D1;
                if (e.KeyCode == Keys.D0) selectedSlot = 9;
            }
            base.OnKeyDown(e);
        }
        protected override void OnKeyUp(KeyEventArgs e) { pressed.Remove(e.KeyCode); base.OnKeyUp(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Point lp = LogicalPoint(e.Location);
            if (state == GameState.Playing)
            {
                if (e.Button == MouseButtons.Left) leftDown = true;
                if (e.Button == MouseButtons.Right) rightDown = true;
            }
            else if (state == GameState.Menu)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (btnPlay.Contains(lp)) state = GameState.Playing;
                    else if (btnSettings.Contains(lp)) { settingsReturnState = GameState.Menu; state = GameState.Settings; }
                    else if (btnQuit.Contains(lp)) Application.Exit();
                }
            }
            else if (state == GameState.Settings)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (btnBack.Contains(lp)) { SaveSettings(); state = settingsReturnState; }
                    else if (btnFpsToggle.Contains(lp)) { settingShowFps = !settingShowFps; SaveSettings(); }
                    else if (btnGraphicsMinus.Contains(lp)) ChangeGraphics(-1);
                    else if (btnGraphicsPlus.Contains(lp)) ChangeGraphics(+1);
                    else if (btnInvMainMenu.Contains(lp) && settingsReturnState == GameState.Inventory)
                        state = GameState.Menu;
                }
            }
            else if (state == GameState.Inventory)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (btnInvSettings.Contains(lp)) { DropHeld(); settingsReturnState = GameState.Inventory; state = GameState.Settings; return; }
                    if (btnInvMainMenu.Contains(lp)) { DropHeld(); state = GameState.Menu; return; }
                    HandleInventoryClick(lp);
                }
                else if (e.Button == MouseButtons.Right)
                    HandleInventoryRightClick(lp);
            }
            base.OnMouseDown(e);
        }

        void ChangeGraphics(int delta)
        {
            int q = Clamp(Q + delta, 0, 4);
            graphicsQuality = (GraphicsQuality)q;
            SaveSettings();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) leftDown = false;
            if (e.Button == MouseButtons.Right) rightDown = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (state == GameState.Playing)
                selectedSlot = (selectedSlot - Math.Sign(e.Delta) + 10) % 10;
            base.OnMouseWheel(e);
        }

        void HandleInventoryClick(Point pt)
        {
            for (int i = 0; i < 24; i++)
            {
                if (!invRects[i].Contains(pt)) continue;
                SwapOrPlaceSlot(ref invSlots[i]);
                craftResultDirty = true;
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                if (!craftRects[i].Contains(pt)) continue;
                SwapOrPlaceSlot(ref craftSlots[i]);
                craftResultDirty = true;
                return;
            }

            if (craftResultRect.Contains(pt))
            {
                if (!craftResultSlot.IsEmpty())
                {
                    if (heldSlot == null)
                    {
                        if (ConsumeCraftIngredients())
                        {
                            heldSlot = new InvSlot(craftResultSlot.block, craftResultSlot.count);
                            craftResultDirty = true;
                            ShowFloatingText($"+{craftResultSlot.count} {BlockName(craftResultSlot.block)}", Color.FromArgb(255, 180, 255, 120));
                        }
                    }
                    else if (heldSlot.IsBlock() && heldSlot.block == craftResultSlot.block)
                    {
                        if (ConsumeCraftIngredients())
                        {
                            heldSlot.count += craftResultSlot.count;
                            craftResultDirty = true;
                            ShowFloatingText($"+{craftResultSlot.count} {BlockName(craftResultSlot.block)}", Color.FromArgb(255, 180, 255, 120));
                        }
                    }
                }
                return;
            }
        }

        void SwapOrPlaceSlot(ref InvSlot slot)
        {
            if (heldSlot != null)
            {
                if (slot.IsEmpty())
                {
                    slot = heldSlot;
                    heldSlot = null;
                }
                else if (heldSlot.IsBlock() && slot.IsBlock() && heldSlot.block == slot.block)
                {
                    slot.count += heldSlot.count;
                    heldSlot = null;
                }
                else
                {
                    var tmp = slot;
                    slot = heldSlot;
                    heldSlot = tmp;
                }
            }
            else if (!slot.IsEmpty())
            {
                heldSlot = slot;
                slot = new InvSlot();
            }
        }

        void UpdateCraftResult()
        {
            craftResultSlot = new InvSlot();
            if (recipes.Count == 0) return;

            var have = new Dictionary<Block, int>();
            for (int i = 0; i < 4; i++)
            {
                var s = craftSlots[i];
                if (s != null && s.IsBlock() && s.block != Block.Air && s.count > 0)
                {
                    if (!have.ContainsKey(s.block)) have[s.block] = 0;
                    have[s.block] += s.count;
                }
            }

            foreach (var rec in recipes)
            {
                bool ok = true;
                for (int k = 0; k < rec.needs.Length; k++)
                {
                    if (!have.ContainsKey(rec.needs[k]) || have[rec.needs[k]] < rec.counts[k])
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                {
                    craftResultSlot = new InvSlot(rec.resultBlock, rec.resultCount);
                    return;
                }
            }
        }

        bool ConsumeCraftIngredients()
        {
            var have = new Dictionary<Block, int>();
            for (int i = 0; i < 4; i++)
            {
                var s = craftSlots[i];
                if (s != null && s.IsBlock() && s.block != Block.Air && s.count > 0)
                {
                    if (!have.ContainsKey(s.block)) have[s.block] = 0;
                    have[s.block] += s.count;
                }
            }

            Recipe matched = null;
            foreach (var rec in recipes)
            {
                bool ok = true;
                for (int k = 0; k < rec.needs.Length; k++)
                {
                    if (!have.ContainsKey(rec.needs[k]) || have[rec.needs[k]] < rec.counts[k])
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) { matched = rec; break; }
            }
            if (matched == null) return false;

            for (int k = 0; k < matched.needs.Length; k++)
            {
                int need = matched.counts[k];
                for (int i = 0; i < 4 && need > 0; i++)
                {
                    if (craftSlots[i].IsBlock() && craftSlots[i].block == matched.needs[k] && craftSlots[i].count > 0)
                    {
                        int take = Math.Min(need, craftSlots[i].count);
                        craftSlots[i].count -= take;
                        need -= take;
                        if (craftSlots[i].count <= 0) craftSlots[i] = new InvSlot();
                    }
                }
            }
            return true;
        }

        void HandleInventoryRightClick(Point pt)
        {
            for (int i = 0; i < 24; i++)
            {
                if (!invRects[i].Contains(pt)) continue;
                RightClickSlot(ref invSlots[i]);
                craftResultDirty = true;
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                if (!craftRects[i].Contains(pt)) continue;
                RightClickSlot(ref craftSlots[i]);
                craftResultDirty = true;
                return;
            }
        }

        void RightClickSlot(ref InvSlot slot)
        {
            if (heldSlot != null)
            {
                if (slot.IsEmpty())
                {
                    slot = new InvSlot(heldSlot.block, 1);
                    if (heldSlot.tool != null) slot.tool = heldSlot.tool;
                    if (heldSlot.IsBlock())
                    {
                        heldSlot.count--;
                        if (heldSlot.count <= 0) heldSlot = null;
                    }
                    else heldSlot = null;
                }
                else if (heldSlot.IsBlock() && slot.IsBlock() && heldSlot.block == slot.block)
                {
                    slot.count++;
                    heldSlot.count--;
                    if (heldSlot.count <= 0) heldSlot = null;
                }
                else
                {
                    var tmp = slot;
                    slot = heldSlot;
                    heldSlot = tmp;
                }
            }
            else if (slot.IsBlock() && slot.count > 0)
            {
                int take = (slot.count + 1) / 2;
                heldSlot = new InvSlot(slot.block, take);
                slot.count -= take;
                if (slot.count == 0) slot = new InvSlot();
            }
        }

        void DropHeld()
        {
            if (heldSlot == null) return;
            if (heldSlot.IsBlock())
            {
                for (int i = 0; i < 24; i++)
                    if (invSlots[i].IsBlock() && !invSlots[i].IsEmpty() && invSlots[i].block == heldSlot.block)
                    {
                        invSlots[i].count += heldSlot.count;
                        heldSlot = null;
                        return;
                    }
            }
            for (int i = 0; i < 24; i++)
                if (invSlots[i].IsEmpty()) { invSlots[i] = heldSlot; heldSlot = null; return; }
            // Инвентарь полон — предмет не удаляем, оставляем в руках.
        }

        // ================= МИР =================
        void GenerateWorld()
        {
            world = new Block[WORLD_W, WORLD_H];
            int[] surface = new int[WORLD_W];

            Block[] surfaceKind = new Block[WORLD_W];
            for (int x = 0; x < WORLD_W; x++)
            {
                float n = Fbm1D(x * 0.025f);
                float biome = Fbm1D(x * 0.006f + 50f);
                float heightBoost;
                if (biome < 0.25f) { surfaceKind[x] = Block.Snow; heightBoost = -5f; }
                else if (biome < 0.45f) { surfaceKind[x] = Block.Stone; heightBoost = -15f; }
                else if (biome < 0.65f) { surfaceKind[x] = Block.Sand; heightBoost = 8f; }
                else { surfaceKind[x] = Block.Grass; heightBoost = 0f; }
                surface[x] = Clamp((int)(WORLD_H * 0.35f + n * 25 - 12 + heightBoost), 12, WORLD_H - 30);
            }

            for (int pass = 0; pass < 3; pass++)
                for (int x = 1; x < WORLD_W - 1; x++)
                    surface[x] = (surface[x - 1] + surface[x] * 2 + surface[x + 1]) / 4;

            surfaceY = surface;

            for (int x = 0; x < WORLD_W; x++)
            {
                int s = surface[x];
                Block kind = surfaceKind[x];
                Block subSoil = (kind == Block.Grass || kind == Block.Snow) ? Block.Dirt : kind;
                for (int y = 0; y < WORLD_H; y++)
                {
                    if (y < s) continue;
                    else if (y == s) world[x, y] = kind;
                    else if (y < s + 5) world[x, y] = subSoil;
                    else
                    {
                        float cave = Fbm2D(x * 0.07f, y * 0.07f);
                        if (cave > 0.55f && y > s + 8) world[x, y] = Block.Air;
                        else
                        {
                            world[x, y] = Block.Stone;
                            float ore = Hash(x / 3, y / 3);
                            if (ore > 0.995f && y > s + 40) world[x, y] = Block.Crystal;
                            else if (ore > 0.98f && y > s + 15) world[x, y] = Block.Gold;
                            else if (ore > 0.95f && y > s + 10) world[x, y] = Block.Iron;
                            else if (ore > 0.90f && y > s + 5) world[x, y] = Block.Coal;
                        }
                    }
                }
            }

            for (int x = 3; x < WORLD_W - 3; x++)
            {
                if (world[x, surface[x]] != Block.Grass) continue;
                if (Hash(x, 999) < 0.88f) continue;
                GrowTree(x, surface[x]);
            }
            RemoveDisconnectedLeaves();
        }

        void GrowTree(int x, int groundY)
        {
            int h = 5 + (int)(Hash(x, 111) * 4);
            int topY = groundY - h;
            for (int i = 1; i <= h; i++)
                if (groundY - i >= 0) world[x, groundY - i] = Block.Wood;

            int r = 3;
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float edge = 2.2f + Hash(x + dx * 13, topY + dy * 7) * 1.6f;
                    if (dist > edge) continue;
                    int tx = x + dx, ty = topY + dy;
                    if (tx < 0 || tx >= WORLD_W || ty < 0 || ty >= WORLD_H) continue;
                    if (world[tx, ty] == Block.Air) world[tx, ty] = Block.Leaves;
                }
        }

        void RemoveDisconnectedLeaves()
        {
            bool[,] vis = new bool[WORLD_W, WORLD_H];
            var q = new Queue<int>();
            for (int x = 0; x < WORLD_W; x++)
                for (int y = 0; y < WORLD_H; y++)
                    if (world[x, y] == Block.Wood) { vis[x, y] = true; q.Enqueue(x * WORLD_H + y); }

            int[] dxs = { -1, 0, 1, -1, 1, -1, 0, 1 };
            int[] dys = { -1, -1, -1, 0, 0, 1, 1, 1 };

            while (q.Count > 0)
            {
                int code = q.Dequeue();
                int cx = code / WORLD_H, cy = code % WORLD_H;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + dxs[k], ny = cy + dys[k];
                    if (nx < 0 || nx >= WORLD_W || ny < 0 || ny >= WORLD_H) continue;
                    if (vis[nx, ny]) continue;
                    Block nb = world[nx, ny];
                    if (nb == Block.Wood || nb == Block.Leaves)
                    {
                        vis[nx, ny] = true;
                        q.Enqueue(nx * WORLD_H + ny);
                    }
                }
            }
            for (int x = 0; x < WORLD_W; x++)
                for (int y = 0; y < WORLD_H; y++)
                    if (world[x, y] == Block.Leaves && !vis[x, y]) world[x, y] = Block.Air;
        }

        void SpawnPlayer()
        {
            int sx = WORLD_W / 2;
            player = new Player { X = sx * TILE, Y = (surfaceY[sx] - 4) * TILE };
            playerHP = maxHP;
            invulnTimer = 2f;
            timeSinceLastDamage = 10f;
            hpRegenAccum = 0f;
            knockbackTimer = 0f;
        }

        bool AddToInventory(Block b, int count)
        {
            for (int i = 0; i < 24; i++)
                if (invSlots[i].IsBlock() && invSlots[i].block == b) { invSlots[i].count += count; return true; }
            for (int i = 0; i < 24; i++)
                if (invSlots[i].IsEmpty()) { invSlots[i] = new InvSlot(b, count); return true; }
            return false;
        }

        float GetTimeOfDay()
        {
            return ((float)(DateTime.Now - startTime).TotalSeconds % DAY_LENGTH) / DAY_LENGTH;
        }

        float GetLightLevel(float timeOfDay)
        {
            if (timeOfDay < 0.20f) return timeOfDay / 0.20f;
            if (timeOfDay < 0.50f) return 1f;
            if (timeOfDay < 0.70f) return 1f - (timeOfDay - 0.50f) / 0.20f;
            return 0f;
        }

        void ShowFloatingText(string text, Color color)
        {
            floatingText = text;
            floatingTextColor = color;
            floatingTextTimer = 1.2f;
            floatingTextY = LogicalH * 0.42f;
        }

        // ================= ЦИКЛ =================
        void GameUpdate()
        {
            float dt = (float)(DateTime.Now - lastTick).TotalSeconds;
            lastTick = DateTime.Now;
            if (dt > 0.05f) dt = 0.05f;

            fpsFrames++;
            fpsTimer += dt;
            if (fpsTimer >= 0.5f)
            {
                fpsDisplay = (int)(fpsFrames / fpsTimer);
                fpsFrames = 0;
                fpsTimer = 0f;
            }

            if (state == GameState.Menu || state == GameState.Settings)
            {
                menuTime += dt;
                UpdateMenuHover();
                Invalidate();
                return;
            }

            if (state == GameState.Inventory)
            {
                UpdateInventoryHover();
                if (floatingTextTimer > 0)
                {
                    floatingTextTimer -= dt;
                    floatingTextY -= 25f * dt;
                }
                Invalidate();
                return;
            }

            walkTime += dt;
            timeSinceLastDamage += dt;
            if (invulnTimer > 0) invulnTimer -= dt;
            if (attackCooldown > 0) attackCooldown -= dt;
            if (damageFlash > 0) damageFlash = Math.Max(0, damageFlash - dt * 3f);
            if (floatingTextTimer > 0)
            {
                floatingTextTimer -= dt;
                floatingTextY -= 25f * dt;
            }

            float moveX = 0;
            if (pressed.Contains(Keys.A) || pressed.Contains(Keys.Left)) moveX -= 1;
            if (pressed.Contains(Keys.D) || pressed.Contains(Keys.Right)) moveX += 1;
            if (knockbackTimer > 0) knockbackTimer -= dt;
            else
            {
                player.VX = moveX * 300;
                if (moveX > 0) facing = 1;
                else if (moveX < 0) facing = -1;
            }

            if ((pressed.Contains(Keys.Space) || pressed.Contains(Keys.W) || pressed.Contains(Keys.Up)) && player.OnGround)
            {
                player.VY = -580;
                player.OnGround = false;
            }

            player.VY += 1800 * dt;
            if (player.VY > 1400) player.VY = 1400;

            player.X += player.VX * dt;
            CollideX();

            float preVY = player.VY;
            player.Y += player.VY * dt;
            CollideY(preVY);

            if (player.Y > WORLD_H * TILE + 200) SpawnPlayer();

            if (timeSinceLastDamage > 4f && playerHP < maxHP)
            {
                hpRegenAccum += 20 * dt;
                if (hpRegenAccum >= 1f)
                {
                    int heal = (int)hpRegenAccum;
                    hpRegenAccum -= heal;
                    playerHP = Math.Min(maxHP, playerHP + heal);
                }
            }
            else hpRegenAccum = 0f;

            if (playerHP <= 0) SpawnPlayer();

            UpdateMobs(dt);
            UpdateZombies(dt);
            if (playerHP <= 0) SpawnPlayer();
            UpdateParticles(dt);

            camX = player.X + Player.W / 2f - LogicalW / 2f;
            camY = player.Y + Player.H / 2f - LogicalH / 2f;

            HandleMouse(dt);
            Invalidate();
        }

        void UpdateParticles(float dt)
        {
            if (!UseParticles)
            {
                if (particles.Count > 0) particles.Clear();
                return;
            }

            particleTimer -= dt;
            if (particleTimer <= 0f && particles.Count < MaxParticles)
            {
                particleTimer = Q >= 4 ? 0.05f : 0.12f;
                float px = camX + (float)rnd.NextDouble() * LogicalW;
                int tx = (int)(px / TILE);
                if (tx >= 0 && tx < WORLD_W)
                {
                    float py = (surfaceY[tx] - 1) * TILE;
                    var p = new Particle
                    {
                        X = px,
                        Y = py,
                        VX = (float)(rnd.NextDouble() * 40 - 20),
                        VY = 20 + (float)rnd.NextDouble() * 30,
                        Life = 3f + (float)rnd.NextDouble() * 2f,
                        Color = rnd.Next(3) == 0 ? Color.FromArgb(120, 80, 40) : Color.FromArgb(60, 140, 60)
                    };
                    particles.Add(p);
                }
            }

            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.X += p.VX * dt;
                p.Y += p.VY * dt;
                p.Life -= dt;
                if (p.Life <= 0) { particles.RemoveAt(i); continue; }
                particles[i] = p;
            }
        }

        void UpdateMenuHover()
        {
            Point mp = LogicalMouse();
            if (state == GameState.Menu)
            {
                hoverPlay = btnPlay.Contains(mp);
                hoverSettings = btnSettings.Contains(mp);
                hoverQuit = btnQuit.Contains(mp);
            }
            else
            {
                hoverBack = btnBack.Contains(mp);
                hoverFps = btnFpsToggle.Contains(mp);
                hoverGraphicsMinus = btnGraphicsMinus.Contains(mp);
                hoverGraphicsPlus = btnGraphicsPlus.Contains(mp);
                hoverInvMainMenu = btnInvMainMenu.Contains(mp);
            }
        }

        void UpdateInventoryHover()
        {
            Point mp = LogicalMouse();
            hoverInvSettings = btnInvSettings.Contains(mp);
            hoverInvMainMenu = btnInvMainMenu.Contains(mp);
        }

        void CollideX()
        {
            if (player.X < 0) { player.X = 0; player.VX = 0; return; }
            if (player.X + Player.W > WORLD_W * TILE) { player.X = WORLD_W * TILE - Player.W; player.VX = 0; return; }
            if (player.VX == 0) return;

            int x1 = (int)(player.X / TILE);
            int x2 = (int)((player.X + Player.W - 1) / TILE);
            int y1 = (int)(player.Y / TILE);
            int y2 = (int)((player.Y + Player.H - 1) / TILE);

            for (int y = y1; y <= y2; y++)
                for (int x = x1; x <= x2; x++)
                {
                    if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;
                    if (world[x, y] != Block.Air)
                    {
                        if (player.VX > 0) player.X = x * TILE - Player.W;
                        else player.X = (x + 1) * TILE;
                        player.VX = 0;
                        return;
                    }
                }
        }

        void CollideY(float preVY)
        {
            int x1 = (int)(player.X / TILE);
            int x2 = (int)((player.X + Player.W - 1) / TILE);
            int y1 = (int)(player.Y / TILE);
            int y2 = (int)((player.Y + Player.H - 1) / TILE);

            player.OnGround = false;
            for (int y = y1; y <= y2; y++)
                for (int x = x1; x <= x2; x++)
                {
                    if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;
                    if (world[x, y] != Block.Air)
                    {
                        if (player.VY > 0)
                        {
                            player.Y = y * TILE - Player.H;
                            player.OnGround = true;
                            if (preVY > 800)
                            {
                                int dmg = (int)((preVY - 800) / 25);
                                playerHP -= dmg;
                                timeSinceLastDamage = 0f;
                            }
                        }
                        else if (player.VY < 0)
                        {
                            player.Y = (y + 1) * TILE;
                        }
                        player.VY = 0;
                        return;
                    }
                }
        }

        // ================= СЛИЗНИ =================
        void UpdateMobs(float dt)
        {
            float tod = GetTimeOfDay();
            float light = GetLightLevel(tod);

            if (light < 0.35f && mobs.Count < 10)
            {
                mobSpawnTimer -= dt;
                if (mobSpawnTimer <= 0)
                {
                    mobSpawnTimer = 3f + (float)rnd.NextDouble() * 3f;
                    int side = rnd.Next(2) == 0 ? -1 : 1;
                    int worldTileX = (int)((player.X + Player.W / 2) / TILE) + side * (15 + rnd.Next(15));
                    if (worldTileX > 3 && worldTileX < WORLD_W - 3)
                    {
                        float mx = worldTileX * TILE;
                        float my = (surfaceY[worldTileX] - 2) * TILE;
                        mobs.Add(new Mob { X = mx, Y = my, JumpTimer = (float)rnd.NextDouble() * 1.5f });
                    }
                }
            }

            foreach (var m in mobs)
            {
                if (m.Dead) continue;

                if (light > 0.6f)
                {
                    m.HP -= 25 * dt;
                    if (m.HP <= 0) { m.HP = 0; m.Dead = true; continue; }
                }

                m.VY += 1800 * dt;
                if (m.VY > 1200) m.VY = 1200;

                m.JumpTimer -= dt;
                if (m.OnGround && m.JumpTimer <= 0)
                {
                    float dx = (player.X + Player.W / 2) - (m.X + Mob.W / 2);
                    m.Facing = dx >= 0 ? 1 : -1;
                    m.VX = m.Facing * 160;
                    m.VY = -420;
                    m.OnGround = false;
                    m.JumpTimer = 1.2f + (float)rnd.NextDouble() * 1.5f;
                }

                float nx = m.X + m.VX * dt;
                if (m.VX != 0)
                {
                    int mx1 = (int)(nx / TILE);
                    int mx2 = (int)((nx + Mob.W - 1) / TILE);
                    int my1 = (int)(m.Y / TILE);
                    int my2 = (int)((m.Y + Mob.H - 1) / TILE);
                    bool hit = false;
                    for (int y = my1; y <= my2 && !hit; y++)
                        for (int x = mx1; x <= mx2 && !hit; x++)
                        {
                            if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;
                            if (world[x, y] != Block.Air) hit = true;
                        }
                    if (!hit) m.X = nx;
                    else m.VX = 0;
                }

                float ny = m.Y + m.VY * dt;
                m.OnGround = false;
                {
                    int mx1 = (int)(m.X / TILE);
                    int mx2 = (int)((m.X + Mob.W - 1) / TILE);
                    int my1 = (int)(ny / TILE);
                    int my2 = (int)((ny + Mob.H - 1) / TILE);
                    bool hit = false;
                    for (int y = my1; y <= my2 && !hit; y++)
                        for (int x = mx1; x <= mx2 && !hit; x++)
                        {
                            if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;
                            if (world[x, y] != Block.Air) hit = true;
                        }
                    if (!hit) m.Y = ny;
                    else
                    {
                        if (m.VY > 0) { m.Y = (int)(m.Y / TILE + 1) * TILE - Mob.H; m.OnGround = true; }
                        else m.Y = (int)(m.Y / TILE) * TILE;
                        m.VY = 0;
                    }
                }

                if (m.Y > WORLD_H * TILE + 100) { m.Dead = true; continue; }
                if (m.DamageCooldown > 0) m.DamageCooldown -= dt;

                if (invulnTimer <= 0 && m.DamageCooldown <= 0)
                {
                    if (m.X < player.X + Player.W && m.X + Mob.W > player.X &&
                        m.Y < player.Y + Player.H && m.Y + Mob.H > player.Y)
                    {
                        playerHP -= 12;
                        timeSinceLastDamage = 0f;
                        invulnTimer = 0.8f;
                        damageFlash = 1f;
                        m.DamageCooldown = 1.0f;
                        float kdx = (player.X + Player.W / 2) - (m.X + Mob.W / 2);
                        player.VX = Math.Sign(kdx) * 260;
                        player.VY = -220;
                        player.OnGround = false;
                        knockbackTimer = 0.25f;
                    }
                }
            }

            mobs.RemoveAll(m => m.Dead);
        }

        // ================= ЗОМБИ =================
        void UpdateZombies(float dt)
        {
            float tod = GetTimeOfDay();
            float light = GetLightLevel(tod);

            if (light < 0.35f && zombies.Count < 14)
            {
                zombieSpawnTimer -= dt;
                if (zombieSpawnTimer <= 0)
                {
                    zombieSpawnTimer = 4f + (float)rnd.NextDouble() * 3f;
                    int side = rnd.Next(2) == 0 ? -1 : 1;
                    int worldTileX = (int)((player.X + Player.W / 2) / TILE) + side * (18 + rnd.Next(18));
                    if (worldTileX > 3 && worldTileX < WORLD_W - 3)
                    {
                        int type = rnd.Next(5);
                        float mx = worldTileX * TILE;
                        float my = (surfaceY[worldTileX] - 3) * TILE;
                        zombies.Add(new Zombie
                        {
                            X = mx, Y = my,
                            HP = ZombieHP[type], MaxHP = ZombieHP[type],
                            Type = type,
                            JumpCooldown = (float)rnd.NextDouble() * 0.5f
                        });
                    }
                }
            }

            foreach (var z in zombies)
            {
                if (z.Dead)
                {
                    z.DeathTimer -= dt;
                    continue;
                }

                if (light > 0.6f)
                {
                    z.HP -= 30 * dt;
                    if (z.HP <= 0)
                    {
                        z.HP = 0;
                        z.Dead = true;
                        z.DeathTimer = 4f;
                        continue;
                    }
                }

                z.VY += 1800 * dt;
                if (z.VY > 1200) z.VY = 1200;

                float dxToPlayer = (player.X + Player.W / 2) - (z.X + Zombie.W / 2);
                z.Facing = dxToPlayer >= 0 ? 1 : -1;

                if (z.OnGround)
                {
                    z.VX = z.Facing * ZombieSpeed[z.Type];
                    z.WalkPhase += dt * 10f;
                }

                if (z.JumpCooldown > 0) z.JumpCooldown -= dt;

                float nx = z.X + z.VX * dt;
                if (z.VX != 0)
                {
                    int mx1 = (int)(nx / TILE);
                    int mx2 = (int)((nx + Zombie.W - 1) / TILE);
                    int my1 = (int)(z.Y / TILE);
                    int my2 = (int)((z.Y + Zombie.H - 1) / TILE);
                    bool hit = false;
                    for (int y = my1; y <= my2 && !hit; y++)
                        for (int x = mx1; x <= mx2 && !hit; x++)
                        {
                            if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;
                            if (world[x, y] != Block.Air) hit = true;
                        }
                    if (!hit) z.X = nx;
                    else
                    {
                        if (z.OnGround && z.JumpCooldown <= 0)
                        {
                            z.VY = -450;
                            z.OnGround = false;
                            z.JumpCooldown = 0.6f;
                        }
                        z.VX = 0;
                    }
                }

                float ny = z.Y + z.VY * dt;
                z.OnGround = false;
                {
                    int mx1 = (int)(z.X / TILE);
                    int mx2 = (int)((z.X + Zombie.W - 1) / TILE);
                    int my1 = (int)(ny / TILE);
                    int my2 = (int)((ny + Zombie.H - 1) / TILE);
                    bool hit = false;
                    for (int y = my1; y <= my2 && !hit; y++)
                        for (int x = mx1; x <= mx2 && !hit; x++)
                        {
                            if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;
                            if (world[x, y] != Block.Air) hit = true;
                        }
                    if (!hit) z.Y = ny;
                    else
                    {
                        if (z.VY > 0) { z.Y = (int)(z.Y / TILE + 1) * TILE - Zombie.H; z.OnGround = true; }
                        else z.Y = (int)(z.Y / TILE) * TILE;
                        z.VY = 0;
                    }
                }

                if (z.Y > WORLD_H * TILE + 100)
                {
                    z.Dead = true;
                    z.DeathTimer = 0.1f;
                    continue;
                }
                if (z.DamageCooldown > 0) z.DamageCooldown -= dt;

                if (invulnTimer <= 0 && z.DamageCooldown <= 0)
                {
                    if (z.X < player.X + Player.W && z.X + Zombie.W > player.X &&
                        z.Y < player.Y + Player.H && z.Y + Zombie.H > player.Y)
                    {
                        playerHP -= ZombieDamage[z.Type];
                        timeSinceLastDamage = 0f;
                        invulnTimer = 0.8f;
                        damageFlash = 1f;
                        z.DamageCooldown = 1.0f;
                        float kdx = (player.X + Player.W / 2) - (z.X + Zombie.W / 2);
                        player.VX = Math.Sign(kdx) * 260;
                        player.VY = -220;
                        player.OnGround = false;
                        knockbackTimer = 0.25f;
                    }
                }
            }

            zombies.RemoveAll(z => z.Dead && z.DeathTimer <= 0f);
        }

        // ================= МЫШЬ / КОПАНИЕ =================
        bool HoldingPickaxe()
        {
            var s = invSlots[selectedSlot];
            return s != null && s.tool == ToolType.Pickaxe;
        }

        void HandleMouse(float dt)
        {
            Point mp = LogicalMouse();
            float wmx = mp.X + camX;
            float wmy = mp.Y + camY;

            if (leftDown && attackCooldown <= 0 && HoldingPickaxe())
            {
                foreach (var m in mobs)
                {
                    if (m.Dead) continue;
                    if (wmx >= m.X && wmx <= m.X + Mob.W && wmy >= m.Y && wmy <= m.Y + Mob.H)
                    {
                        float pdx = (m.X + Mob.W / 2) - (player.X + Player.W / 2);
                        float pdy = (m.Y + Mob.H / 2) - (player.Y + Player.H / 2);
                        if (pdx * pdx + pdy * pdy < 180 * 180)
                        {
                            m.HP -= 25;
                            if (m.HP <= 0) { m.HP = 0; m.Dead = true; }
                            attackCooldown = 0.35f;
                            return;
                        }
                    }
                }
                foreach (var z in zombies)
                {
                    if (z.Dead) continue;
                    if (wmx >= z.X && wmx <= z.X + Zombie.W && wmy >= z.Y && wmy <= z.Y + Zombie.H)
                    {
                        float pdx = (z.X + Zombie.W / 2) - (player.X + Player.W / 2);
                        float pdy = (z.Y + Zombie.H / 2) - (player.Y + Player.H / 2);
                        if (pdx * pdx + pdy * pdy < 180 * 180)
                        {
                            z.HP -= 25;
                            if (z.HP <= 0)
                            {
                                z.HP = 0;
                                z.Dead = true;
                                z.DeathTimer = 4f;
                            }
                            attackCooldown = 0.35f;
                            return;
                        }
                    }
                }
            }

            int tx = (int)(wmx / TILE);
            int ty = (int)(wmy / TILE);

            float ptxCenter = (player.X + Player.W / 2f) / TILE;
            float ptyCenter = (player.Y + Player.H / 2f) / TILE;
            float dd_x = (tx + 0.5f) - ptxCenter;
            float dd_y = (ty + 0.5f) - ptyCenter;
            bool inRange = (dd_x * dd_x + dd_y * dd_y) <= MAX_MINE_RANGE * MAX_MINE_RANGE;

            if (leftDown && HoldingPickaxe() && inRange && tx >= 0 && tx < WORLD_W && ty >= 0 && ty < WORLD_H
                && !IsPlayerTile(tx, ty) && world[tx, ty] != Block.Air)
            {
                if (tx != miningTx || ty != miningTy)
                {
                    miningTx = tx; miningTy = ty;
                    miningProgress = 0f;
                    miningRequired = GetBlockMineTime(world[tx, ty]);
                }
                miningProgress += dt;
                if (miningProgress >= miningRequired)
                {
                    Block cur = world[tx, ty];
                    if (AddToInventory(cur, 1))
                    {
                        world[tx, ty] = Block.Air;
                        miningTx = -1; miningTy = -1;
                        miningProgress = 0f;
                    }
                    else
                    {
                        miningProgress = 0f;
                        if (floatingTextTimer <= 0)
                            ShowFloatingText("Инвентарь полон!", Color.FromArgb(255, 220, 120, 120));
                    }
                }
            }
            else
            {
                miningTx = -1; miningTy = -1;
                miningProgress = 0f;
            }

            if (rightDown && inRange && tx >= 0 && tx < WORLD_W && ty >= 0 && ty < WORLD_H
                && !IsPlayerTile(tx, ty) && world[tx, ty] == Block.Air)
            {
                var s = invSlots[selectedSlot];
                if (s != null && s.IsBlock() && s.block != Block.Air && s.count > 0)
                {
                    world[tx, ty] = s.block;
                    s.count--;
                    if (s.count <= 0) invSlots[selectedSlot] = new InvSlot();
                }
            }
        }

        bool IsPlayerTile(int tx, int ty)
        {
            int ptx1 = (int)(player.X / TILE);
            int ptx2 = (int)((player.X + Player.W - 1) / TILE);
            int pty1 = (int)(player.Y / TILE);
            int pty2 = (int)((player.Y + Player.H - 1) / TILE);
            return tx >= ptx1 && tx <= ptx2 && ty >= pty1 && ty <= pty2;
        }

        // ================= ОТРИСОВКА =================
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(uiScale, uiScale);
            g.InterpolationMode = UseHighQualityInterp ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.None;

            if (state == GameState.Menu) { DrawMainMenu(g); return; }
            if (state == GameState.Settings) { DrawSettings(g); return; }

            int W = LogicalW, H = LogicalH;
            float t = (float)(DateTime.Now - startTime).TotalSeconds;
            float tod = GetTimeOfDay();
            float light = GetLightLevel(tod);

            if (UseSkyGradient)
            {
                if (Math.Abs(light - lastSkyLight) > 0.005f || skyBrush == null)
                {
                    Color top = LerpColor(Color.FromArgb(10, 15, 35), Color.FromArgb(85, 155, 230), light);
                    Color bot = LerpColor(Color.FromArgb(25, 35, 60), Color.FromArgb(185, 222, 248), light);
                    skyBrush?.Dispose();
                    skyBrush = new LinearGradientBrush(new Rectangle(0, 0, W, H), top, bot, 90f);
                    lastSkyLight = light;
                }
                g.FillRectangle(skyBrush, 0, 0, W, H);
            }
            else g.Clear(Color.FromArgb(120, 180, 235));

            if (UseStars && light < 0.5f)
            {
                int starAlpha = (int)((0.5f - light) * 2f * 220f);
                using (var sb = new SolidBrush(Color.FromArgb(starAlpha, 255, 255, 255)))
                {
                    for (int i = 0; i < StarCount; i++)
                    {
                        float sx = Hash(i, 1) * W;
                        float sy = Hash(i, 2) * H * 0.55f;
                        g.FillRectangle(sb, sx, sy, 2, 2);
                    }
                }
            }

            if (UseSunCore && light > 0.3f)
            {
                float sunX = (tod / 0.7f) * W;
                float sunY = H * 0.15f + (float)Math.Abs(tod - 0.35f) * H * 0.6f;
                float alpha = (light - 0.3f) / 0.7f;
                if (UseSunMoonGlow)
                    using (var glow = new SolidBrush(Color.FromArgb((int)(40 * alpha), 255, 240, 170)))
                        g.FillEllipse(glow, sunX - 90, sunY - 90, 180, 180);
                using (var core = new SolidBrush(Color.FromArgb((int)(255 * alpha), 255, 250, 215)))
                    g.FillEllipse(core, sunX - 36, sunY - 36, 72, 72);
            }
            else if (light > 0.5f) g.FillRectangle(Brushes.Yellow, W - 160, 40, 60, 60);

            if (UseMoonCore && light < 0.7f)
            {
                float moonT = (tod - 0.5f) / 0.5f;
                if (moonT < 0) moonT += 1f;
                float moonX = moonT * W;
                float moonY = H * 0.15f + (float)Math.Abs(moonT - 0.5f) * H * 0.5f;
                float alpha = (0.7f - light) / 0.7f;
                using (var core = new SolidBrush(Color.FromArgb((int)(240 * alpha), 230, 230, 250)))
                    g.FillEllipse(core, moonX - 32, moonY - 32, 64, 64);
                using (var cut = new SolidBrush(LerpColor(Color.FromArgb(15, 20, 40), Color.FromArgb(85, 155, 230), light)))
                    g.FillEllipse(cut, moonX - 18, moonY - 36, 44, 44);
            }
            else if (light < 0.3f) g.FillRectangle(Brushes.LightGray, W - 140, 40, 50, 50);

            if (UseClouds)
            {
                int cloudCount = CloudCount;
                for (int i = 0; i < cloudCount; i++)
                {
                    float span = W + 500f;
                    float cx;
                    if (UseParallaxClouds) cx = (i * 337f + t * 10f - camX * 0.12f) % span;
                    else cx = (i * 337f + t * 10f) % span;
                    if (cx < 0) cx += span;
                    cx -= 250f;
                    float cy = 45 + (i % 3) * 60 + (float)Math.Sin(i * 1.7f) * 18;
                    DrawCloud(g, cx, cy, light, UseCloudDetails);
                }
            }

            if (UseHills)
            {
                DrawHills(g, 0.25f, 60f, -40f, LerpColor(Color.FromArgb(30, 40, 65), Color.FromArgb(172, 200, 224), light));
                DrawHills(g, 0.40f, 42f, 0f, LerpColor(Color.FromArgb(20, 28, 50), Color.FromArgb(148, 180, 208), light));
            }

            int camXi = (int)Math.Floor(camX);
            int camYi = (int)Math.Floor(camY);
            int startX = camXi / TILE - 1;
            int startY = camYi / TILE - 1;
            int endX = (camXi + W) / TILE + 1;
            int endY = (camYi + H) / TILE + 1;

            float ptx = (player.X + Player.W / 2f) / TILE;
            float pty = (player.Y + Player.H / 2f) / TILE;

            var lightSources = new List<(float tx, float ty, float radius)>();
            lightSources.Add((ptx, pty, 9f));
            for (int ly = startY; ly < endY; ly++)
                for (int lx = startX; lx < endX; lx++)
                {
                    if (lx < 0 || lx >= WORLD_W || ly < 0 || ly >= WORLD_H) continue;
                    if (world[lx, ly] == Block.Torch)
                        lightSources.Add((lx + 0.5f, ly + 0.5f, 7f));
                }

            for (int y = startY; y < endY; y++)
                for (int x = startX; x < endX; x++)
                {
                    if (x < 0 || x >= WORLD_W || y < 0 || y >= WORLD_H) continue;

                    Block b = world[x, y];
                    int sx = x * TILE - camXi;
                    int sy = y * TILE - camYi;
                    int depth = y - surfaceY[x];
                    bool below = depth > 0;

                    if (b == Block.Air)
                    {
                        if (below && UseDepthShade) g.FillRectangle(caveBgBrush, sx, sy, TILE, TILE);
                        else if (below) g.FillRectangle(Brushes.Black, sx, sy, TILE, TILE);
                    }
                    else
                    {
                        Bitmap[] variants = texVariants[b];
                        int v = 0;
                        if (UseTextureVariants)
                            v = (int)(Hash(x * 3 + 11, y * 5 + 7) * variants.Length) % variants.Length;
                        g.DrawImage(variants[v], new Rectangle(sx, sy, TILE, TILE));
                    }

                    if (UseDepthShade && below && b != Block.Torch)
                    {
                        float a = depth * 1.5f;
                        if (a > 140f) a = 140f;
                        if (a > 0f)
                        {
                            float bestMul = 1f;
                            foreach (var ls in lightSources)
                            {
                                float ddx = x + 0.5f - ls.tx, ddy = y + 0.5f - ls.ty;
                                float d2 = ddx * ddx + ddy * ddy;
                                if (d2 < ls.radius * ls.radius)
                                {
                                    float d = (float)Math.Sqrt(d2);
                                    float localMul = d / ls.radius;
                                    if (localMul < bestMul) bestMul = localMul;
                                }
                            }
                            a *= bestMul * 0.85f + 0.15f;
                            int ai = (int)a;
                            if (ai > 0) g.FillRectangle(shadeBrushes[ai], sx, sy, TILE, TILE);
                        }
                    }
                }

            if (UseParticles)
            {
                foreach (var p in particles)
                {
                    int px = (int)(p.X - camX);
                    int py = (int)(p.Y - camY);
                    if (px < -4 || px > W + 4 || py < -4 || py > H + 4) continue;
                    using (var b = new SolidBrush(p.Color))
                        g.FillRectangle(b, px, py, 3, 3);
                }
            }

            foreach (var m in mobs) DrawMob(g, m);
            foreach (var z in zombies) DrawZombie(g, z);
            DrawPlayer(g);

            Point mp = LogicalMouse();
            int tx = (int)((mp.X + camX) / TILE);
            int ty = (int)((mp.Y + camY) / TILE);
            int cxr = tx * TILE - camXi;
            int cyr = ty * TILE - camYi;

            if (state == GameState.Playing)
            {
                float dd_x = (tx + 0.5f) - ptx;
                float dd_y = (ty + 0.5f) - pty;
                bool inRange = (dd_x * dd_x + dd_y * dd_y) <= MAX_MINE_RANGE * MAX_MINE_RANGE;

                Color rectCol;
                if (!HoldingPickaxe() || !inRange) rectCol = Color.FromArgb(150, 200, 200, 200);
                else rectCol = Color.FromArgb(200, 255, 230, 60);

                using (Pen p = new Pen(rectCol, 2))
                    g.DrawRectangle(p, cxr, cyr, TILE, TILE);

                if (miningTx == tx && miningTy == ty && miningProgress > 0 && miningRequired > 0)
                {
                    float prog = Math.Min(1f, miningProgress / miningRequired);
                    using (var bg = new SolidBrush(Color.FromArgb(180, 0, 0, 0)))
                        g.FillRectangle(bg, cxr, cyr - 8, TILE, 5);
                    using (var fill = new SolidBrush(Color.FromArgb(255, 240, 200, 40)))
                        g.FillRectangle(fill, cxr, cyr - 8, (int)(TILE * prog), 5);
                }
            }

            if (damageFlash > 0)
            {
                int fa = (int)(Math.Min(1f, damageFlash) * 110f);
                using (var fb = new SolidBrush(Color.FromArgb(fa, 190, 20, 20)))
                    g.FillRectangle(fb, 0, 0, W, H);
            }

            DrawHUD(g, light);

            if (state == GameState.Inventory)
                DrawInventory(g);

            DrawFloatingText(g);
        }

        void DrawFloatingText(Graphics g)
        {
            if (floatingTextTimer <= 0 || string.IsNullOrEmpty(floatingText)) return;

            float alpha = Math.Min(1f, floatingTextTimer * 2f);
            int a = (int)(alpha * 255);
            a = Clamp(a, 0, 255);

            using (var b = new SolidBrush(Color.FromArgb(a, floatingTextColor)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            using (var f = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.DrawString(floatingText, f, b, LogicalW / 2f, floatingTextY, sf);
            }
        }

        void DrawCloud(Graphics g, float x, float y, float light, bool detailed)
        {
            int alpha = (int)(90 + 135 * light);
            using (var br = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
            {
                if (detailed)
                {
                    g.FillEllipse(br, x, y, 95, 28);
                    g.FillEllipse(br, x + 26, y - 14, 82, 34);
                    g.FillEllipse(br, x + 60, y - 2, 100, 28);
                    g.FillEllipse(br, x + 18, y + 10, 92, 20);
                }
                else
                {
                    g.FillRectangle(br, x, y, 120, 30);
                }
            }
        }

        void DrawInventory(Graphics g)
        {
            int W = LogicalW, H = LogicalH;

            using (var dim = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                g.FillRectangle(dim, 0, 0, W, H);

            if (craftResultDirty)
            {
                UpdateCraftResult();
                craftResultDirty = false;
            }

            for (int i = 0; i < 24; i++)
            {
                DrawSlot(g, invRects[i], invSlots[i], (i < 10 ? (i == 9 ? "0" : (i + 1).ToString()) : ""));
            }

            using (var titleF = new Font("Segoe UI", 16, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("КРАФТ 2×2", titleF, Brushes.White, craftLabelRect.X, craftLabelRect.Y);

            for (int i = 0; i < 4; i++)
                DrawSlot(g, craftRects[i], craftSlots[i], "");

            using (var af = new Font("Segoe UI", 28, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("→", af, Brushes.Yellow, craftResultRect.X - 36, craftResultRect.Y + 10);

            DrawSlot(g, craftResultRect, craftResultSlot, "");
            if (!craftResultSlot.IsEmpty())
            {
                using (var p = new Pen(Color.FromArgb(255, 255, 200, 50), 3))
                    g.DrawRectangle(p, craftResultRect);
            }

            int rx = craftResultRect.Right + 40;
            int ry = craftLabelRect.Y;
            using (var hf = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Рецепты:", hf, Brushes.LightYellow, rx, ry);
            ry += 22;
            using (var rf = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                foreach (var rec in recipes)
                {
                    string line = rec.name + "  (";
                    for (int k = 0; k < rec.needs.Length; k++)
                    {
                        if (k > 0) line += " + ";
                        line += rec.counts[k] + " " + BlockName(rec.needs[k]);
                    }
                    line += ")";
                    g.DrawString(line, rf, Brushes.White, rx, ry);
                    ry += 18;
                }
            }

            using (var hf = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                g.DrawString("ЛКМ — взять/положить   ПКМ — по одной/половина", hf, Brushes.LightGray, 24, invRects[18].Bottom + 12);
                g.DrawString("Положи ресурсы в сетку 2×2 → забери результат", hf, Brushes.LightGreen, 24, invRects[18].Bottom + 30);
                g.DrawString("Esc — закрыть", hf, Brushes.White, 24, invRects[18].Bottom + 48);
            }

            DrawModernButton(g, btnInvSettings, "⚙  Настройки", hoverInvSettings, Color.FromArgb(60, 110, 180), Color.FromArgb(40, 85, 145));
            DrawModernButton(g, btnInvMainMenu, "В меню", hoverInvMainMenu, Color.FromArgb(140, 90, 55), Color.FromArgb(110, 70, 40));

            if (heldSlot != null)
            {
                Point mp = LogicalMouse();
                if (heldSlot.tool == ToolType.Pickaxe)
                    DrawPickaxeIcon(g, mp.X + 4, mp.Y + 4, 40);
                else if (heldSlot.IsBlock() && texVariants.ContainsKey(heldSlot.block))
                {
                    Bitmap bmp = texVariants[heldSlot.block][0];
                    g.DrawImage(bmp, new Rectangle(mp.X + 4, mp.Y + 4, 40, 40));
                }
                if (heldSlot.IsBlock() && heldSlot.count > 0)
                    g.DrawString(heldSlot.count.ToString(), Font, Brushes.White, mp.X + 4, mp.Y + 40);
            }
        }

        void DrawSlot(Graphics g, Rectangle r, InvSlot sl, string badge)
        {
            using (var bg = new SolidBrush(Color.FromArgb(225, 30, 30, 45)))
                g.FillRectangle(bg, r);
            using (var p = new Pen(Color.FromArgb(200, 180, 180, 210), 2))
                g.DrawRectangle(p, r);

            if (sl != null && sl.tool == ToolType.Pickaxe)
            {
                DrawPickaxeIcon(g, r.X + 10, r.Y + 10, r.Width - 20);
            }
            else if (sl != null && sl.IsBlock() && sl.block != Block.Air && sl.count > 0)
            {
                if (texVariants.ContainsKey(sl.block))
                {
                    Bitmap bmp = texVariants[sl.block][0];
                    g.DrawImage(bmp, new Rectangle(r.X + 10, r.Y + 10, r.Width - 20, r.Height - 20));
                }
                using (var tb = new SolidBrush(Color.White))
                    g.DrawString(sl.count.ToString(), Font, tb, r.X + 4, r.Y + r.Height - 18);
            }
            if (!string.IsNullOrEmpty(badge))
                g.DrawString(badge, Font, Brushes.Gray, r.X + 3, r.Y + 2);
        }

        static string BlockName(Block b)
        {
            switch (b)
            {
                case Block.Dirt: return "Земля";
                case Block.Grass: return "Трава";
                case Block.Stone: return "Камень";
                case Block.Wood: return "Дерево";
                case Block.Planks: return "Доски";
                case Block.Stick: return "Палка";
                case Block.Leaves: return "Листва";
                case Block.Sand: return "Песок";
                case Block.Coal: return "Уголь";
                case Block.Iron: return "Железо";
                case Block.Gold: return "Золото";
                case Block.Torch: return "Факел";
                case Block.Snow: return "Снег";
                case Block.Crystal: return "Кристалл";
                default: return b.ToString();
            }
        }

        void DrawPickaxeIcon(Graphics g, int x, int y, int size)
        {
            using (var handle = new Pen(Color.FromArgb(140, 90, 40), 4))
                g.DrawLine(handle, x + size * 0.25f, y + size * 0.8f, x + size * 0.7f, y + size * 0.35f);
            using (var blade = new Pen(Color.FromArgb(210, 210, 220), 5))
                g.DrawArc(blade, x + size * 0.15f, y + size * 0.15f, size * 0.7f, size * 0.7f, 200, 160);
            using (var shine = new Pen(Color.White, 2))
                g.DrawArc(shine, x + size * 0.2f, y + size * 0.2f, size * 0.6f, size * 0.6f, 210, 60);
        }

        void DrawZombie(Graphics g, Zombie z)
        {
            int sx = (int)(z.X - camX);
            int sy = (int)(z.Y - camY);

            if (z.Dead)
            {
                if (zombieDeadFrames[z.Type] != null)
                {
                    var bmp = zombieDeadFrames[z.Type];
                    if (z.Facing < 0)
                        g.DrawImage(bmp, new Rectangle(sx + Zombie.W, sy, -Zombie.W, Zombie.H));
                    else
                        g.DrawImage(bmp, new Rectangle(sx, sy, Zombie.W, Zombie.H));
                }
                else
                {
                    using (var b = new SolidBrush(ZombieColor[z.Type]))
                        g.FillRectangle(b, sx, sy + Zombie.H - 12, Zombie.W, 12);
                }
                return;
            }

            if (zombieWalkFrames[z.Type] != null && zombieWalkFrames[z.Type][0] != null)
            {
                int frame = z.OnGround ? (((int)(z.WalkPhase * 0.6f) % 4) + 4) % 4 : 0;
                var bmp = zombieWalkFrames[z.Type][frame];
                if (bmp != null)
                {
                    if (z.Facing < 0)
                        g.DrawImage(bmp, new Rectangle(sx + Zombie.W, sy, -Zombie.W, Zombie.H));
                    else
                        g.DrawImage(bmp, new Rectangle(sx, sy, Zombie.W, Zombie.H));
                }
            }
            else if (zombieSprites[z.Type] != null)
            {
                var bmp = zombieSprites[z.Type];
                if (z.Facing < 0)
                    g.DrawImage(bmp, new Rectangle(sx + Zombie.W, sy, -Zombie.W, Zombie.H));
                else
                    g.DrawImage(bmp, new Rectangle(sx, sy, Zombie.W, Zombie.H));
            }
            else
            {
                Color bodyCol = ZombieColor[z.Type];
                Color darkCol = Color.FromArgb(
                    Math.Max(0, bodyCol.R - 40),
                    Math.Max(0, bodyCol.G - 40),
                    Math.Max(0, bodyCol.B - 40));
                float s = Zombie.W / 16f;
                int bob = (int)(Math.Sin(z.WalkPhase) * 2f);
                int swing = (int)(Math.Sin(z.WalkPhase) * 4f);

                using (var legs = new SolidBrush(darkCol))
                {
                    g.FillRectangle(legs, sx + (int)(3 * s), sy + (int)(32 * s), (int)(4 * s), (int)(20 * s) + Math.Max(0, swing));
                    g.FillRectangle(legs, sx + (int)(9 * s), sy + (int)(32 * s), (int)(4 * s), (int)(20 * s) + Math.Max(0, -swing));
                }
                using (var body = new SolidBrush(bodyCol))
                    g.FillRectangle(body, sx + (int)(3 * s), sy + (int)(14 * s) + bob, (int)(10 * s), (int)(20 * s));
                using (var arms = new SolidBrush(bodyCol))
                {
                    int armY = sy + (int)(18 * s) + bob;
                    if (z.Facing > 0)
                    {
                        g.FillRectangle(arms, sx + (int)(12 * s), armY, (int)(8 * s), (int)(4 * s));
                        g.FillRectangle(arms, sx + (int)(12 * s), armY + (int)(6 * s), (int)(8 * s), (int)(4 * s));
                    }
                    else
                    {
                        g.FillRectangle(arms, sx - (int)(4 * s), armY, (int)(8 * s), (int)(4 * s));
                        g.FillRectangle(arms, sx - (int)(4 * s), armY + (int)(6 * s), (int)(8 * s), (int)(4 * s));
                    }
                }
                using (var head = new SolidBrush(bodyCol))
                    g.FillRectangle(head, sx + (int)(4 * s), sy + (int)(2 * s) + bob, (int)(8 * s), (int)(12 * s));
                using (var hair = new SolidBrush(darkCol))
                    g.FillRectangle(hair, sx + (int)(4 * s), sy + (int)(2 * s) + bob, (int)(8 * s), (int)(3 * s));
                int eyeX = z.Facing > 0 ? (int)(7 * s) : (int)(5 * s);
                using (var eyeW = new SolidBrush(Color.FromArgb(240, 240, 200)))
                {
                    g.FillRectangle(eyeW, sx + eyeX, sy + (int)(6 * s) + bob, (int)(2 * s), (int)(2 * s));
                    g.FillRectangle(eyeW, sx + eyeX + (int)(3 * s), sy + (int)(6 * s) + bob, (int)(2 * s), (int)(2 * s));
                }
                using (var pupil = new SolidBrush(Color.FromArgb(60, 0, 0)))
                {
                    g.FillRectangle(pupil, sx + eyeX + (int)(0.5f * s), sy + (int)(7 * s) + bob, (int)(1 * s), (int)(1 * s));
                    g.FillRectangle(pupil, sx + eyeX + (int)(3.5f * s), sy + (int)(7 * s) + bob, (int)(1 * s), (int)(1 * s));
                }
            }

            if (z.HP < z.MaxHP && !z.Dead)
            {
                int fw = Math.Max(0, (int)(Zombie.W * z.HP / z.MaxHP));
                using (var bg = new SolidBrush(Color.Black))
                    g.FillRectangle(bg, sx, sy - 8, Zombie.W, 3);
                using (var fg = new SolidBrush(Color.Red))
                    g.FillRectangle(fg, sx, sy - 8, fw, 3);
            }
        }

        void DrawMainMenu(Graphics g)
        {
            int W = LogicalW, H = LogicalH;
            titlePulse += 0.04f;

            using (var sky = new LinearGradientBrush(
                new Rectangle(0, 0, W, H),
                Color.FromArgb(12, 18, 40),
                Color.FromArgb(70, 120, 180), 90f))
                g.FillRectangle(sky, 0, 0, W, H);

            float sunPulse = 0.85f + 0.15f * (float)Math.Sin(titlePulse * 0.7f);
            int sunAlpha = (int)(40 * sunPulse);
            using (var glow = new SolidBrush(Color.FromArgb(sunAlpha, 255, 220, 140)))
                g.FillEllipse(glow, W - 320, 20, 260, 260);
            using (var glow2 = new SolidBrush(Color.FromArgb(70, 255, 240, 180)))
                g.FillEllipse(glow2, W - 250, 70, 150, 150);
            using (var core = new SolidBrush(Color.FromArgb(255, 255, 245, 210)))
                g.FillEllipse(core, W - 215, 105, 80, 80);

            for (int i = 0; i < 7; i++)
            {
                float cx = ((i * 280f + menuTime * 18f) % (W + 600)) - 300f;
                float cy = 70 + (i % 4) * 55 + (float)Math.Sin(i * 1.7f + menuTime * 0.3f) * 12;
                DrawCloud(g, cx, cy, 0.9f, true);
            }

            DrawMenuHills(g, W, H, 0.25f, 110f, H * 0.55f, Color.FromArgb(45, 70, 110));
            DrawMenuHills(g, W, H, 0.45f, 90f, H * 0.63f, Color.FromArgb(55, 95, 130));
            DrawMenuHills(g, W, H, 0.7f, 70f, H * 0.72f, Color.FromArgb(40, 80, 105));

            int groundTop = H - 130;
            using (var dirt = new LinearGradientBrush(new Rectangle(0, groundTop, W, H - groundTop),
                Color.FromArgb(110, 70, 35), Color.FromArgb(70, 45, 22), 90f))
                g.FillRectangle(dirt, 0, groundTop, W, H - groundTop);
            using (var grass = new SolidBrush(Color.FromArgb(55, 150, 55)))
                g.FillRectangle(grass, 0, groundTop, W, 16);
            using (var darkGrass = new SolidBrush(Color.FromArgb(35, 110, 35)))
                for (int x = 0; x < W; x += 20)
                    g.FillRectangle(darkGrass, x, groundTop - 5, 10, 5);

            DrawMenuTree(g, 110, groundTop, 115);
            DrawMenuTree(g, 280, groundTop, 90);
            DrawMenuTree(g, W - 200, groundTop, 130);
            DrawMenuTree(g, W - 90, groundTop, 95);

            using (var vignette = new SolidBrush(Color.FromArgb(90, 0, 0, 15)))
            {
                g.FillRectangle(vignette, 0, 0, W, 80);
                g.FillRectangle(vignette, 0, H - 100, W, 100);
            }

            string title = "TERRAFORGE";
            float pulse = 1f + 0.03f * (float)Math.Sin(titlePulse);
            using (var bigFont = new Font("Impact", 92 * pulse, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var shadow = new SolidBrush(Color.FromArgb(200, 10, 5, 20)))
            using (var outline = new SolidBrush(Color.FromArgb(255, 40, 25, 10)))
            using (var fill = new LinearGradientBrush(
                new Rectangle(W / 2 - 400, 50, 800, 120),
                Color.FromArgb(255, 255, 230, 160),
                Color.FromArgb(255, 220, 140, 40), 90f))
            using (var format = new StringFormat { Alignment = StringAlignment.Center })
            {
                float tx = W / 2, ty = 55;
                g.DrawString(title, bigFont, shadow, tx + 5, ty + 6, format);
                for (int ox = -3; ox <= 3; ox++)
                    for (int oy = -3; oy <= 3; oy++)
                        if (ox != 0 || oy != 0)
                            g.DrawString(title, bigFont, outline, tx + ox, ty + oy, format);
                g.DrawString(title, bigFont, fill, tx, ty, format);
            }

            using (var subFont = new Font("Segoe UI", 16, FontStyle.Regular))
            using (var subBrush = new SolidBrush(Color.FromArgb(220, 200, 220, 255)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString("Открытый мир • Крафт • Выживание • Зомби", subFont, subBrush, W / 2, 165, sf);

            DrawModernButton(g, btnPlay, "▶  ИГРАТЬ", hoverPlay, Color.FromArgb(50, 180, 90), Color.FromArgb(30, 140, 70));
            DrawModernButton(g, btnSettings, "⚙  НАСТРОЙКИ", hoverSettings, Color.FromArgb(60, 110, 190), Color.FromArgb(40, 85, 150));
            DrawModernButton(g, btnQuit, "✖  ВЫХОД", hoverQuit, Color.FromArgb(180, 55, 55), Color.FromArgb(140, 40, 40));

            using (var verFont = new Font("Segoe UI", 12, FontStyle.Regular))
            using (var verBrush = new SolidBrush(Color.FromArgb(160, 200, 210, 230)))
            {
                g.DrawString("v3.0  •  Мир 800×300  •  Биомы  •  Кристаллы", verFont, verBrush, 20, H - 32);
                g.DrawString("WASD + Мышь", verFont, verBrush, W - 140, H - 32);
            }
        }

        void DrawModernButton(Graphics g, Rectangle r, string text, bool hover, Color normal, Color pressed)
        {
            Color baseCol = hover ? pressed : normal;

            using (var shadow = new SolidBrush(Color.FromArgb(100, 0, 0, 0)))
                g.FillRectangle(shadow, r.X + 5, r.Y + 6, r.Width, r.Height);

            Color top = Color.FromArgb(
                Math.Min(255, baseCol.R + 45),
                Math.Min(255, baseCol.G + 45),
                Math.Min(255, baseCol.B + 45));
            using (var grad = new LinearGradientBrush(r, top, baseCol, 90f))
                g.FillRectangle(grad, r);

            using (var highlight = new Pen(Color.FromArgb(120, 255, 255, 255), 2))
                g.DrawLine(highlight, r.X + 2, r.Y + 2, r.Right - 3, r.Y + 2);

            using (var border = new Pen(hover ? Color.FromArgb(255, 255, 255, 220) : Color.FromArgb(180, 255, 255, 255), hover ? 3 : 2))
                g.DrawRectangle(border, r);

            using (var f = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var shadow = new SolidBrush(Color.FromArgb(160, 0, 0, 0)))
            using (var white = new SolidBrush(Color.White))
            {
                g.DrawString(text, f, shadow, new RectangleF(r.X + 2, r.Y + 2, r.Width, r.Height), sf);
                g.DrawString(text, f, white, r, sf);
            }
        }

        void DrawSettings(Graphics g)
        {
            int W = LogicalW, H = LogicalH;
            using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H),
                Color.FromArgb(15, 20, 40), Color.FromArgb(40, 70, 120), 90f))
                g.FillRectangle(bg, 0, 0, W, H);

            int panelW = 520, panelH = 420;
            int px = (W - panelW) / 2, py = 100;
            using (var panel = new SolidBrush(Color.FromArgb(210, 20, 25, 45)))
                g.FillRectangle(panel, px, py, panelW, panelH);
            using (var border = new Pen(Color.FromArgb(180, 100, 140, 200), 2))
                g.DrawRectangle(border, px, py, panelW, panelH);

            using (var titleFont = new Font("Segoe UI", 36, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            using (var white = new SolidBrush(Color.White))
                g.DrawString("НАСТРОЙКИ", titleFont, white, W / 2, py + 20, sf);

            string fpsText = "FPS: " + (settingShowFps ? "ВКЛ" : "ВЫКЛ");
            DrawModernButton(g, btnFpsToggle, fpsText, hoverFps, Color.FromArgb(60, 100, 170), Color.FromArgb(40, 80, 140));

            DrawModernButton(g, btnGraphicsBox, "Графика: " + GraphicsNames[Q], false, Color.FromArgb(50, 75, 120), Color.FromArgb(50, 75, 120));
            DrawModernButton(g, btnGraphicsMinus, "−", hoverGraphicsMinus, Color.FromArgb(160, 70, 70), Color.FromArgb(120, 50, 50));
            DrawModernButton(g, btnGraphicsPlus, "+", hoverGraphicsPlus, Color.FromArgb(70, 150, 80), Color.FromArgb(50, 120, 60));

            using (var hf = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                string details = Q == 0 ? "Минимум — только блоки и игрок." :
                                 Q == 1 ? "Низкие — небо, облака, вариации текстур." :
                                 Q == 2 ? "Средние — градиент, звёзды, тени, частицы." :
                                 Q == 3 ? "Высокие — сглаживание + больше эффектов." :
                                          "Ультра — максимум частиц, облаков и звёзд.";
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                    g.DrawString(details, hf, Brushes.LightGray, W / 2, 450, sf);
            }

            DrawModernButton(g, btnBack, "←  НАЗАД", hoverBack, Color.FromArgb(140, 90, 60), Color.FromArgb(110, 70, 45));
            if (settingsReturnState == GameState.Inventory)
                DrawModernButton(g, btnInvMainMenu, "В МЕНЮ", hoverInvMainMenu, Color.FromArgb(140, 90, 60), Color.FromArgb(110, 70, 45));
        }

        void DrawMenuHills(Graphics g, int W, int H, float par, float amp, float baseY, Color col)
        {
            var pts = new List<PointF>();
            pts.Add(new PointF(-10, H + 10));
            for (int x = -10; x <= W + 10; x += 12)
            {
                float wx = (x + menuTime * 10f * par);
                float hgt = (float)(Math.Sin(wx * 0.005f * par + 1) * amp
                                  + Math.Sin(wx * 0.013f + 2.4f) * amp * 0.5f);
                pts.Add(new PointF(x, baseY - hgt));
            }
            pts.Add(new PointF(W + 10, H + 10));
            using (var br = new SolidBrush(col))
                g.FillPolygon(br, pts.ToArray());
        }

        void DrawMenuTree(Graphics g, float x, float groundY, float height)
        {
            float trunkW = 22f;
            using (var trunk = new SolidBrush(Color.FromArgb(100, 65, 35)))
                g.FillRectangle(trunk, x - trunkW / 2, groundY - height, trunkW, height);

            float cy = groundY - height;
            using (var leaf1 = new SolidBrush(Color.FromArgb(40, 130, 45)))
            using (var leaf2 = new SolidBrush(Color.FromArgb(60, 165, 60)))
            {
                g.FillEllipse(leaf1, x - 70, cy - 55, 140, 100);
                g.FillEllipse(leaf2, x - 55, cy - 70, 110, 80);
                g.FillEllipse(leaf1, x - 45, cy - 20, 90, 70);
            }
        }

        static Color LerpColor(Color a, Color b, float t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        void DrawHills(Graphics g, float parallax, float amp, float baseOff, Color col)
        {
            int W = LogicalW, H = LogicalH;
            float anchorWorldY = 1680f;
            float baseY = (anchorWorldY - camY) * parallax + H * 0.58f + baseOff;

            var pts = new List<PointF>();
            pts.Add(new PointF(-16, H + 30));
            for (int sx = -16; sx <= W + 16; sx += 16)
            {
                float wx = (sx + camX) * parallax;
                float hgt = (float)(Math.Sin(wx * 0.0045f) * amp
                                  + Math.Sin(wx * 0.0113f + 1.7f) * amp * 0.55f
                                  + Math.Sin(wx * 0.0271f + 4.2f) * amp * 0.25f);
                pts.Add(new PointF(sx, baseY - hgt));
            }
            pts.Add(new PointF(W + 16, H + 30));

            using (var br = new SolidBrush(col))
                g.FillPolygon(br, pts.ToArray());
        }

        void DrawMob(Graphics g, Mob m)
        {
            if (m.Dead) return;
            int mx = (int)(m.X - camX);
            int my = (int)(m.Y - camY);

            using (var body = new SolidBrush(Color.FromArgb(200, 80, 200, 100)))
                g.FillRectangle(body, mx, my + 4, Mob.W, Mob.H - 4);
            using (var top = new SolidBrush(Color.FromArgb(220, 120, 230, 130)))
                g.FillRectangle(top, mx + 3, my, Mob.W - 6, 6);

            int eyeY = my + 6;
            using (var eye = new SolidBrush(Color.White))
            {
                g.FillRectangle(eye, mx + 5, eyeY, 4, 4);
                g.FillRectangle(eye, mx + 13, eyeY, 4, 4);
            }
            using (var pupil = new SolidBrush(Color.Black))
            {
                g.FillRectangle(pupil, mx + 6 + (m.Facing > 0 ? 1 : 0), eyeY + 1, 2, 2);
                g.FillRectangle(pupil, mx + 14 + (m.Facing > 0 ? 1 : 0), eyeY + 1, 2, 2);
            }

            if (m.HP < 30)
            {
                int fw = Math.Max(0, (int)(Mob.W * m.HP / 30f));
                using (var bg = new SolidBrush(Color.Black))
                    g.FillRectangle(bg, mx, my - 6, Mob.W, 3);
                using (var fg = new SolidBrush(Color.Red))
                    g.FillRectangle(fg, mx, my - 6, fw, 3);
            }
        }

        void DrawPlayer(Graphics g)
        {
            int px = (int)Math.Round(player.X - camX);
            int py = (int)Math.Round(player.Y - camY);
            float s = Player.W / 16f;

            bool blink = invulnTimer > 0 && ((int)(invulnTimer * 20) % 2 == 0);
            int alpha = blink ? 120 : 255;

            int swing = 0;
            if (player.OnGround && Math.Abs(player.VX) > 1)
                swing = (int)(Math.Sin(walkTime * 16f) * 3f);

            int leftLegH = (int)((10 - Math.Max(0, swing)) * s);
            int rightLegH = (int)((10 - Math.Max(0, -swing)) * s);
            if (!player.OnGround) { leftLegH = (int)(8 * s); rightLegH = (int)(8 * s); }

            using (var b = new SolidBrush(Color.FromArgb(alpha, 55, 55, 78)))
            {
                g.FillRectangle(b, px + (int)(3 * s), py + (int)(18 * s), (int)(4 * s), leftLegH);
                g.FillRectangle(b, px + (int)(9 * s), py + (int)(18 * s), (int)(4 * s), rightLegH);
            }

            using (var b = new SolidBrush(Color.FromArgb(alpha, 60, 120, 190)))
            {
                g.FillRectangle(b, px + (int)(3 * s), py + (int)(8 * s), (int)(10 * s), (int)(10 * s));
                int armSwing = player.OnGround && Math.Abs(player.VX) > 1 ? swing : 0;
                g.FillRectangle(b, px, py + (int)((9 + Math.Max(0, armSwing)) * s), (int)(3 * s), (int)(8 * s));
                g.FillRectangle(b, px + (int)(13 * s), py + (int)((9 + Math.Max(0, -armSwing)) * s), (int)(3 * s), (int)(8 * s));
            }

            using (var b = new SolidBrush(Color.FromArgb(alpha, 243, 205, 160)))
                g.FillRectangle(b, px + (int)(4 * s), py, (int)(8 * s), (int)(8 * s));

            using (var b = new SolidBrush(Color.FromArgb(alpha, 95, 62, 34)))
                g.FillRectangle(b, px + (int)(4 * s), py, (int)(8 * s), (int)(3 * s));

            int eyeX = facing > 0 ? 7 : 5;
            using (var b = new SolidBrush(Color.FromArgb(alpha, 30, 30, 40)))
            {
                g.FillRectangle(b, px + (int)(eyeX * s), py + (int)(4 * s), (int)(2 * s), (int)(2 * s));
                g.FillRectangle(b, px + (int)((eyeX + 3) * s), py + (int)(4 * s), (int)(2 * s), (int)(2 * s));
            }
        }

        void DrawHUD(Graphics g, float light)
        {
            int W = LogicalW, H = LogicalH;

            int hpNow = Math.Max(0, playerHP);
            int bx = 16, by = 32, bw = 220, bh = 20;
            using (var bg = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                g.FillRectangle(bg, bx - 2, by - 2, bw + 4, bh + 4);
            using (var fill = new SolidBrush(Color.FromArgb(230, 60, 210, 80)))
                g.FillRectangle(fill, bx, by, (int)(bw * (float)hpNow / maxHP), bh);
            using (var border = new Pen(Color.White, 1))
                g.DrawRectangle(border, bx - 2, by - 2, bw + 4, bh + 4);
            g.DrawString($"{hpNow}/{maxHP}", Font, Brushes.White, bx + 6, by + 1);

            string timeStr = light > 0.5f ? "День" : (light > 0.2f ? "Сумерки" : "Ночь");
            g.DrawString(timeStr, Font, Brushes.White, 16, 60);

            string hint = "WASD — идти | Space — прыжок | ЛКМ — копать(киркой)/бить | ПКМ — ставить | 1–0 — слот | Esc — инвентарь/крафт";
            g.DrawString(hint, Font, Brushes.Black, 11, 11);
            g.DrawString(hint, Font, Brushes.White, 10, 10);

            if (settingShowFps)
            {
                string fpsStr = "FPS: " + fpsDisplay + "  |  " + GraphicsNames[Q];
                g.DrawString(fpsStr, Font, Brushes.Black, W - 259, 11);
                g.DrawString(fpsStr, Font, Brushes.White, W - 260, 10);
            }

            for (int i = 0; i < 10; i++)
            {
                Rectangle r = hotRects[i];
                bool sel = (i == selectedSlot);

                using (var bg = new SolidBrush(Color.FromArgb(sel ? 220 : 160, 20, 20, 30)))
                    g.FillRectangle(bg, r);
                using (var p = new Pen(sel ? Color.Yellow : Color.FromArgb(180, 120, 120, 140), sel ? 3 : 1))
                    g.DrawRectangle(p, r);

                var sl = invSlots[i];
                if (sl != null)
                {
                    if (sl.tool == ToolType.Pickaxe)
                    {
                        DrawPickaxeIcon(g, r.X + 8, r.Y + 8, r.Width - 16);
                    }
                    else if (sl.IsBlock() && sl.block != Block.Air && sl.count > 0)
                    {
                        if (texVariants.ContainsKey(sl.block))
                        {
                            Bitmap bmp = texVariants[sl.block][0];
                            g.DrawImage(bmp, new Rectangle(r.X + 8, r.Y + 8, r.Width - 16, r.Height - 16));
                        }
                        using (var tb = new SolidBrush(Color.White))
                            g.DrawString(sl.count.ToString(), Font, tb, r.X + 4, r.Y + r.Height - 18);
                    }
                }
                g.DrawString(i == 9 ? "0" : (i + 1).ToString(), Font, Brushes.LightGray, r.X + 3, r.Y + 2);
            }

            var cur = invSlots[selectedSlot];
            if (cur != null)
            {
                string name = cur.tool == ToolType.Pickaxe ? "Кирка" :
                              cur.IsBlock() && cur.count > 0 ? BlockName(cur.block) : "";
                if (name != "")
                    g.DrawString(name, Font, Brushes.White, hotRects[0].X, hotRects[0].Y - 22);
            }
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = h ^ (h >> 16);
                return (h & 0xffffff) / (float)0xffffff;
            }
        }

        static float Fbm1D(float x)
        {
            int xi = (int)Math.Floor(x);
            float fx = x - xi;
            fx = fx * fx * (3 - 2 * fx);
            float a = Hash(xi, 0), b = Hash(xi + 1, 0);
            return a + (b - a) * fx;
        }

        static float ValueNoise(float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy);
            float c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            float top = a + (b - a) * fx;
            float bot = c + (d - c) * fx;
            return top + (bot - top) * fy;
        }

        static float Fbm2D(float x, float y)
        {
            float sum = 0, amp = 1, freq = 1, norm = 0;
            for (int i = 0; i < 3; i++)
            {
                sum += ValueNoise(x * freq, y * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / norm;
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new GameForm());
        }
    }
}
