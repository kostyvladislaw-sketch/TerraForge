using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace TerraClone
{
    public enum TileId : byte
    {
        Air = 0, Dirt = 1, Grass = 2, Stone = 3, Wood = 4, Leaves = 5,
        Sand = 6, Snow = 7, Ice = 8, CoalOre = 9, IronOre = 10, GoldOre = 11,
        HeartCrystal = 12, Torch = 13, Planks = 14, Platform = 15,
        Workbench = 16, Furnace = 17, Chest = 18, Cactus = 19, Brick = 20,
        Ash = 21, Hellstone = 22, Obsidian = 23, Crystal = 24
    }

    public enum WallId : byte
    {
        None = 0, DirtWall = 1, StoneWall = 2, WoodWall = 3, SandWall = 4, ObsidianWall = 5
    }

    public enum ItemId
    {
        None = 0,
        Dirt, Grass, Stone, Wood, Leaves, Sand, Snow, Ice, Coal, IronOre, GoldOre,
        HeartCrystal, Torch, Planks, Platform, Workbench, Furnace, Chest, Brick,
        Ash, Hellstone, Obsidian, Crystal,
        DirtWall, StoneWall, WoodWall, ObsidianWall,
        Stick, Gel, IronBar, GoldBar, HellstoneBar, Arrow,
        HealingPotion, ManaPotion, ObsidianPotion, FallenStar, ManaCrystal, Bomb,
        SuspiciousEye, SlimeCrown,
        CopperPickaxe, IronPickaxe, GoldPickaxe, MoltenPickaxe,
        WoodAxe, WoodHammer,
        WoodSword, IronSword, GoldSword, FierySword,
        WoodBow, FireStaff,
        WoodHelmet, WoodChest, WoodGreaves,
        IronHelmet, IronChest, IronGreaves,
        GoldHelmet, GoldChest, GoldGreaves,
        MoltenHelmet, MoltenChest, MoltenGreaves
    }

    public enum ToolKind { None, Pickaxe, Axe, Hammer, Sword, Bow, Magic, Bomb, Consumable, Armor }
    public enum ArmorSlot { None = -1, Head = 0, Body = 1, Legs = 2 }

    public class ItemMeta
    {
        public string Name;
        public string Desc = "";
        public int Rarity = 0; // 0=White, 1=Blue, 2=Green, 3=Orange, 4=Red, 5=Purple
        public int MaxStack = 999;
        public TileId PlaceTile = TileId.Air;
        public WallId PlaceWall = WallId.None;
        public ToolKind Tool = ToolKind.None;
        public ArmorSlot Armor = ArmorSlot.None;
        public int Defense = 0;
        public int Power = 0;
        public int Damage = 0;
        public int Crit = 8;
        public int ManaCost = 0;
        public float Cooldown = 0.28f;
        public Color IconColor = Color.Gray;
    }

    public class InvSlot
    {
        public ItemId Id = ItemId.None;
        public int Count = 0;
        public InvSlot() { }
        public InvSlot(ItemId id, int count) { Id = id; Count = count; }
        public bool IsEmpty() => Id == ItemId.None || Count <= 0;
    }

    public class Recipe
    {
        public ItemId Result;
        public int ResultCount;
        public (ItemId, int)[] Needs;
        public TileId Station = TileId.Air;
    }

    public class Player
    {
        public float X, Y, VX, VY;
        public bool OnGround;
        public const int W = 28, H = 52;
    }

    public class DropEntity
    {
        public float X, Y, VX, VY;
        public ItemId Id;
        public int Count;
        public float Age;
    }

    public class Projectile
    {
        public float X, Y, VX, VY;
        public int Damage;
        public int Kind; // 0=Arrow, 1=PlayerFireball, 2=Bomb, 3=EnemyFireball
        public float Life = 4f;
        public bool Dead;
    }

    public class Mob
    {
        public float X, Y, VX, VY;
        public float JumpTimer = 1f, DamageCooldown;
        public bool OnGround, Dead;
        public int HP, MaxHP, Variant, Facing = 1;
        public const int W = 24, H = 18;
    }

    public class Zombie
    {
        public float X, Y, VX, VY;
        public bool OnGround, Dead;
        public int HP, MaxHP, Type, Facing = 1;
        public float DeathTimer, DamageCooldown, JumpCooldown, WalkPhase;
        public bool IsSkeleton;
        public const int W = 28, H = 52;
    }

    public class FlyingEnemy
    {
        public float X, Y, VX, VY;
        public int HP, MaxHP;
        public bool IsImp; // false=DemonEye, true=FireImp
        public float Phase, ShootTimer, DamageCooldown;
        public bool Dead;
        public const int W = 28, H = 26;
    }

    public class BossEntity
    {
        public float X, Y, VX, VY;
        public int HP, MaxHP, Phase = 1;
        public bool IsKingSlime;
        public float ActionTimer = 2f, DashTimer, DamageCooldown;
        public bool Dashing, OnGround, Dead;
        public int W => IsKingSlime ? 84 : 72;
        public int H => IsKingSlime ? 64 : 72;
    }

    public enum GameState { Menu, Settings, Playing, Inventory }

    public class GameForm : Form
    {
        const int TILE = 32;
        const int LIGHT_TEX_SIZE = 16;
        const int WORLD_W = 420;
        const int WORLD_H = 185;
        const float DAY_LENGTH = 240f;
        const float MAX_RANGE = 6.2f;

        GameState state = GameState.Menu;
        GameState settingsReturnState = GameState.Menu;

        enum GraphicsQuality { Minimum = 0, Low = 1, Medium = 2, High = 3, Ultra = 4 }
        GraphicsQuality graphicsQuality = GraphicsQuality.High;
        static readonly string[] GraphicsNames = { "Минимум", "Низкие", "Средние", "Высокие", "Ультра" };
        bool settingShowFps = true;
        bool showFullMap = false;

        Rectangle btnContinue, btnPlay, btnSettings, btnQuit, btnBack, btnFpsToggle;
        Rectangle btnGraphicsMinus, btnGraphicsPlus, btnGraphicsBox;
        Rectangle btnInvSettings, btnInvMainMenu, btnInvSave;
        bool hoverContinue, hoverPlay, hoverSettings, hoverQuit, hoverBack, hoverFps;
        bool hoverInvSettings, hoverInvMainMenu, hoverInvSave, hoverGraphicsMinus, hoverGraphicsPlus;
        float menuTime = 0f;

        struct Particle { public float X, Y, VX, VY, Life; public Color Color; public int Size; public bool Gravity; }
        struct FloatingText { public float X, Y, VY, Life, MaxLife; public string Text; public Color Color; public bool WorldSpace; }
        List<Particle> particles = new List<Particle>(300);
        List<FloatingText> floats = new List<FloatingText>(64);
        Random rnd = new Random();

        InvSlot[] invSlots = new InvSlot[40];
        InvSlot[] armorSlots = new InvSlot[3];
        int selectedSlot = 0;
        InvSlot heldSlot = null;
        Rectangle[] invRects = new Rectangle[40];
        Rectangle[] armorRects = new Rectangle[3];
        Rectangle[] hotRects = new Rectangle[10];

        long openChestKey = -1;
        Dictionary<long, InvSlot[]> chests = new Dictionary<long, InvSlot[]>();
        Rectangle[] chestRects = new Rectangle[12];

        List<Recipe> allRecipes = new List<Recipe>();
        List<(Recipe rec, bool canCraft)> visibleRecipes = new List<(Recipe, bool)>();
        Rectangle[] recipeRects = new Rectangle[10];
        int recipeScroll = 0;

        int miningTx = -1, miningTy = -1;
        float miningProgress = 0f, miningRequired = 1f;
        float swingTimer = 0f, swingDuration = 0.25f;
        int swingDir = 1;
        HashSet<object> swingHits = new HashSet<object>();

        bool hookActive = false, hookLatched = false;
        float hookX, hookY, hookVX, hookVY;

        TileId[,] world = new TileId[WORLD_W, WORLD_H];
        WallId[,] walls = new WallId[WORLD_W, WORLD_H];
        byte[,] liqType = new byte[WORLD_W, WORLD_H]; // 0=none, 1=water, 2=lava
        byte[,] liqLvl = new byte[WORLD_W, WORLD_H];  // 0..8
        int[] surfaceY = new int[WORLD_W];
        float[,] lightMap = new float[WORLD_W, WORLD_H];
        bool[,] explored = new bool[WORLD_W, WORLD_H];
        Bitmap minimapBmp;

        Player player;
        float camX, camY, walkTime;
        int facing = 1;
        int playerHP = 100, maxHP = 100;
        float playerMana = 40, maxMana = 40;
        float oxygen = 100f;
        float invulnTimer, timeSinceLastDamage = 10f;
        float potionCooldown = 0f, lavaImmunityTimer = 0f, lavaTickTimer = 0f, useCooldown = 0f;

        List<DropEntity> drops = new List<DropEntity>();
        List<Projectile> projectiles = new List<Projectile>();
        List<Mob> mobs = new List<Mob>();
        List<Zombie> zombies = new List<Zombie>();
        List<FlyingEnemy> flyers = new List<FlyingEnemy>();
        BossEntity boss = null;
        float mobSpawnTimer, zombieSpawnTimer, flyerSpawnTimer, starTimer = 8f, liquidTimer = 0f;
        float autosaveTimer = 60f;

        Bitmap[][] zombieWalkFrames = new Bitmap[5][];
        Bitmap[] zombieDeadFrames = new Bitmap[5];
        static readonly int[] ZombieHP = { 45, 35, 85, 130, 65 };
        static readonly int[] ZombieDamage = { 10, 12, 14, 20, 16 };
        static readonly float[] ZombieSpeed = { 90f, 165f, 95f, 70f, 140f };
        static readonly Color[] ZombieColor = {
            Color.FromArgb(90, 140, 70), Color.FromArgb(150, 160, 90),
            Color.FromArgb(90, 110, 140), Color.FromArgb(150, 70, 70), Color.FromArgb(130, 90, 170)
        };

        HashSet<Keys> pressed = new HashSet<Keys>();
        bool leftDown, rightDown;
        Timer timer;
        Stopwatch sw = new Stopwatch();
        double lastTimeSec, worldTimeSec;

        Dictionary<ItemId, ItemMeta> items = new Dictionary<ItemId, ItemMeta>();
        Dictionary<TileId, Bitmap[]> tileTex = new Dictionary<TileId, Bitmap[]>();
        Dictionary<WallId, Bitmap> wallTex = new Dictionary<WallId, Bitmap>();
        Dictionary<ItemId, Bitmap> itemIcons = new Dictionary<ItemId, Bitmap>();
        Bitmap[] lightGlow16 = new Bitmap[4]; // 16x16 radial light sprites

        LinearGradientBrush skyBrush;
        float lastSkyLight = -1f;
        int lastSkyW = -1, lastSkyH = -1;
        SolidBrush[] shadeBrushes = new SolidBrush[236];
        PointF[] hillPtsBuffer = new PointF[200];

        Font fHud, fHudBold, fSmall, fBtn, fTitle, fDmg;
        StringFormat sfCenter, sfCenterMid;
        Pen penWhite1, penYellow2, penYellow3, penGray1, penChain;
        SolidBrush brBlack180, brBlack140, brSlotBg, brSlotSel, brHpBg, brHpFill, brManaFill, brWhite, brDim;
        SolidBrush brWater, brLava, brLavaRim, brTooltipBg;

        float fpsTimer = 0f, particleTimer = 0f, damageFlash = 0f, titlePulse = 0f;
        int fpsFrames = 0, fpsDisplay = 0;

        public GameForm()
        {
            Text = "TerraForge v4.1 — Hell & Water + 16x16 Light";
            ClientSize = new Size(1280, 720);
            MinimumSize = new Size(980, 620);
            DoubleBuffered = true;
            KeyPreview = true;

            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            InitGdiCache();
            InitItems();
            InitRecipes();
            ResetPlayerState();
            LayoutAll();
            LoadTextures();
            LoadSettings();
            GenerateWorld();
            SpawnPlayer();

            sw.Start();
            lastTimeSec = sw.Elapsed.TotalSeconds;
            timer = new Timer { Interval = 15 };
            timer.Tick += (s, e) => GameUpdate();
            timer.Start();
        }

        void ResetPlayerState()
        {
            for (int i = 0; i < 40; i++) invSlots[i] = new InvSlot();
            for (int i = 0; i < 3; i++) armorSlots[i] = new InvSlot();
            invSlots[0] = new InvSlot(ItemId.CopperPickaxe, 1);
            invSlots[1] = new InvSlot(ItemId.WoodAxe, 1);
            invSlots[2] = new InvSlot(ItemId.WoodSword, 1);
            invSlots[3] = new InvSlot(ItemId.Torch, 20);
            invSlots[4] = new InvSlot(ItemId.Platform, 20);
            invSlots[5] = new InvSlot(ItemId.Dirt, 30);
            invSlots[6] = new InvSlot(ItemId.Wood, 15);
            invSlots[7] = new InvSlot(ItemId.HealingPotion, 3);
            invSlots[8] = new InvSlot(ItemId.Bomb, 4);
            maxHP = 100; playerHP = 100;
            maxMana = 40; playerMana = 40;
            oxygen = 100f;
            autosaveTimer = 60f;
            worldTimeSec = DAY_LENGTH * 0.30f;
        }

        void InitGdiCache()
        {
            for (int i = 0; i < shadeBrushes.Length; i++)
                shadeBrushes[i] = new SolidBrush(Color.FromArgb(i, 4, 6, 12));

            fHud = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
            fHudBold = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
            fSmall = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel);
            fBtn = new Font("Segoe UI", 19, FontStyle.Bold, GraphicsUnit.Pixel);
            fTitle = new Font("Impact", 84, FontStyle.Bold, GraphicsUnit.Pixel);
            fDmg = new Font("Segoe UI", 16, FontStyle.Bold, GraphicsUnit.Pixel);

            sfCenter = new StringFormat { Alignment = StringAlignment.Center };
            sfCenterMid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            penWhite1 = new Pen(Color.White, 1);
            penYellow2 = new Pen(Color.FromArgb(220, 255, 225, 60), 2);
            penYellow3 = new Pen(Color.Gold, 3);
            penGray1 = new Pen(Color.FromArgb(160, 140, 140, 165), 1);
            penChain = new Pen(Color.FromArgb(180, 190, 210), 3);

            brBlack180 = new SolidBrush(Color.FromArgb(180, 0, 0, 0));
            brBlack140 = new SolidBrush(Color.FromArgb(140, 0, 0, 0));
            brSlotBg = new SolidBrush(Color.FromArgb(200, 26, 28, 42));
            brSlotSel = new SolidBrush(Color.FromArgb(235, 48, 60, 92));
            brHpBg = new SolidBrush(Color.FromArgb(200, 20, 10, 15));
            brHpFill = new SolidBrush(Color.FromArgb(235, 215, 45, 60));
            brManaFill = new SolidBrush(Color.FromArgb(235, 55, 130, 245));
            brWhite = new SolidBrush(Color.White);
            brDim = new SolidBrush(Color.FromArgb(155, 0, 0, 0));
            brWater = new SolidBrush(Color.FromArgb(145, 32, 118, 228));
            brLava = new SolidBrush(Color.FromArgb(228, 255, 92, 12));
            brLavaRim = new SolidBrush(Color.FromArgb(245, 255, 215, 65));
            brTooltipBg = new SolidBrush(Color.FromArgb(240, 18, 22, 38));
            for (int i = 0; i < lightGlow16.Length; i++) lightGlow16[i] = MakeLightGlow16(i);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (state == GameState.Playing || state == GameState.Inventory) SaveWorld(false);
            timer?.Stop();
            skyBrush?.Dispose();
            minimapBmp?.Dispose();
            foreach (var b in lightGlow16) b?.Dispose();
            foreach (var b in shadeBrushes) b?.Dispose();
            fHud?.Dispose(); fHudBold?.Dispose(); fSmall?.Dispose(); fBtn?.Dispose(); fTitle?.Dispose(); fDmg?.Dispose();
            sfCenter?.Dispose(); sfCenterMid?.Dispose();
            penWhite1?.Dispose(); penYellow2?.Dispose(); penYellow3?.Dispose(); penGray1?.Dispose(); penChain?.Dispose();
            brBlack180?.Dispose(); brBlack140?.Dispose(); brSlotBg?.Dispose(); brSlotSel?.Dispose();
            brHpBg?.Dispose(); brHpFill?.Dispose(); brManaFill?.Dispose(); brWhite?.Dispose(); brDim?.Dispose();
            brWater?.Dispose(); brLava?.Dispose(); brLavaRim?.Dispose(); brTooltipBg?.Dispose();
            base.OnFormClosed(e);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutAll(); }
        static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        static float ClampF(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        // ================= НАСТРОЙКИ И СОХРАНЕНИЕ =================
        string SettingsPath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
        string SavePath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "world.dat");
        bool SaveExists() => File.Exists(SavePath());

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
            try { File.WriteAllLines(SettingsPath(), new[] { "quality=" + (int)graphicsQuality, "showfps=" + (settingShowFps ? "1" : "0") }); } catch { }
        }

        void SaveWorld(bool showMessage = true)
        {
            try
            {
                using (var bw = new BinaryWriter(File.Open(SavePath(), FileMode.Create)))
                {
                    bw.Write("TF40");
                    bw.Write(worldTimeSec);
                    bw.Write(player.X); bw.Write(player.Y);
                    bw.Write(playerHP); bw.Write(maxHP);
                    bw.Write(playerMana); bw.Write(maxMana);
                    for (int x = 0; x < WORLD_W; x++) bw.Write(surfaceY[x]);
                    for (int x = 0; x < WORLD_W; x++)
                        for (int y = 0; y < WORLD_H; y++)
                        {
                            bw.Write((byte)world[x, y]);
                            bw.Write((byte)walls[x, y]);
                            bw.Write(liqType[x, y]);
                            bw.Write(liqLvl[x, y]);
                            bw.Write(explored[x, y]);
                        }
                    for (int i = 0; i < 40; i++) { bw.Write((int)invSlots[i].Id); bw.Write(invSlots[i].Count); }
                    for (int i = 0; i < 3; i++) { bw.Write((int)armorSlots[i].Id); bw.Write(armorSlots[i].Count); }
                    bw.Write(chests.Count);
                    foreach (var kv in chests)
                    {
                        bw.Write(kv.Key);
                        for (int i = 0; i < 12; i++) { bw.Write((int)kv.Value[i].Id); bw.Write(kv.Value[i].Count); }
                    }
                }
                if (showMessage) AddFloatingText("Мир сохранён!", ClientSize.Width / 2f, ClientSize.Height * 0.25f, Color.LightGreen, false);
            }
            catch { if (showMessage) AddFloatingText("Ошибка сохранения!", ClientSize.Width / 2f, ClientSize.Height * 0.25f, Color.Red, false); }
        }

        bool LoadWorld()
        {
            try
            {
                if (!SaveExists()) return false;
                using (var br = new BinaryReader(File.Open(SavePath(), FileMode.Open)))
                {
                    if (br.ReadString() != "TF40") return false;
                    worldTimeSec = br.ReadDouble();
                    player.X = br.ReadSingle(); player.Y = br.ReadSingle();
                    playerHP = br.ReadInt32(); maxHP = br.ReadInt32();
                    playerMana = br.ReadSingle(); maxMana = br.ReadSingle();
                    for (int x = 0; x < WORLD_W; x++) surfaceY[x] = br.ReadInt32();
                    for (int x = 0; x < WORLD_W; x++)
                        for (int y = 0; y < WORLD_H; y++)
                        {
                            world[x, y] = (TileId)br.ReadByte();
                            walls[x, y] = (WallId)br.ReadByte();
                            liqType[x, y] = br.ReadByte();
                            liqLvl[x, y] = br.ReadByte();
                            explored[x, y] = br.ReadBoolean();
                        }
                    for (int i = 0; i < 40; i++) invSlots[i] = new InvSlot((ItemId)br.ReadInt32(), br.ReadInt32());
                    for (int i = 0; i < 3; i++) armorSlots[i] = new InvSlot((ItemId)br.ReadInt32(), br.ReadInt32());
                    chests.Clear();
                    int cc = br.ReadInt32();
                    for (int c = 0; c < cc; c++)
                    {
                        long key = br.ReadInt64();
                        var arr = new InvSlot[12];
                        for (int i = 0; i < 12; i++) arr[i] = new InvSlot((ItemId)br.ReadInt32(), br.ReadInt32());
                        chests[key] = arr;
                    }
                }
                RebuildMinimap();
                autosaveTimer = 60f;
                mobs.Clear(); zombies.Clear(); flyers.Clear(); drops.Clear(); projectiles.Clear(); boss = null;
                return true;
            }
            catch { return false; }
        }

        int Q => (int)graphicsQuality;
        bool UseParticles => Q >= 2;
        bool UseClouds => Q >= 1;
        bool UseStars => Q >= 2;
        bool UseSunMoonGlow => Q >= 2;
        bool UseHills => Q >= 2;
        bool UseLighting => Q >= 1;
        bool UseTextureVariants => Q >= 1;
        bool UseParallaxClouds => Q >= 2;
        bool UseSkyGradient => Q >= 2;
        bool UseCloudDetails => Q >= 3;
        bool UseSunCore => Q >= 3;
        bool UseMoonCore => Q >= 3;
        int MaxParticles => Q == 2 ? 70 : Q == 3 ? 150 : Q == 4 ? 260 : 0;
        int StarCount => Q == 2 ? 45 : Q == 3 ? 90 : Q == 4 ? 170 : 0;
        int CloudCount => Q == 1 ? 2 : Q == 2 ? 4 : Q == 3 ? 6 : 8;

        // ================= ПРЕДМЕТЫ И РЕЦЕПТЫ =================
        void RegItem(ItemId id, string name, Color col, string desc = "", int rarity = 0,
            TileId tile = TileId.Air, WallId wall = WallId.None, ToolKind tool = ToolKind.None,
            ArmorSlot armor = ArmorSlot.None, int def = 0, int power = 0, int dmg = 0, int crit = 8,
            int mana = 0, float cd = 0.28f, int maxStack = 999)
        {
            items[id] = new ItemMeta
            {
                Name = name, Desc = desc, Rarity = rarity, IconColor = col,
                PlaceTile = tile, PlaceWall = wall, Tool = tool, Armor = armor,
                Defense = def, Power = power, Damage = dmg, Crit = crit,
                ManaCost = mana, Cooldown = cd, MaxStack = maxStack
            };
        }

        void InitItems()
        {
            RegItem(ItemId.Dirt, "Земля", Color.FromArgb(139, 90, 43), "Обычный блок почвы", 0, TileId.Dirt);
            RegItem(ItemId.Grass, "Дёрн", Color.FromArgb(62, 168, 62), "Блок с травой", 0, TileId.Grass);
            RegItem(ItemId.Stone, "Камень", Color.FromArgb(128, 128, 134), "Материал для печи и стен", 0, TileId.Stone);
            RegItem(ItemId.Wood, "Древесина", Color.FromArgb(115, 76, 38), "Основной стройматериал", 0, TileId.Wood);
            RegItem(ItemId.Leaves, "Листва", Color.FromArgb(50, 145, 50), "Срезано с дерева", 0, TileId.Leaves);
            RegItem(ItemId.Sand, "Песок", Color.FromArgb(224, 198, 150), "Из пустыни", 0, TileId.Sand);
            RegItem(ItemId.Snow, "Снег", Color.FromArgb(235, 245, 255), "Холодный снег", 0, TileId.Snow);
            RegItem(ItemId.Ice, "Лёд", Color.FromArgb(140, 210, 245), "Блестящий лёд", 0, TileId.Ice);
            RegItem(ItemId.Coal, "Уголь", Color.FromArgb(40, 40, 45), "Топливо для печи и факелов", 0, TileId.CoalOre);
            RegItem(ItemId.IronOre, "Железная руда", Color.FromArgb(190, 155, 125), "Плавится в печи в слитки", 1, TileId.IronOre);
            RegItem(ItemId.GoldOre, "Золотая руда", Color.FromArgb(250, 208, 60), "Ценная руда для слитков", 2, TileId.GoldOre);
            RegItem(ItemId.Ash, "Пепел", Color.FromArgb(72, 64, 70), "Порода Преисподней", 0, TileId.Ash);
            RegItem(ItemId.Hellstone, "Адский камень", Color.FromArgb(220, 65, 30), "Горячая руда глубин. Требует кирку 55%+", 3, TileId.Hellstone);
            RegItem(ItemId.Obsidian, "Обсидиан", Color.FromArgb(65, 40, 105), "Рождается из воды и лавы. Кирка 55%+", 2, TileId.Obsidian);
            RegItem(ItemId.Crystal, "Кристалл пещер", Color.FromArgb(100, 220, 255), "Светится в темноте", 2, TileId.Crystal);

            RegItem(ItemId.HeartCrystal, "Кристалл жизни", Color.FromArgb(255, 70, 130), "Навсегда увеличивает макс. HP на +20", 3, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.4f, 99);
            RegItem(ItemId.ManaCrystal, "Кристалл маны", Color.FromArgb(70, 155, 255), "Навсегда увеличивает макс. ману на +20", 2, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.4f, 99);
            RegItem(ItemId.Torch, "Факел", Color.FromArgb(255, 180, 40), "Освещает пещеры, светит и в руке", 0, TileId.Torch);
            RegItem(ItemId.Planks, "Доски", Color.FromArgb(185, 145, 85), "Обработанная древесина", 0, TileId.Planks);
            RegItem(ItemId.Platform, "Платформа", Color.FromArgb(165, 125, 70), "Можно запрыгнуть снизу, слезть на S", 0, TileId.Platform);
            RegItem(ItemId.Workbench, "Верстак", Color.FromArgb(160, 110, 60), "Открывает продвинутый крафт рядом", 1, TileId.Workbench, WallId.None, ToolKind.None, ArmorSlot.None, 0, 0, 0, 0, 0, 0.25f, 99);
            RegItem(ItemId.Furnace, "Печь", Color.FromArgb(145, 135, 135), "Нужна для переплавки руды в слитки", 1, TileId.Furnace, WallId.None, ToolKind.None, ArmorSlot.None, 0, 0, 0, 0, 0, 0.25f, 99);
            RegItem(ItemId.Chest, "Сундук", Color.FromArgb(180, 130, 50), "ПКМ в мире — открыть хранилище", 1, TileId.Chest, WallId.None, ToolKind.None, ArmorSlot.None, 0, 0, 0, 0, 0, 0.25f, 99);
            RegItem(ItemId.Brick, "Кирпич", Color.FromArgb(165, 85, 75), "Прочный декоративный блок", 0, TileId.Brick);

            RegItem(ItemId.DirtWall, "Земляная стена", Color.FromArgb(95, 62, 30), "Задний фон", 0, TileId.Air, WallId.DirtWall);
            RegItem(ItemId.StoneWall, "Каменная стена", Color.FromArgb(85, 85, 92), "Задний фон", 0, TileId.Air, WallId.StoneWall);
            RegItem(ItemId.WoodWall, "Деревянная стена", Color.FromArgb(120, 90, 50), "Задний фон для дома", 0, TileId.Air, WallId.WoodWall);
            RegItem(ItemId.ObsidianWall, "Обсидиановая стена", Color.FromArgb(55, 35, 85), "Крепкий тёмный фон", 1, TileId.Air, WallId.ObsidianWall);

            RegItem(ItemId.Stick, "Палка", Color.FromArgb(140, 95, 45), "Материал для инструментов и стрел");
            RegItem(ItemId.Gel, "Гель", Color.FromArgb(80, 190, 240), "Горючий и липкий материал из слизней");
            RegItem(ItemId.IronBar, "Железный слиток", Color.FromArgb(205, 210, 220), "Для железной брони и оружия", 1);
            RegItem(ItemId.GoldBar, "Золотой слиток", Color.FromArgb(255, 215, 55), "Для золотого снаряжения", 2);
            RegItem(ItemId.HellstoneBar, "Адский слиток", Color.FromArgb(245, 90, 35), "Сплав Адского камня и Обсидиана", 3);
            RegItem(ItemId.Arrow, "Стрела", Color.FromArgb(210, 210, 210), "Боеприпас для лука");
            RegItem(ItemId.FallenStar, "Упавшая звезда", Color.FromArgb(255, 245, 110), "Падает ночью с неба. Крафт маны", 2);

            RegItem(ItemId.HealingPotion, "Зелье лечения", Color.FromArgb(230, 45, 80), "Восстанавливает 55 HP (или клавиша H)", 1, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.3f, 30);
            RegItem(ItemId.ManaPotion, "Зелье маны", Color.FromArgb(55, 130, 245), "Восстанавливает 50 MP", 1, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.3f, 30);
            RegItem(ItemId.ObsidianPotion, "Зелье обсидиановой кожи", Color.FromArgb(145, 65, 230), "Иммунитет к лаве на 45 секунд", 3, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.3f, 20);
            RegItem(ItemId.Bomb, "Бомба", Color.FromArgb(65, 70, 82), "ЛКМ — бросить. Взрывает породу через 2с", 1, TileId.Air, WallId.None, ToolKind.Bomb, ArmorSlot.None, 0, 0, 45, 10, 0, 0.45f, 99);
            RegItem(ItemId.SuspiciousEye, "Подозрительный глаз", Color.FromArgb(170, 50, 200), "Призывает босса Глаз Ночи (только ночью!)", 4, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.5f, 10);
            RegItem(ItemId.SlimeCrown, "Корона слизня", Color.FromArgb(80, 175, 255), "Призывает босса Короля Слизней", 4, TileId.Air, WallId.None, ToolKind.Consumable, ArmorSlot.None, 0, 0, 0, 0, 0, 0.5f, 10);

            RegItem(ItemId.CopperPickaxe, "Медная кирка", Color.FromArgb(205, 130, 75), "Стартовая кирка", 0, TileId.Air, WallId.None, ToolKind.Pickaxe, ArmorSlot.None, 0, 35, 7, 5, 0, 0.28f, 1);
            RegItem(ItemId.IronPickaxe, "Железная кирка", Color.FromArgb(200, 208, 220), "Добывает Обсидиан и Адский камень", 1, TileId.Air, WallId.None, ToolKind.Pickaxe, ArmorSlot.None, 0, 60, 10, 7, 0, 0.23f, 1);
            RegItem(ItemId.GoldPickaxe, "Золотая кирка", Color.FromArgb(255, 215, 60), "Быстрая добыча любых руд", 2, TileId.Air, WallId.None, ToolKind.Pickaxe, ArmorSlot.None, 0, 95, 14, 10, 0, 0.18f, 1);
            RegItem(ItemId.MoltenPickaxe, "Литая кирка", Color.FromArgb(255, 105, 30), "Мощнейшая кирка Преисподней", 3, TileId.Air, WallId.None, ToolKind.Pickaxe, ArmorSlot.None, 0, 140, 20, 12, 0, 0.14f, 1);

            RegItem(ItemId.WoodAxe, "Топор", Color.FromArgb(170, 175, 185), "Рубит целые деревья с одного ствола", 0, TileId.Air, WallId.None, ToolKind.Axe, ArmorSlot.None, 0, 55, 9, 6, 0, 0.30f, 1);
            RegItem(ItemId.WoodHammer, "Молот", Color.FromArgb(165, 120, 75), "Ломает задние стены", 0, TileId.Air, WallId.None, ToolKind.Hammer, ArmorSlot.None, 0, 50, 8, 6, 0, 0.26f, 1);

            RegItem(ItemId.WoodSword, "Деревянный меч", Color.FromArgb(180, 135, 75), "Простой клинок", 0, TileId.Air, WallId.None, ToolKind.Sword, ArmorSlot.None, 0, 0, 17, 10, 0, 0.30f, 1);
            RegItem(ItemId.IronSword, "Железный меч", Color.FromArgb(215, 220, 230), "Надёжное оружие ближнего боя", 1, TileId.Air, WallId.None, ToolKind.Sword, ArmorSlot.None, 0, 0, 30, 14, 0, 0.25f, 1);
            RegItem(ItemId.GoldSword, "Золотой меч", Color.FromArgb(255, 220, 70), "Быстрый и острый клинок", 2, TileId.Air, WallId.None, ToolKind.Sword, ArmorSlot.None, 0, 0, 44, 18, 0, 0.21f, 1);
            RegItem(ItemId.FierySword, "Пылающий двуручник", Color.FromArgb(255, 95, 25), "Испепеляет врагов огнём Преисподней", 3, TileId.Air, WallId.None, ToolKind.Sword, ArmorSlot.None, 0, 0, 68, 22, 0, 0.24f, 1);

            RegItem(ItemId.WoodBow, "Деревянный лук", Color.FromArgb(165, 110, 55), "Использует стрелы из инвентаря", 0, TileId.Air, WallId.None, ToolKind.Bow, ArmorSlot.None, 0, 0, 24, 14, 0, 0.33f, 1);
            RegItem(ItemId.FireStaff, "Посох Огня", Color.FromArgb(255, 115, 35), "Стреляет взрывными огненными шарами", 3, TileId.Air, WallId.None, ToolKind.Magic, ArmorSlot.None, 0, 0, 46, 16, 8, 0.26f, 1);

            // Броня
            RegItem(ItemId.WoodHelmet, "Деревянный шлем", Color.FromArgb(150, 105, 55), "Базовая защита головы", 0, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Head, 2, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.WoodChest, "Деревянный нагрудник", Color.FromArgb(140, 95, 50), "Базовая защита тела", 0, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Body, 3, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.WoodGreaves, "Деревянные поножи", Color.FromArgb(130, 88, 45), "Базовая защита ног", 0, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Legs, 2, 0, 0, 0, 0, 0.2f, 1);

            RegItem(ItemId.IronHelmet, "Железный шлем", Color.FromArgb(195, 205, 215), "Надёжная броня", 1, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Head, 5, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.IronChest, "Железный нагрудник", Color.FromArgb(185, 195, 208), "Надёжная броня", 1, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Body, 7, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.IronGreaves, "Железные поножи", Color.FromArgb(175, 185, 198), "Надёжная броня", 1, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Legs, 5, 0, 0, 0, 0, 0.2f, 1);

            RegItem(ItemId.GoldHelmet, "Золотой шлем", Color.FromArgb(250, 210, 55), "Крепкая золотая броня", 2, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Head, 8, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.GoldChest, "Золотой нагрудник", Color.FromArgb(245, 200, 45), "Крепкая золотая броня", 2, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Body, 11, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.GoldGreaves, "Золотые поножи", Color.FromArgb(235, 190, 40), "Крепкая золотая броня", 2, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Legs, 8, 0, 0, 0, 0, 0.2f, 1);

            RegItem(ItemId.MoltenHelmet, "Адский шлем", Color.FromArgb(245, 80, 30), "Полный комплект даёт иммунитет к лаве!", 3, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Head, 12, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.MoltenChest, "Адская кираса", Color.FromArgb(230, 70, 25), "Полный комплект даёт иммунитет к лаве!", 3, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Body, 16, 0, 0, 0, 0, 0.2f, 1);
            RegItem(ItemId.MoltenGreaves, "Адские поножи", Color.FromArgb(215, 60, 20), "Полный комплект даёт иммунитет к лаве!", 3, TileId.Air, WallId.None, ToolKind.Armor, ArmorSlot.Legs, 12, 0, 0, 0, 0, 0.2f, 1);
        }

        void AddRec(ItemId res, int count, TileId station, params (ItemId, int)[] needs) =>
            allRecipes.Add(new Recipe { Result = res, ResultCount = count, Station = station, Needs = needs });

        void InitRecipes()
        {
            allRecipes.Clear();
            // Руками
            AddRec(ItemId.Planks, 4, TileId.Air, (ItemId.Wood, 1));
            AddRec(ItemId.Platform, 2, TileId.Air, (ItemId.Wood, 1));
            AddRec(ItemId.Stick, 4, TileId.Air, (ItemId.Planks, 2));
            AddRec(ItemId.Torch, 4, TileId.Air, (ItemId.Coal, 1), (ItemId.Stick, 1));
            AddRec(ItemId.Torch, 3, TileId.Air, (ItemId.Gel, 1), (ItemId.Stick, 1));
            AddRec(ItemId.Workbench, 1, TileId.Air, (ItemId.Wood, 8));
            AddRec(ItemId.WoodSword, 1, TileId.Air, (ItemId.Wood, 7));
            AddRec(ItemId.WoodHammer, 1, TileId.Air, (ItemId.Wood, 6));
            AddRec(ItemId.WoodHelmet, 1, TileId.Air, (ItemId.Wood, 10));
            AddRec(ItemId.WoodChest, 1, TileId.Air, (ItemId.Wood, 15));
            AddRec(ItemId.WoodGreaves, 1, TileId.Air, (ItemId.Wood, 12));
            AddRec(ItemId.ManaCrystal, 1, TileId.Air, (ItemId.FallenStar, 3));

            // Верстак
            AddRec(ItemId.Furnace, 1, TileId.Workbench, (ItemId.Stone, 15), (ItemId.Coal, 3), (ItemId.Torch, 2));
            AddRec(ItemId.Chest, 1, TileId.Workbench, (ItemId.Planks, 8), (ItemId.IronBar, 1));
            AddRec(ItemId.WoodBow, 1, TileId.Workbench, (ItemId.Wood, 10), (ItemId.Gel, 2));
            AddRec(ItemId.Arrow, 15, TileId.Workbench, (ItemId.Stick, 2), (ItemId.Stone, 2));
            AddRec(ItemId.Bomb, 3, TileId.Workbench, (ItemId.IronBar, 1), (ItemId.Gel, 3), (ItemId.Coal, 1));
            AddRec(ItemId.WoodWall, 4, TileId.Workbench, (ItemId.Planks, 1));
            AddRec(ItemId.StoneWall, 4, TileId.Workbench, (ItemId.Stone, 1));
            AddRec(ItemId.DirtWall, 4, TileId.Workbench, (ItemId.Dirt, 1));
            AddRec(ItemId.ObsidianWall, 4, TileId.Workbench, (ItemId.Obsidian, 1));
            AddRec(ItemId.Brick, 4, TileId.Workbench, (ItemId.Stone, 4));

            AddRec(ItemId.IronPickaxe, 1, TileId.Workbench, (ItemId.IronBar, 6), (ItemId.Stick, 3));
            AddRec(ItemId.IronSword, 1, TileId.Workbench, (ItemId.IronBar, 5), (ItemId.Stick, 2));
            AddRec(ItemId.IronHelmet, 1, TileId.Workbench, (ItemId.IronBar, 6));
            AddRec(ItemId.IronChest, 1, TileId.Workbench, (ItemId.IronBar, 10));
            AddRec(ItemId.IronGreaves, 1, TileId.Workbench, (ItemId.IronBar, 8));

            AddRec(ItemId.GoldPickaxe, 1, TileId.Workbench, (ItemId.GoldBar, 6), (ItemId.Stick, 3));
            AddRec(ItemId.GoldSword, 1, TileId.Workbench, (ItemId.GoldBar, 5), (ItemId.Stick, 2));
            AddRec(ItemId.GoldHelmet, 1, TileId.Workbench, (ItemId.GoldBar, 6));
            AddRec(ItemId.GoldChest, 1, TileId.Workbench, (ItemId.GoldBar, 10));
            AddRec(ItemId.GoldGreaves, 1, TileId.Workbench, (ItemId.GoldBar, 8));

            AddRec(ItemId.MoltenPickaxe, 1, TileId.Workbench, (ItemId.HellstoneBar, 8), (ItemId.Obsidian, 4));
            AddRec(ItemId.FierySword, 1, TileId.Workbench, (ItemId.HellstoneBar, 8), (ItemId.Stick, 2));
            AddRec(ItemId.FireStaff, 1, TileId.Workbench, (ItemId.HellstoneBar, 6), (ItemId.FallenStar, 2), (ItemId.Crystal, 2));
            AddRec(ItemId.MoltenHelmet, 1, TileId.Workbench, (ItemId.HellstoneBar, 7));
            AddRec(ItemId.MoltenChest, 1, TileId.Workbench, (ItemId.HellstoneBar, 11));
            AddRec(ItemId.MoltenGreaves, 1, TileId.Workbench, (ItemId.HellstoneBar, 9));

            AddRec(ItemId.HealingPotion, 2, TileId.Workbench, (ItemId.Gel, 4), (ItemId.Leaves, 4));
            AddRec(ItemId.ManaPotion, 2, TileId.Workbench, (ItemId.FallenStar, 1), (ItemId.Gel, 2));
            AddRec(ItemId.ObsidianPotion, 1, TileId.Workbench, (ItemId.Obsidian, 2), (ItemId.Gel, 3), (ItemId.Crystal, 1));
            AddRec(ItemId.SuspiciousEye, 1, TileId.Workbench, (ItemId.Gel, 6), (ItemId.IronBar, 2));
            AddRec(ItemId.SlimeCrown, 1, TileId.Workbench, (ItemId.Gel, 15), (ItemId.GoldBar, 2));

            // Печь
            AddRec(ItemId.IronBar, 1, TileId.Furnace, (ItemId.IronOre, 2), (ItemId.Coal, 1));
            AddRec(ItemId.GoldBar, 1, TileId.Furnace, (ItemId.GoldOre, 2), (ItemId.Coal, 1));
            AddRec(ItemId.HellstoneBar, 1, TileId.Furnace, (ItemId.Hellstone, 2), (ItemId.Obsidian, 1));
        }

        void LayoutAll()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int cx = W / 2, bw = 280, bh = 54, gap = 12;
            int startY = Math.Max(220, H / 2 - 40);
            btnContinue = new Rectangle(cx - bw / 2, startY, bw, bh);
            btnPlay = new Rectangle(cx - bw / 2, SaveExists() ? startY + (bh + gap) : startY, bw, bh);
            btnSettings = new Rectangle(cx - bw / 2, btnPlay.Bottom + gap, bw, bh);
            btnQuit = new Rectangle(cx - bw / 2, btnSettings.Bottom + gap, bw, bh);

            btnFpsToggle = new Rectangle(cx - 220, 220, 440, 52);
            btnGraphicsBox = new Rectangle(cx - 220, 295, 440, 52);
            btnGraphicsMinus = new Rectangle(cx - 220, 295, 56, 52);
            btnGraphicsPlus = new Rectangle(cx + 164, 295, 56, 52);

            btnBack = new Rectangle(40, H - 80, 220, 52);
            btnInvSettings = new Rectangle(24, H - 80, 190, 52);
            btnInvSave = new Rectangle(224, H - 80, 190, 52);
            btnInvMainMenu = new Rectangle(424, H - 80, 170, 52);

            int slot = 48, sgap = 5;
            for (int i = 0; i < 40; i++)
                invRects[i] = new Rectangle(24 + (i % 10) * (slot + sgap), 24 + (i / 10) * (slot + sgap), slot, slot);

            for (int i = 0; i < 3; i++)
                armorRects[i] = new Rectangle(24 + 10 * (slot + sgap) + 12, 24 + i * (slot + sgap), slot, slot);

            for (int i = 0; i < 12; i++)
                chestRects[i] = new Rectangle(24 + (i % 6) * (slot + sgap), 275 + (i / 6) * (slot + sgap), slot, slot);

            int recX = armorRects[0].Right + 22;
            int recW = Math.Max(260, Math.Min(360, W - recX - 20));
            for (int i = 0; i < recipeRects.Length; i++)
                recipeRects[i] = new Rectangle(recX, 58 + i * 46, recW, 41);

            int hSlot = 50, hGap = 5;
            int hStartX = (W - (10 * hSlot + 9 * hGap)) / 2;
            for (int i = 0; i < 10; i++)
                hotRects[i] = new Rectangle(hStartX + i * (hSlot + hGap), H - hSlot - 14, hSlot, hSlot);
        }

        // ================= ТЕКСТУРЫ =================
        static Bitmap ToFast32(Bitmap src, int w, int h)
        {
            var dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.Clear(Color.Transparent);
                g.DrawImage(src, 0, 0, w, h);
            }
            return dst;
        }

        void LoadTextures()
        {
            string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
            RegTileTex(TileId.Dirt, Path.Combine(assets, "dirt.png"), () => MakeNoise16(Color.FromArgb(139, 90, 43), Color.FromArgb(105, 65, 28), 11));
            RegTileTex(TileId.Grass, Path.Combine(assets, "grass.png"), MakeGrass16, true);
            RegTileTex(TileId.Stone, Path.Combine(assets, "stone.png"), () => MakeNoise16(Color.FromArgb(128, 128, 134), Color.FromArgb(95, 95, 102), 12));
            RegTileTex(TileId.Wood, Path.Combine(assets, "wood.png"), MakeWood16, true);
            RegTileTex(TileId.Leaves, Path.Combine(assets, "leaves.png"), () => MakeNoise16(Color.FromArgb(40, 135, 42), Color.FromArgb(74, 175, 74), 55));
            RegTileTex(TileId.Sand, Path.Combine(assets, "sand.png"), () => MakeNoise16(Color.FromArgb(224, 198, 152), Color.FromArgb(192, 164, 120), 21));
            RegTileTex(TileId.Snow, "", () => MakeNoise16(Color.FromArgb(236, 246, 255), Color.FromArgb(205, 224, 245), 22));
            RegTileTex(TileId.Ice, "", () => MakeNoise16(Color.FromArgb(135, 205, 245), Color.FromArgb(175, 230, 255), 23));
            RegTileTex(TileId.CoalOre, Path.Combine(assets, "coal.png"), () => MakeOre16(Color.FromArgb(35, 35, 42), Color.FromArgb(128, 128, 134), 31));
            RegTileTex(TileId.IronOre, Path.Combine(assets, "iron.png"), () => MakeOre16(Color.FromArgb(205, 168, 132), Color.FromArgb(128, 128, 134), 41));
            RegTileTex(TileId.GoldOre, Path.Combine(assets, "gold.png"), () => MakeOre16(Color.FromArgb(250, 208, 55), Color.FromArgb(128, 128, 134), 51));
            RegTileTex(TileId.Ash, "", () => MakeNoise16(Color.FromArgb(65, 58, 64), Color.FromArgb(45, 40, 46), 61));
            RegTileTex(TileId.Hellstone, "", () => MakeOre16(Color.FromArgb(255, 110, 25), Color.FromArgb(95, 42, 42), 62));
            RegTileTex(TileId.Obsidian, "", () => MakeNoise16(Color.FromArgb(48, 30, 82), Color.FromArgb(88, 55, 135), 63));
            RegTileTex(TileId.Crystal, "", MakeCrystal16, true);
            RegTileTex(TileId.HeartCrystal, "", MakeHeartCrystal16, true);
            RegTileTex(TileId.Torch, Path.Combine(assets, "torch.png"), MakeTorch16, true);
            RegTileTex(TileId.Planks, Path.Combine(assets, "planks.png"), MakePlanks16, true);
            RegTileTex(TileId.Platform, "", MakePlatform16, true);
            RegTileTex(TileId.Workbench, "", MakeWorkbench16, true);
            RegTileTex(TileId.Furnace, "", MakeFurnace16, true);
            RegTileTex(TileId.Chest, "", MakeChest16, true);
            RegTileTex(TileId.Cactus, "", MakeCactus16, true);
            RegTileTex(TileId.Brick, "", MakeBrick16, true);

            wallTex[WallId.DirtWall] = ToFast32(MakeNoise16(Color.FromArgb(72, 46, 22), Color.FromArgb(55, 34, 15), 101), TILE, TILE);
            wallTex[WallId.StoneWall] = ToFast32(MakeNoise16(Color.FromArgb(65, 65, 72), Color.FromArgb(50, 50, 56), 102), TILE, TILE);
            wallTex[WallId.WoodWall] = ToFast32(MakePlanks16Dark(), TILE, TILE);
            wallTex[WallId.SandWall] = ToFast32(MakeNoise16(Color.FromArgb(125, 108, 76), Color.FromArgb(100, 86, 58), 104), TILE, TILE);
            wallTex[WallId.ObsidianWall] = ToFast32(MakeNoise16(Color.FromArgb(35, 22, 58), Color.FromArgb(52, 35, 82), 105), TILE, TILE);

            foreach (var kv in items)
            {
                if (kv.Value.PlaceTile != TileId.Air && tileTex.ContainsKey(kv.Value.PlaceTile))
                    itemIcons[kv.Key] = ToFast32(tileTex[kv.Value.PlaceTile][0], 28, 28);
                else if (kv.Value.PlaceWall != WallId.None && wallTex.ContainsKey(kv.Value.PlaceWall))
                    itemIcons[kv.Key] = ToFast32(wallTex[kv.Value.PlaceWall], 24, 24);
                else
                    itemIcons[kv.Key] = MakeItemIcon(kv.Key, kv.Value);
            }

            string sheetPath = Path.Combine(assets, "zombies.png");
            if (File.Exists(sheetPath)) try { using (var sheet = new Bitmap(sheetPath)) LoadZombieSheet(sheet); } catch { }
        }

        void RegTileTex(TileId t, string path, Func<Bitmap> fallback, bool onlyFlipX = false)
        {
            Bitmap raw = null;
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) try { raw = new Bitmap(path); } catch { raw = null; }
            if (raw == null) raw = fallback();
            var b0 = ToFast32(raw, TILE, TILE);
            var b1 = (Bitmap)b0.Clone(); b1.RotateFlip(RotateFlipType.RotateNoneFlipX);
            if (onlyFlipX) tileTex[t] = new[] { b0, b1 };
            else
            {
                var b2 = (Bitmap)b0.Clone(); b2.RotateFlip(RotateFlipType.RotateNoneFlipY);
                var b3 = (Bitmap)b0.Clone(); b3.RotateFlip(RotateFlipType.Rotate180FlipNone);
                tileTex[t] = new[] { b0, b1, b2, b3 };
            }
            raw.Dispose();
        }

        static int C255(int v) => v < 0 ? 0 : (v > 255 ? 255 : v);

        static Bitmap MakeNoise16(Color baseCol, Color speckCol, int seed)
        {
            var r = new Random(seed); var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
            {
                int v = r.Next(-10, 11);
                bmp.SetPixel(x, y, Color.FromArgb(C255(baseCol.R + v), C255(baseCol.G + v), C255(baseCol.B + v)));
            }
            for (int c = 0; c < 6; c++)
            {
                int cx = r.Next(1, 15), cy = r.Next(1, 15);
                for (int i = 0; i < 3; i++) bmp.SetPixel(Clamp(cx + r.Next(-1, 2), 0, 15), Clamp(cy + r.Next(-1, 2), 0, 15), speckCol);
            }
            return bmp;
        }

        static Bitmap MakeOre16(Color ore, Color rock, int seed)
        {
            var r = new Random(seed);
            var bmp = MakeNoise16(rock, Color.FromArgb(C255(rock.R - 25), C255(rock.G - 25), C255(rock.B - 25)), seed + 99);
            for (int c = 0; c < 4; c++)
            {
                int cx = r.Next(1, 14), cy = r.Next(1, 14);
                for (int dx = 0; dx <= 1; dx++) for (int dy = 0; dy <= 1; dy++)
                    if (r.Next(100) > 20) bmp.SetPixel(cx + dx, cy + dy, ore);
            }
            return bmp;
        }

        static Bitmap MakeGrass16()
        {
            var r = new Random(77); var bmp = MakeNoise16(Color.FromArgb(139, 90, 43), Color.FromArgb(105, 65, 28), 78);
            for (int y = 0; y < 4; y++) for (int x = 0; x < 16; x++)
                if (y < 3 || r.Next(100) < 55) bmp.SetPixel(x, y, Color.FromArgb(55 + r.Next(18), 155 + r.Next(25), 55 + r.Next(18)));
            return bmp;
        }

        static Bitmap MakeWood16()
        {
            var r = new Random(88); var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
            {
                int v = r.Next(-8, 9) - ((x % 5 == 2 || x % 7 == 5) ? 24 : 0);
                bmp.SetPixel(x, y, Color.FromArgb(C255(108 + v), C255(72 + v), C255(36 + v)));
            }
            return bmp;
        }

        static Bitmap MakePlanks16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                bmp.SetPixel(x, y, y % 4 == 0 ? Color.FromArgb(115, 82, 42) : ((y / 4) % 2 == 0 ? Color.FromArgb(190, 150, 90) : Color.FromArgb(165, 125, 70)));
            return bmp;
        }

        static Bitmap MakePlanks16Dark()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                bmp.SetPixel(x, y, y % 4 == 0 ? Color.FromArgb(65, 45, 22) : Color.FromArgb(95, 68, 36));
            return bmp;
        }

        static Bitmap MakePlatform16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 4; y++) for (int x = 0; x < 16; x++)
                bmp.SetPixel(x, y, y == 0 ? Color.FromArgb(205, 165, 100) : Color.FromArgb(145, 105, 55));
            return bmp;
        }

        static Bitmap MakeTorch16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 6; y < 16; y++) { bmp.SetPixel(7, y, Color.FromArgb(110, 75, 40)); bmp.SetPixel(8, y, Color.FromArgb(90, 60, 30)); }
            for (int y = 2; y < 7; y++) for (int x = 6; x < 10; x++)
                if (Math.Abs(y - 4) + Math.Abs(x - 7) <= 2) bmp.SetPixel(x, y, y < 5 && x == 7 ? Color.FromArgb(255, 245, 180) : Color.FromArgb(255, 160, 30));
            return bmp;
        }

        static Bitmap MakeCrystal16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 4; y < 16; y++)
            {
                int w = Math.Min(4, (y - 3) / 2 + 1);
                for (int x = 8 - w; x < 8 + w; x++) bmp.SetPixel(x, y, x == 8 ? Color.White : Color.DeepSkyBlue);
            }
            return bmp;
        }

        static Bitmap MakeHeartCrystal16()
        {
            var bmp = new Bitmap(16, 16);
            string[] m = { "....XXX..XXX....", "...XLLXXXXLLX...", "..XLLXXXXXXLLX..", "..XLLLLXXXXXX...", "..XXXXXXXXXXXX..", "...XXXXXXXXXX...", "....XXXXXXXX....", ".....XXXXXX.....", "......XXXX......", ".......XX......." };
            for (int y = 0; y < m.Length; y++) for (int x = 0; x < 16; x++)
                if (m[y][x] == 'X') bmp.SetPixel(x, y + 3, Color.FromArgb(245, 40, 100));
                else if (m[y][x] == 'L') bmp.SetPixel(x, y + 3, Color.FromArgb(255, 150, 190));
            return bmp;
        }

        static Bitmap MakeWorkbench16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 4; y < 7; y++) for (int x = 1; x < 15; x++) bmp.SetPixel(x, y, y == 4 ? Color.FromArgb(200, 155, 95) : Color.FromArgb(150, 105, 55));
            for (int y = 7; y < 16; y++) { bmp.SetPixel(2, y, Color.SaddleBrown); bmp.SetPixel(3, y, Color.SaddleBrown); bmp.SetPixel(12, y, Color.SaddleBrown); bmp.SetPixel(13, y, Color.SaddleBrown); }
            return bmp;
        }

        static Bitmap MakeFurnace16()
        {
            var bmp = MakeNoise16(Color.FromArgb(115, 115, 122), Color.FromArgb(85, 85, 92), 144);
            for (int y = 8; y < 15; y++) for (int x = 5; x < 11; x++)
                bmp.SetPixel(x, y, y > 10 ? Color.FromArgb(255, 130, 30) : Color.FromArgb(35, 25, 25));
            return bmp;
        }

        static Bitmap MakeChest16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 4; y < 15; y++) for (int x = 1; x < 15; x++)
                bmp.SetPixel(x, y, (y == 4 || y == 14 || x == 1 || x == 14 || y == 8) ? Color.FromArgb(110, 72, 28) : Color.FromArgb(195, 145, 60));
            bmp.SetPixel(7, 8, Color.Gold); bmp.SetPixel(8, 8, Color.Gold); bmp.SetPixel(7, 9, Color.Gold); bmp.SetPixel(8, 9, Color.Gold);
            return bmp;
        }

        static Bitmap MakeCactus16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++) for (int x = 4; x < 12; x++)
                bmp.SetPixel(x, y, (x == 4 || x == 11) ? Color.FromArgb(35, 115, 40) : Color.FromArgb(65, 165, 65));
            bmp.SetPixel(3, 4, Color.LightGreen); bmp.SetPixel(12, 9, Color.LightGreen);
            return bmp;
        }

        static Bitmap MakeBrick16()
        {
            var bmp = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                bmp.SetPixel(x, y, ((y % 4 == 0) || ((x + ((y / 4) % 2) * 4) % 8 == 0)) ? Color.FromArgb(180, 175, 170) : Color.FromArgb(165, 80, 70));
            return bmp;
        }

        static Bitmap MakeItemIcon(ItemId id, ItemMeta m)
        {
            var bmp = new Bitmap(28, 28, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            using (var br = new SolidBrush(m.IconColor))
            using (var handlePen = new Pen(Color.FromArgb(145, 95, 45), 3))
            using (var metalPen = new Pen(m.IconColor, 4))
            using (var bowPen = new Pen(m.IconColor, 3))
            {
                g.Clear(Color.Transparent);
                if (m.Tool == ToolKind.Pickaxe) { g.DrawLine(handlePen, 5, 23, 21, 7); g.DrawArc(metalPen, 7, 3, 18, 18, 240, 120); }
                else if (m.Tool == ToolKind.Axe) { g.DrawLine(handlePen, 6, 24, 21, 6); g.FillPolygon(br, new[] { new Point(14, 4), new Point(25, 8), new Point(22, 16), new Point(14, 10) }); }
                else if (m.Tool == ToolKind.Hammer) { g.DrawLine(handlePen, 6, 24, 20, 8); g.FillRectangle(br, 14, 3, 11, 8); }
                else if (m.Tool == ToolKind.Sword) { g.DrawLine(handlePen, 4, 24, 10, 18); g.DrawLine(Pens.Gold, 7, 15, 13, 21); g.DrawLine(metalPen, 9, 19, 24, 4); }
                else if (m.Tool == ToolKind.Bow) { g.DrawArc(bowPen, 4, 3, 16, 22, -75, 150); g.DrawLine(Pens.LightGray, 12, 4, 12, 24); }
                else if (m.Tool == ToolKind.Magic) { g.DrawLine(handlePen, 4, 24, 19, 9); g.FillEllipse(br, 15, 3, 10, 10); }
                else if (m.Tool == ToolKind.Bomb) { g.FillEllipse(br, 5, 8, 17, 17); g.DrawLine(Pens.Orange, 14, 8, 20, 2); }
                else if (m.Tool == ToolKind.Armor)
                {
                    if (m.Armor == ArmorSlot.Head) { g.FillRectangle(br, 6, 5, 16, 15); g.FillRectangle(Brushes.Black, 9, 11, 10, 4); }
                    else if (m.Armor == ArmorSlot.Body) { g.FillRectangle(br, 5, 5, 18, 18); g.FillRectangle(br, 2, 5, 5, 10); g.FillRectangle(br, 21, 5, 5, 10); }
                    else { g.FillRectangle(br, 7, 5, 6, 18); g.FillRectangle(br, 15, 5, 6, 18); }
                }
                else if (id == ItemId.HealingPotion || id == ItemId.ManaPotion || id == ItemId.ObsidianPotion)
                { g.FillEllipse(br, 7, 10, 14, 14); g.FillRectangle(Brushes.LightBlue, 11, 4, 6, 7); g.FillRectangle(Brushes.SandyBrown, 11, 2, 6, 3); }
                else if (id == ItemId.HeartCrystal || id == ItemId.ManaCrystal)
                { g.FillPolygon(br, new[] { new Point(14, 3), new Point(24, 12), new Point(14, 25), new Point(4, 12) }); }
                else if (id == ItemId.FallenStar)
                { g.FillPolygon(br, new[] { new Point(14, 2), new Point(18, 10), new Point(26, 11), new Point(20, 17), new Point(22, 25), new Point(14, 21), new Point(6, 25), new Point(8, 17), new Point(2, 11), new Point(10, 10) }); }
                else if (id == ItemId.SlimeCrown)
                { g.FillEllipse(br, 5, 10, 18, 14); g.FillPolygon(Brushes.Gold, new[] { new Point(7, 10), new Point(7, 4), new Point(11, 8), new Point(14, 3), new Point(17, 8), new Point(21, 4), new Point(21, 10) }); }
                else if (id == ItemId.SuspiciousEye)
                { g.FillEllipse(Brushes.White, 4, 4, 20, 20); g.FillEllipse(br, 9, 9, 10, 10); g.FillEllipse(Brushes.Black, 12, 12, 4, 4); }
                else if (id == ItemId.IronBar || id == ItemId.GoldBar || id == ItemId.HellstoneBar)
                { g.FillPolygon(br, new[] { new Point(6, 10), new Point(22, 10), new Point(25, 20), new Point(3, 20) }); g.DrawPolygon(Pens.Black, new[] { new Point(6, 10), new Point(22, 10), new Point(25, 20), new Point(3, 20) }); }
                else if (id == ItemId.Arrow)
                { g.DrawLine(handlePen, 5, 23, 22, 6); g.FillPolygon(Brushes.Silver, new[] { new Point(24, 4), new Point(17, 6), new Point(22, 11) }); }
                else if (id == ItemId.Stick) g.DrawLine(handlePen, 6, 22, 22, 6);
                else g.FillEllipse(br, 6, 8, 16, 14);
            }
            return bmp;
        }

        void LoadZombieSheet(Bitmap sheet)
        {
            int W = sheet.Width, H = sheet.Height, zStart = (int)(W * 0.25f);
            float cellW = (W - zStart) / 5f, cellH = H / 5f;
            for (int r = 0; r < 5; r++)
            {
                zombieWalkFrames[r] = new Bitmap[4];
                for (int c = 0; c < 4; c++)
                    zombieWalkFrames[r][c] = CropZombieCell(sheet, zStart + (int)(c * cellW), (int)(r * cellH), zStart + (int)((c + 1) * cellW), (int)((r + 1) * cellH), Zombie.W, Zombie.H);
                zombieDeadFrames[r] = CropZombieCell(sheet, zStart + (int)(4 * cellW), (int)(r * cellH), W, (int)((r + 1) * cellH), Zombie.W, Zombie.H);
            }
        }

        static Bitmap CropZombieCell(Bitmap sheet, int x0, int y0, int x1, int y1, int tw, int th)
        {
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(sheet.Width, x1); y1 = Math.Min(sheet.Height, y1);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
            {
                Color p = sheet.GetPixel(x, y);
                if (p.A < 20 || (p.R > 235 && p.G > 235 && p.B > 235)) continue;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
            if (maxX < minX) return null;
            int sw = maxX - minX + 1, sh = maxY - minY + 1;
            float sc = Math.Min(tw / (float)sw, th / (float)sh);
            int dw = Math.Max(1, (int)(sw * sc)), dh = Math.Max(1, (int)(sh * sc));
            var dst = new Bitmap(tw, th, PixelFormat.Format32bppPArgb);
            for (int ty = 0; ty < dh; ty++) for (int tx = 0; tx < dw; tx++)
            {
                Color p = sheet.GetPixel(minX + (int)(tx / sc), minY + (int)(ty / sc));
                if (p.A >= 20 && !(p.R > 238 && p.G > 238 && p.B > 238)) dst.SetPixel((tw - dw) / 2 + tx, th - dh + ty, p);
            }
            return dst;
        }

        // ================= ГЕНЕРАЦИЯ МИРА (Вода + Пещеры + Преисподняя с Лавой) =================
        void GenerateWorld()
        {
            Array.Clear(world, 0, world.Length);
            Array.Clear(walls, 0, walls.Length);
            Array.Clear(liqType, 0, liqType.Length);
            Array.Clear(liqLvl, 0, liqLvl.Length);
            Array.Clear(explored, 0, explored.Length);
            chests.Clear();

            for (int x = 0; x < WORLD_W; x++)
                surfaceY[x] = (int)(WORLD_H * 0.30f + Fbm1D(x * 0.025f) * 24 - 12);
            for (int pass = 0; pass < 3; pass++)
                for (int x = 1; x < WORLD_W - 1; x++)
                    surfaceY[x] = (surfaceY[x - 1] + surfaceY[x] * 2 + surfaceY[x + 1]) / 4;

            int hellTop = WORLD_H - 28;

            for (int x = 0; x < WORLD_W; x++)
            {
                int s = surfaceY[x];
                bool desert = x < WORLD_W * 0.25f, snow = x > WORLD_W * 0.75f;

                for (int y = s; y < WORLD_H; y++)
                {
                    if (y >= hellTop)
                    {
                        float hellCave = Fbm2D(x * 0.06f, y * 0.08f);
                        if (y > WORLD_H - 5) world[x, y] = TileId.Ash;
                        else if (hellCave > 0.43f || y > WORLD_H - 13)
                        {
                            world[x, y] = TileId.Air;
                            if (y >= WORLD_H - 12) { liqType[x, y] = 2; liqLvl[x, y] = 8; } // Лавовое озеро!
                        }
                        else
                        {
                            world[x, y] = Hash(x / 2, y / 2) > 0.85f ? TileId.Hellstone : TileId.Ash;
                        }
                        continue;
                    }

                    if (y > s && y < s + 6) walls[x, y] = desert ? WallId.SandWall : WallId.DirtWall;
                    else if (y >= s + 6) walls[x, y] = WallId.StoneWall;

                    if (y == s) world[x, y] = desert ? TileId.Sand : (snow ? TileId.Snow : TileId.Grass);
                    else if (y < s + 6) world[x, y] = desert ? TileId.Sand : (snow ? TileId.Ice : TileId.Dirt);
                    else
                    {
                        float cave = Fbm2D(x * 0.072f, y * 0.072f);
                        if (cave > 0.54f && y > s + 7)
                        {
                            world[x, y] = TileId.Air;
                            // Водяные карманы в пещерах
                            if (y < hellTop - 20 && Hash(x / 6, y / 6) > 0.90f && cave > 0.60f)
                            {
                                liqType[x, y] = 1; liqLvl[x, y] = 8;
                            }
                        }
                        else
                        {
                            world[x, y] = TileId.Stone;
                            float ore = Hash(x / 3, y / 3);
                            if (ore > 0.975f && y > s + 18) world[x, y] = TileId.GoldOre;
                            else if (ore > 0.945f && y > s + 10) world[x, y] = TileId.IronOre;
                            else if (ore > 0.895f && y > s + 5) world[x, y] = TileId.CoalOre;
                        }
                    }
                }
            }

            // Поверхностные озёра воды
            for (int x = 15; x < WORLD_W - 15; x++)
            {
                if (Hash(x / 10, 505) > 0.88f && surfaceY[x] > (int)(WORLD_H * 0.30f) + 2)
                {
                    int s = surfaceY[x];
                    for (int dy = 0; dy < 3; dy++)
                        if (world[x, s + dy] != TileId.Air) { world[x, s + dy] = TileId.Air; liqType[x, s + dy] = 1; liqLvl[x, s + dy] = 8; }
                }
            }

            // Деревья и кактусы
            for (int x = 4; x < WORLD_W - 4; x++)
            {
                int s = surfaceY[x];
                if (liqType[x, s] != 0) continue;
                if (world[x, s] == TileId.Sand && Hash(x, 777) > 0.88f)
                {
                    int ch = 2 + (int)(Hash(x, 333) * 3);
                    for (int i = 1; i <= ch; i++) world[x, s - i] = TileId.Cactus;
                }
                else if ((world[x, s] == TileId.Grass || world[x, s] == TileId.Snow) && Hash(x, 999) > 0.89f)
                {
                    GrowTree(x, s); x += 2;
                }
            }

            // Сундуки, Кристаллы жизни и Светящиеся кристаллы
            for (int x = 10; x < WORLD_W - 10; x += 6)
                for (int y = surfaceY[x] + 15; y < hellTop - 6; y++)
                    if (world[x, y] == TileId.Air && liqType[x, y] == 0 && IsSolid(world[x, y + 1]))
                    {
                        float r = Hash(x * 7, y * 13);
                        if (r > 0.975f) { world[x, y] = TileId.Chest; FillNaturalChest(x, y); break; }
                        else if (r > 0.955f) { world[x, y] = TileId.HeartCrystal; break; }
                        else if (r > 0.935f) { world[x, y] = TileId.Crystal; break; }
                    }

            RebuildMinimap();
        }

        void RebuildMinimap()
        {
            minimapBmp?.Dispose();
            minimapBmp = new Bitmap(WORLD_W, WORLD_H, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(minimapBmp)) g.Clear(Color.FromArgb(18, 18, 26));
            for (int x = 0; x < WORLD_W; x++)
                for (int y = 0; y < WORLD_H; y++)
                    if (explored[x, y]) SetMinimapPixel(x, y);
        }

        void SetMinimapPixel(int tx, int ty)
        {
            if (minimapBmp == null || !InBounds(tx, ty)) return;
            TileId t = world[tx, ty];
            Color c;
            if (liqType[tx, ty] == 1) c = Color.DodgerBlue;
            else if (liqType[tx, ty] == 2) c = Color.OrangeRed;
            else if (t == TileId.Air) c = walls[tx, ty] == WallId.None ? Color.FromArgb(85, 138, 195) : Color.FromArgb(42, 38, 46);
            else if (t == TileId.Grass) c = Color.ForestGreen;
            else if (t == TileId.Dirt) c = Color.SaddleBrown;
            else if (t == TileId.Stone) c = Color.Gray;
            else if (t == TileId.Ash) c = Color.FromArgb(55, 48, 55);
            else if (t == TileId.Hellstone) c = Color.OrangeRed;
            else if (t == TileId.Obsidian) c = Color.DarkSlateBlue;
            else if (t == TileId.Sand) c = Color.Khaki;
            else if (t == TileId.Snow || t == TileId.Ice) c = Color.AliceBlue;
            else if (t == TileId.GoldOre || t == TileId.Chest) c = Color.Gold;
            else if (t == TileId.HeartCrystal) c = Color.HotPink;
            else if (t == TileId.Crystal) c = Color.Cyan;
            else c = Color.DarkOliveGreen;
            minimapBmp.SetPixel(tx, ty, c);
        }

        void FillNaturalChest(int tx, int ty)
        {
            long key = ((long)tx << 20) | (uint)ty;
            var arr = new InvSlot[12];
            for (int i = 0; i < 12; i++) arr[i] = new InvSlot();
            arr[0] = new InvSlot(ItemId.IronBar, 3 + rnd.Next(5));
            arr[1] = new InvSlot(ItemId.HealingPotion, 2 + rnd.Next(3));
            arr[2] = new InvSlot(ItemId.Bomb, 3 + rnd.Next(5));
            arr[3] = new InvSlot(ItemId.Arrow, 15 + rnd.Next(20));
            if (rnd.Next(100) < 45) arr[4] = new InvSlot(ItemId.GoldBar, 2 + rnd.Next(4));
            if (rnd.Next(100) < 40) arr[5] = new InvSlot(ItemId.ObsidianPotion, 1);
            if (rnd.Next(100) < 35) arr[6] = new InvSlot(ItemId.SuspiciousEye, 1);
            chests[key] = arr;
        }

        void GrowTree(int x, int groundY)
        {
            int h = 5 + (int)(Hash(x, 111) * 4), topY = groundY - h;
            for (int i = 1; i <= h; i++) if (groundY - i >= 0) world[x, groundY - i] = TileId.Wood;
            for (int dx = -3; dx <= 3; dx++) for (int dy = -3; dy <= 2; dy++)
            {
                if (dx * dx + dy * dy > 7 + Hash(x + dx, topY + dy) * 3) continue;
                int tx = x + dx, ty = topY + dy;
                if (InBounds(tx, ty) && world[tx, ty] == TileId.Air) world[tx, ty] = TileId.Leaves;
            }
        }

        bool InBounds(int tx, int ty) => tx >= 0 && tx < WORLD_W && ty >= 0 && ty < WORLD_H;

        static bool IsSolid(TileId t) =>
            t != TileId.Air && t != TileId.Torch && t != TileId.Platform &&
            t != TileId.Workbench && t != TileId.Furnace && t != TileId.Chest &&
            t != TileId.HeartCrystal && t != TileId.Cactus && t != TileId.Crystal;

        void SpawnPlayer()
        {
            int center = WORLD_W / 2;
            Player spawned = null;
            for (int attempt = 0; attempt < 80 && spawned == null; attempt++)
            {
                int offset = (attempt + 1) / 2 * (attempt % 2 == 0 ? -1 : 1);
                int tx = Clamp(center + offset, 3, WORLD_W - 4);
                float px = tx * TILE + (TILE - Player.W) / 2f;
                float py = (surfaceY[tx] - 2) * TILE;
                bool blocked = false;
                int x1 = (int)(px / TILE), x2 = (int)((px + Player.W - 1) / TILE);
                int y1 = (int)(py / TILE), y2 = (int)((py + Player.H - 1) / TILE);
                for (int y = y1; y <= y2 && !blocked; y++)
                    for (int x = x1; x <= x2; x++)
                        if (InBounds(x, y) && IsSolid(world[x, y])) { blocked = true; break; }
                if (!blocked) spawned = new Player { X = px, Y = py };
            }
            player = spawned ?? new Player { X = center * TILE, Y = (surfaceY[center] - 4) * TILE };
            playerHP = maxHP; playerMana = maxMana; oxygen = 100f; invulnTimer = 4f; hookActive = false;
            mobSpawnTimer = 10f; zombieSpawnTimer = 10f; flyerSpawnTimer = 10f;
        }

        int GetTotalDefense()
        {
            int def = 0;
            for (int i = 0; i < 3; i++)
                if (armorSlots[i] != null && !armorSlots[i].IsEmpty())
                    def += items[armorSlots[i].Id].Defense;
            return def;
        }

        bool HasFullMoltenArmor() =>
            armorSlots[0]?.Id == ItemId.MoltenHelmet &&
            armorSlots[1]?.Id == ItemId.MoltenChest &&
            armorSlots[2]?.Id == ItemId.MoltenGreaves;

        // ================= УТИЛИТЫ =================
        float GetTimeOfDay() => ((float)worldTimeSec % DAY_LENGTH) / DAY_LENGTH;
        float GetLightLevel(float tod) => tod < 0.20f ? tod / 0.20f : (tod < 0.52f ? 1f : (tod < 0.72f ? 1f - (tod - 0.52f) / 0.20f : 0f));

        void AddFloatingText(string text, float x, float y, Color col, bool worldSpace = true) =>
            floats.Add(new FloatingText { Text = text, X = x, Y = y, VY = -36f, Life = 1.1f, MaxLife = 1.1f, Color = col, WorldSpace = worldSpace });

        void SpawnBurst(float wx, float wy, Color col, int count, float speed = 130f)
        {
            if (!UseParticles) return;
            for (int i = 0; i < count && particles.Count < MaxParticles; i++)
            {
                double ang = rnd.NextDouble() * Math.PI * 2;
                float sp = (float)(rnd.NextDouble() * speed);
                particles.Add(new Particle { X = wx, Y = wy, VX = (float)Math.Cos(ang) * sp, VY = (float)Math.Sin(ang) * sp - 40f, Life = 0.45f + (float)rnd.NextDouble() * 0.4f, Color = col, Size = 3 + rnd.Next(3), Gravity = true });
            }
        }

        void SpawnDrop(float wx, float wy, ItemId id, int count = 1)
        {
            if (id == ItemId.None || count <= 0) return;
            drops.Add(new DropEntity { X = wx - 10, Y = wy - 10, VX = (float)(rnd.NextDouble() * 110 - 55), VY = -130f - (float)rnd.NextDouble() * 60, Id = id, Count = count });
        }

        int CountItem(ItemId id)
        {
            int t = 0;
            for (int i = 0; i < 40; i++) if (invSlots[i].Id == id) t += invSlots[i].Count;
            return t;
        }

        bool ConsumeItem(ItemId id, int count)
        {
            if (CountItem(id) < count) return false;
            for (int i = 0; i < 40 && count > 0; i++)
                if (invSlots[i].Id == id)
                {
                    int take = Math.Min(count, invSlots[i].Count);
                    invSlots[i].Count -= take; count -= take;
                    if (invSlots[i].Count <= 0) invSlots[i] = new InvSlot();
                }
            return true;
        }

        int AddToInventory(ItemId id, int count)
        {
            if (id == ItemId.None || count <= 0) return count;
            int maxStack = items[id].MaxStack;
            for (int i = 0; i < 40 && count > 0; i++)
                if (invSlots[i].Id == id && invSlots[i].Count < maxStack)
                {
                    int add = Math.Min(count, maxStack - invSlots[i].Count);
                    invSlots[i].Count += add; count -= add;
                }
            for (int i = 0; i < 40 && count > 0; i++)
                if (invSlots[i].IsEmpty())
                {
                    int add = Math.Min(count, maxStack);
                    invSlots[i] = new InvSlot(id, add); count -= add;
                }
            return count;
        }

        void RefreshCraftList()
        {
            int ptx = (int)((player.X + Player.W / 2f) / TILE), pty = (int)((player.Y + Player.H / 2f) / TILE);
            bool hasBench = false, hasFurnace = false;
            for (int dx = -4; dx <= 4; dx++) for (int dy = -4; dy <= 4; dy++)
                if (InBounds(ptx + dx, pty + dy))
                {
                    if (world[ptx + dx, pty + dy] == TileId.Workbench) hasBench = true;
                    if (world[ptx + dx, pty + dy] == TileId.Furnace) hasFurnace = true;
                }

            var craftable = new List<(Recipe, bool)>();
            var locked = new List<(Recipe, bool)>();
            foreach (var r in allRecipes)
            {
                if (r.Station == TileId.Workbench && !hasBench) continue;
                if (r.Station == TileId.Furnace && !hasFurnace) continue;
                bool ok = true;
                foreach (var n in r.Needs) if (CountItem(n.Item1) < n.Item2) { ok = false; break; }
                if (ok) craftable.Add((r, true)); else locked.Add((r, false));
            }
            visibleRecipes.Clear();
            visibleRecipes.AddRange(craftable);
            visibleRecipes.AddRange(locked);
            recipeScroll = Clamp(recipeScroll, 0, Math.Max(0, visibleRecipes.Count - recipeRects.Length));
        }

        // ================= ВВОД =================
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.I || e.KeyCode == Keys.Tab)
            {
                if (state == GameState.Playing) { openChestKey = -1; RefreshCraftList(); state = GameState.Inventory; }
                else if (state == GameState.Inventory) { DropHeld(); openChestKey = -1; state = GameState.Playing; }
                else if (state == GameState.Settings) state = settingsReturnState;
                return;
            }
            if (state == GameState.Playing)
            {
                pressed.Add(e.KeyCode);
                if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9) selectedSlot = e.KeyCode - Keys.D1;
                if (e.KeyCode == Keys.D0) selectedSlot = 9;
                if (e.KeyCode == Keys.M) showFullMap = !showFullMap;
                if (e.KeyCode == Keys.H) TryQuickHeal();
                if (e.KeyCode == Keys.E) FireHook();
                if (e.KeyCode == Keys.F5) SaveWorld();
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e) { pressed.Remove(e.KeyCode); base.OnKeyUp(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (state == GameState.Playing)
            {
                if (e.Button == MouseButtons.Left) leftDown = true;
                if (e.Button == MouseButtons.Right) { rightDown = true; TryRightClickInteract(); }
            }
            else if (state == GameState.Menu && e.Button == MouseButtons.Left)
            {
                if (SaveExists() && btnContinue.Contains(e.Location) && LoadWorld()) state = GameState.Playing;
                else if (btnPlay.Contains(e.Location)) { ResetPlayerState(); GenerateWorld(); SpawnPlayer(); state = GameState.Playing; }
                else if (btnSettings.Contains(e.Location)) { settingsReturnState = GameState.Menu; state = GameState.Settings; }
                else if (btnQuit.Contains(e.Location)) Application.Exit();
            }
            else if (state == GameState.Settings && e.Button == MouseButtons.Left)
            {
                if (btnBack.Contains(e.Location)) { SaveSettings(); state = settingsReturnState; }
                else if (btnFpsToggle.Contains(e.Location)) { settingShowFps = !settingShowFps; SaveSettings(); }
                else if (btnGraphicsMinus.Contains(e.Location)) { graphicsQuality = (GraphicsQuality)Clamp(Q - 1, 0, 4); SaveSettings(); }
                else if (btnGraphicsPlus.Contains(e.Location)) { graphicsQuality = (GraphicsQuality)Clamp(Q + 1, 0, 4); SaveSettings(); }
                else if (btnInvMainMenu.Contains(e.Location) && settingsReturnState == GameState.Inventory) state = GameState.Menu;
            }
            else if (state == GameState.Inventory)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (btnInvSettings.Contains(e.Location)) { DropHeld(); settingsReturnState = GameState.Inventory; state = GameState.Settings; return; }
                    if (btnInvSave.Contains(e.Location)) { DropHeld(); SaveWorld(); return; }
                    if (btnInvMainMenu.Contains(e.Location)) { DropHeld(); state = GameState.Menu; LayoutAll(); return; }
                    HandleInventoryClick(e.Location, false);
                }
                else if (e.Button == MouseButtons.Right) HandleInventoryClick(e.Location, true);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) leftDown = false;
            if (e.Button == MouseButtons.Right) rightDown = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (state == GameState.Playing) selectedSlot = (selectedSlot - Math.Sign(e.Delta) + 10) % 10;
            else if (state == GameState.Inventory) recipeScroll = Clamp(recipeScroll - Math.Sign(e.Delta), 0, Math.Max(0, visibleRecipes.Count - recipeRects.Length));
            base.OnMouseWheel(e);
        }

        void HandleInventoryClick(Point pt, bool rightClick)
        {
            for (int i = 0; i < 40; i++)
                if (invRects[i].Contains(pt))
                {
                    if (rightClick && heldSlot == null && !invSlots[i].IsEmpty() && items[invSlots[i].Id].Tool == ToolKind.Armor)
                    {
                        int aIdx = (int)items[invSlots[i].Id].Armor;
                        var tmp = armorSlots[aIdx]; armorSlots[aIdx] = invSlots[i]; invSlots[i] = tmp ?? new InvSlot();
                        RefreshCraftList(); return;
                    }
                    ClickSlot(ref invSlots[i], rightClick); RefreshCraftList(); return;
                }

            for (int i = 0; i < 3; i++)
                if (armorRects[i].Contains(pt))
                {
                    if (heldSlot == null || items[heldSlot.Id].Armor == (ArmorSlot)i)
                    { ClickSlot(ref armorSlots[i], false); RefreshCraftList(); }
                    return;
                }

            if (openChestKey != -1 && chests.TryGetValue(openChestKey, out var cSlots))
                for (int i = 0; i < 12; i++)
                    if (chestRects[i].Contains(pt)) { ClickSlot(ref cSlots[i], rightClick); RefreshCraftList(); return; }

            for (int i = 0; i < recipeRects.Length; i++)
            {
                int idx = i + recipeScroll;
                if (idx >= visibleRecipes.Count || !recipeRects[i].Contains(pt)) continue;
                var (rec, can) = visibleRecipes[idx];
                if (!can) return;
                foreach (var n in rec.Needs) if (CountItem(n.Item1) < n.Item2) return;
                foreach (var n in rec.Needs) ConsumeItem(n.Item1, n.Item2);

                if (rightClick) AddToInventory(rec.Result, rec.ResultCount);
                else if (heldSlot == null) heldSlot = new InvSlot(rec.Result, rec.ResultCount);
                else if (heldSlot.Id == rec.Result && heldSlot.Count + rec.ResultCount <= items[rec.Result].MaxStack) heldSlot.Count += rec.ResultCount;
                else AddToInventory(rec.Result, rec.ResultCount);

                AddFloatingText($"+{rec.ResultCount} {items[rec.Result].Name}", ClientSize.Width * 0.5f, ClientSize.Height * 0.4f, Color.LightGreen, false);
                RefreshCraftList();
                return;
            }
        }

        void ClickSlot(ref InvSlot slot, bool rightClick)
        {
            if (!rightClick)
            {
                if (heldSlot == null) { if (!slot.IsEmpty()) { heldSlot = slot; slot = new InvSlot(); } }
                else if (slot.IsEmpty()) { slot = heldSlot; heldSlot = null; }
                else if (slot.Id == heldSlot.Id && slot.Count < items[slot.Id].MaxStack)
                {
                    int add = Math.Min(heldSlot.Count, items[slot.Id].MaxStack - slot.Count);
                    slot.Count += add; heldSlot.Count -= add;
                    if (heldSlot.Count <= 0) heldSlot = null;
                }
                else { var tmp = slot; slot = heldSlot; heldSlot = tmp; }
            }
            else
            {
                if (heldSlot == null && !slot.IsEmpty())
                {
                    int take = (slot.Count + 1) / 2;
                    heldSlot = new InvSlot(slot.Id, take);
                    slot.Count -= take;
                    if (slot.Count <= 0) slot = new InvSlot();
                }
                else if (heldSlot != null)
                {
                    if (slot.IsEmpty()) { slot = new InvSlot(heldSlot.Id, 1); heldSlot.Count--; if (heldSlot.Count <= 0) heldSlot = null; }
                    else if (slot.Id == heldSlot.Id && slot.Count < items[slot.Id].MaxStack) { slot.Count++; heldSlot.Count--; if (heldSlot.Count <= 0) heldSlot = null; }
                }
            }
        }

        void DropHeld()
        {
            if (heldSlot == null) return;
            heldSlot.Count = AddToInventory(heldSlot.Id, heldSlot.Count);
            if (heldSlot.Count <= 0) heldSlot = null;
        }

        // ================= ИГРОВОЙ ЦИКЛ =================
        void GameUpdate()
        {
            double now = sw.Elapsed.TotalSeconds;
            float dt = (float)(now - lastTimeSec);
            lastTimeSec = now;
            if (dt > 0.05f) dt = 0.05f;

            fpsFrames++; fpsTimer += dt;
            if (fpsTimer >= 0.5f) { fpsDisplay = (int)(fpsFrames / fpsTimer); fpsFrames = 0; fpsTimer = 0f; }

            if (state == GameState.Menu || state == GameState.Settings) { menuTime += dt; UpdateMenuHover(); Invalidate(); return; }
            if (state == GameState.Inventory)
            {
                Point mp = PointToClient(MousePosition);
                hoverInvSettings = btnInvSettings.Contains(mp); hoverInvSave = btnInvSave.Contains(mp); hoverInvMainMenu = btnInvMainMenu.Contains(mp);
                UpdateFloats(dt); Invalidate(); return;
            }

            worldTimeSec += dt; walkTime += dt; timeSinceLastDamage += dt;
            autosaveTimer -= dt;
            if (autosaveTimer <= 0f) { SaveWorld(false); autosaveTimer = 60f; }
            if (invulnTimer > 0) invulnTimer -= dt;
            if (potionCooldown > 0) potionCooldown -= dt;
            if (lavaImmunityTimer > 0) lavaImmunityTimer -= dt;
            if (lavaTickTimer > 0) lavaTickTimer -= dt;
            if (useCooldown > 0) useCooldown -= dt;
            if (damageFlash > 0) damageFlash = Math.Max(0, damageFlash - dt * 3f);

            playerMana = Math.Min(maxMana, playerMana + 5.5f * dt);

            UpdatePlayer(dt);
            UpdateHook(dt);
            UpdateLiquids(dt);
            UpdateFallenStars(dt);
            UpdateDrops(dt);
            UpdateProjectiles(dt);
            UpdateMobs(dt);
            UpdateZombies(dt);
            UpdateFlyers(dt);
            UpdateBoss(dt);
            UpdateParticles(dt);
            UpdateFloats(dt);
            UpdateFogOfWar();

            camX = ClampF(player.X + Player.W / 2f - ClientSize.Width / 2f, 0, WORLD_W * TILE - ClientSize.Width);
            camY = ClampF(player.Y + Player.H / 2f - ClientSize.Height / 2f, 0, WORLD_H * TILE - ClientSize.Height);

            HandleMouseActions(dt);
            Invalidate();
        }

        void UpdatePlayer(float dt)
        {
            int cx = Clamp((int)((player.X + Player.W / 2f) / TILE), 0, WORLD_W - 1);
            int cy = Clamp((int)((player.Y + Player.H / 2f) / TILE), 0, WORLD_H - 1);
            int headY = Clamp((int)((player.Y + 8) / TILE), 0, WORLD_H - 1);

            bool inWater = liqType[cx, cy] == 1 && liqLvl[cx, cy] >= 3;
            bool inLava = liqType[cx, cy] == 2 && liqLvl[cx, cy] >= 2;
            bool headSubmerged = liqType[cx, headY] == 1 && liqLvl[cx, headY] >= 4;

            if (headSubmerged)
            {
                oxygen = Math.Max(0f, oxygen - 14f * dt);
                if (oxygen <= 0f && lavaTickTimer <= 0f)
                {
                    DamagePlayerRaw(10, 0);
                    lavaTickTimer = 1.0f;
                }
            }
            else oxygen = Math.Min(100f, oxygen + 45f * dt);

            if (inLava && lavaImmunityTimer <= 0 && !HasFullMoltenArmor() && lavaTickTimer <= 0f)
            {
                DamagePlayerRaw(22, 0);
                AddFloatingText("Горит!", player.X + 14, player.Y - 22, Color.OrangeRed);
                SpawnBurst(player.X + 14, player.Y + 26, Color.OrangeRed, 10);
                lavaTickTimer = 0.55f;
            }

            float moveX = 0;
            if (pressed.Contains(Keys.A) || pressed.Contains(Keys.Left)) moveX -= 1;
            if (pressed.Contains(Keys.D) || pressed.Contains(Keys.Right)) moveX += 1;

            if (!hookLatched)
            {
                float spd = (inWater || inLava) ? 195f : 310f;
                player.VX = moveX * spd;
                if (moveX > 0) facing = 1; else if (moveX < 0) facing = -1;

                if (pressed.Contains(Keys.Space) || pressed.Contains(Keys.W) || pressed.Contains(Keys.Up))
                {
                    if (inWater) player.VY = Math.Max(-280f, player.VY - 1400f * dt);
                    else if (player.OnGround) { player.VY = -590f; player.OnGround = false; }
                }
                float grav = inWater ? 680f : (inLava ? 550f : 1750f);
                player.VY = Math.Min(inWater ? 340f : 1300f, player.VY + grav * dt);
            }

            player.X += player.VX * dt;
            CollidePlayerX();
            float preVY = player.VY, oldBottom = player.Y + Player.H;
            player.Y += player.VY * dt;
            CollidePlayerY(preVY, oldBottom, inWater || inLava);

            if (player.Y > WORLD_H * TILE + 120) SpawnPlayer();
            if (timeSinceLastDamage > 4f && playerHP < maxHP) playerHP = Math.Min(maxHP, playerHP + (int)Math.Max(1, 16 * dt));
            if (playerHP <= 0) SpawnPlayer();
        }

        void CollidePlayerX()
        {
            player.X = ClampF(player.X, 0, WORLD_W * TILE - Player.W);
            if (player.VX == 0) return;
            int x1 = (int)(player.X / TILE), x2 = (int)((player.X + Player.W - 1) / TILE);
            int y1 = (int)(player.Y / TILE), y2 = (int)((player.Y + Player.H - 1) / TILE);
            for (int y = y1; y <= y2; y++) for (int x = x1; x <= x2; x++)
                if (InBounds(x, y) && IsSolid(world[x, y]))
                { player.X = player.VX > 0 ? x * TILE - Player.W : (x + 1) * TILE; player.VX = 0; return; }
        }

        void CollidePlayerY(float preVY, float oldBottom, bool inLiquid)
        {
            int x1 = (int)(player.X / TILE), x2 = (int)((player.X + Player.W - 1) / TILE);
            int y1 = (int)(player.Y / TILE), y2 = (int)((player.Y + Player.H - 1) / TILE);
            bool dropThrough = pressed.Contains(Keys.S) || pressed.Contains(Keys.Down);
            player.OnGround = false;
            for (int y = y1; y <= y2; y++) for (int x = x1; x <= x2; x++)
            {
                if (!InBounds(x, y)) continue;
                TileId t = world[x, y];
                bool platHit = t == TileId.Platform && player.VY >= 0 && !dropThrough && oldBottom <= y * TILE + 6;
                if (IsSolid(t) || platHit)
                {
                    if (player.VY >= 0)
                    {
                        player.Y = y * TILE - Player.H; player.OnGround = true;
                        if (!inLiquid && preVY > 860 && t != TileId.Platform) DamagePlayer((int)((preVY - 860) / 22), 0);
                    }
                    else if (IsSolid(t)) player.Y = (y + 1) * TILE;
                    player.VY = 0; return;
                }
            }
        }

        void DamagePlayer(int rawDmg, float knockDir)
        {
            if (invulnTimer > 0 || rawDmg <= 0) return;
            int dmg = Math.Max(1, rawDmg - GetTotalDefense() / 2);
            DamagePlayerRaw(dmg, knockDir);
        }

        void DamagePlayerRaw(int dmg, float knockDir)
        {
            if (invulnTimer > 0 && knockDir != 0) return;
            playerHP -= dmg; timeSinceLastDamage = 0f;
            if (knockDir != 0) invulnTimer = 0.75f;
            damageFlash = 1f;
            AddFloatingText("-" + dmg, player.X + 14, player.Y - 10, Color.FromArgb(255, 80, 80));
            if (knockDir != 0) { player.VX = Math.Sign(knockDir) * 250f; player.VY = -220f; player.OnGround = false; hookLatched = false; hookActive = false; }
        }

        void TryQuickHeal()
        {
            if (potionCooldown > 0 || playerHP >= maxHP) return;
            if (ConsumeItem(ItemId.HealingPotion, 1))
            {
                int heal = Math.Min(55, maxHP - playerHP);
                playerHP += heal; potionCooldown = 12f;
                AddFloatingText("+" + heal + " HP", player.X + 14, player.Y - 14, Color.LightGreen);
                SpawnBurst(player.X + 14, player.Y + 26, Color.Red, 14);
            }
        }

        // ================= ЖИДКОСТИ (ВОДА + ЛАВА = ОБСИДИАН) =================
        void UpdateLiquids(float dt)
        {
            liquidTimer -= dt;
            if (liquidTimer > 0) return;
            liquidTimer = 0.065f;

            int x0 = Math.Max(1, (int)(camX / TILE) - 10);
            int x1 = Math.Min(WORLD_W - 2, (int)((camX + ClientSize.Width) / TILE) + 10);
            int y0 = Math.Max(1, (int)(camY / TILE) - 10);
            int y1 = Math.Min(WORLD_H - 2, (int)((camY + ClientSize.Height) / TILE) + 10);

            for (int y = y1; y >= y0; y--)
            {
                for (int x = x0; x <= x1; x++)
                {
                    byte lt = liqType[x, y], ll = liqLvl[x, y];
                    if (lt == 0 || ll == 0) continue;
                    if (IsSolid(world[x, y])) { liqType[x, y] = 0; liqLvl[x, y] = 0; continue; }

                    // Вниз
                    if (!IsSolid(world[x, y + 1]))
                    {
                        byte bt = liqType[x, y + 1], bl = liqLvl[x, y + 1];
                        if (bt != 0 && bt != lt)
                        {
                            world[x, y + 1] = TileId.Obsidian;
                            liqType[x, y + 1] = 0; liqLvl[x, y + 1] = 0;
                            liqLvl[x, y]--; if (liqLvl[x, y] == 0) liqType[x, y] = 0;
                            SpawnBurst(x * TILE + 16, (y + 1) * TILE + 16, Color.LightGray, 6, 70f);
                            continue;
                        }
                        if (bl < 8)
                        {
                            byte move = (byte)Math.Min(ll, 8 - bl);
                            liqType[x, y + 1] = lt; liqLvl[x, y + 1] += move;
                            liqLvl[x, y] -= move;
                            if (liqLvl[x, y] == 0) { liqType[x, y] = 0; continue; }
                            ll = liqLvl[x, y];
                        }
                    }

                    // В стороны
                    if (ll > 1)
                    {
                        int dir = ((x + y) & 1) == 0 ? 1 : -1;
                        for (int s = 0; s < 2 && liqLvl[x, y] > 1; s++)
                        {
                            int nx = x + (s == 0 ? dir : -dir);
                            if (IsSolid(world[nx, y])) continue;
                            byte nt = liqType[nx, y], nl = liqLvl[nx, y];
                            if (nt != 0 && nt != lt)
                            {
                                world[nx, y] = TileId.Obsidian;
                                liqType[nx, y] = 0; liqLvl[nx, y] = 0;
                                liqLvl[x, y]--; if (liqLvl[x, y] == 0) liqType[x, y] = 0;
                                SpawnBurst(nx * TILE + 16, y * TILE + 16, Color.LightGray, 6, 70f);
                            }
                            else if (nl + 1 < liqLvl[x, y])
                            {
                                liqType[nx, y] = lt; liqLvl[nx, y]++;
                                liqLvl[x, y]--;
                            }
                        }
                    }
                }
            }
        }

        void UpdateFallenStars(float dt)
        {
            if (GetLightLevel(GetTimeOfDay()) > 0.35f) return;
            starTimer -= dt;
            if (starTimer <= 0)
            {
                starTimer = 6f + (float)rnd.NextDouble() * 6f;
                int tx = Clamp((int)(player.X / TILE) + rnd.Next(-22, 23), 3, WORLD_W - 4);
                float sx = tx * TILE, sy = (surfaceY[tx] - 12) * TILE;
                SpawnBurst(sx, sy, Color.Yellow, 12, 160f);
                SpawnDrop(sx, sy, ItemId.FallenStar, 1);
            }
        }

        // ================= КРЮК, ДРОПЫ, СНАРЯДЫ, ВРАГИ =================
        void FireHook()
        {
            Point mp = PointToClient(MousePosition);
            float dx = (mp.X + camX) - (player.X + 14), dy = (mp.Y + camY) - (player.Y + 26);
            float len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            hookActive = true; hookLatched = false;
            hookX = player.X + 14; hookY = player.Y + 26;
            hookVX = dx / len * 960f; hookVY = dy / len * 960f;
        }

        void UpdateHook(float dt)
        {
            if (!hookActive) return;
            float pcx = player.X + 14, pcy = player.Y + 26;
            if (!hookLatched)
            {
                hookX += hookVX * dt; hookY += hookVY * dt;
                if (Dist2(hookX, hookY, pcx, pcy) > 360 * 360) { hookActive = false; return; }
                int tx = (int)(hookX / TILE), ty = (int)(hookY / TILE);
                if (InBounds(tx, ty) && IsSolid(world[tx, ty])) { hookLatched = true; SpawnBurst(hookX, hookY, Color.LightGray, 6, 80f); }
            }
            else
            {
                if (pressed.Contains(Keys.Space)) { hookActive = false; hookLatched = false; player.VY = -520f; return; }
                int tx = (int)(hookX / TILE), ty = (int)(hookY / TILE);
                if (!InBounds(tx, ty) || !IsSolid(world[tx, ty])) { hookActive = false; hookLatched = false; return; }
                float dx = hookX - pcx, dy = hookY - pcy, d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d > 26f) { player.VX = dx / d * 680f; player.VY = dy / d * 680f; }
                else { player.VX = 0; player.VY = 0; }
            }
        }

        void UpdateDrops(float dt)
        {
            float pcx = player.X + 14, pcy = player.Y + 26;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i]; d.Age += dt;
                d.VY = Math.Min(700f, d.VY + 1100f * dt);
                d.X += d.VX * dt; d.VX *= 0.92f; d.Y += d.VY * dt;
                int tx = Clamp((int)((d.X + 8) / TILE), 0, WORLD_W - 1);
                int ty = Clamp((int)((d.Y + 18) / TILE), 0, WORLD_H - 1);
                if (IsSolid(world[tx, ty]) || world[tx, ty] == TileId.Platform) { d.Y = ty * TILE - 18; d.VY = 0; }
                if (d.Age > 0.25f)
                {
                    float dx = pcx - (d.X + 8), dy = pcy - (d.Y + 8), d2 = dx * dx + dy * dy;
                    if (d2 < 88 * 88)
                    {
                        float dist = (float)Math.Sqrt(d2);
                        if (dist < 22f && AddToInventory(d.Id, d.Count) == 0)
                        {
                            AddFloatingText($"+{d.Count} {items[d.Id].Name}", pcx, pcy - 24, Color.LightYellow);
                            drops[i] = drops[drops.Count - 1]; drops.RemoveAt(drops.Count - 1); continue;
                        }
                        if (dist >= 1f) { d.X += dx / dist * 390f * dt; d.Y += dy / dist * 390f * dt; }
                    }
                }
                if (d.Age > 120f) { drops[i] = drops[drops.Count - 1]; drops.RemoveAt(drops.Count - 1); }
            }
        }

        void ExplodeBomb(float wx, float wy, int dmg)
        {
            int cx = (int)(wx / TILE), cy = (int)(wy / TILE);
            SpawnBurst(wx, wy, Color.OrangeRed, 32, 240f);
            SpawnBurst(wx, wy, Color.Gold, 16, 180f);
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    if (dx * dx + dy * dy > 5) continue;
                    int tx = cx + dx, ty = cy + dy;
                    if (InBounds(tx, ty) && world[tx, ty] != TileId.Air && world[tx, ty] != TileId.Chest)
                        BreakTile(tx, ty, 999);
                }
            foreach (var m in mobs) if (!m.Dead && Dist2(wx, wy, m.X + 12, m.Y + 9) < 96 * 96) HitSlime(m, dmg, Math.Sign(m.X - wx));
            foreach (var z in zombies) if (!z.Dead && Dist2(wx, wy, z.X + 14, z.Y + 26) < 96 * 96) HitZombie(z, dmg, Math.Sign(z.X - wx));
            foreach (var f in flyers) if (!f.Dead && Dist2(wx, wy, f.X + 14, f.Y + 13) < 96 * 96) HitFlyer(f, dmg, Math.Sign(f.X - wx));
            if (boss != null && Dist2(wx, wy, boss.X + 36, boss.Y + 36) < 110 * 110) HitBoss(dmg);
        }

        void UpdateProjectiles(float dt)
        {
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var p = projectiles[i]; p.Life -= dt;
                if (p.Kind == 0 || p.Kind == 2) p.VY += (p.Kind == 2 ? 900f : 620f) * dt;
                p.X += p.VX * dt; p.Y += p.VY * dt;

                int tx = (int)(p.X / TILE), ty = (int)(p.Y / TILE);
                if (p.Kind == 2) // Бомба
                {
                    if (InBounds(tx, ty) && IsSolid(world[tx, ty])) { p.X -= p.VX * dt; p.Y -= p.VY * dt; p.VX *= 0.4f; p.VY *= -0.35f; }
                    if (p.Life <= 0) { ExplodeBomb(p.X, p.Y, p.Damage); projectiles[i] = projectiles[projectiles.Count - 1]; projectiles.RemoveAt(projectiles.Count - 1); }
                    continue;
                }

                if (!InBounds(tx, ty) || IsSolid(world[tx, ty]) || p.Life <= 0)
                {
                    if (InBounds(tx, ty) && IsSolid(world[tx, ty]))
                    {
                        SpawnBurst(p.X, p.Y, p.Kind == 0 ? Color.LightGray : Color.OrangeRed, 5, 70f);
                        if (p.Kind == 0 && rnd.Next(100) < 40) SpawnDrop(p.X - p.VX * dt, p.Y - p.VY * dt, ItemId.Arrow, 1);
                    }
                    projectiles[i] = projectiles[projectiles.Count - 1]; projectiles.RemoveAt(projectiles.Count - 1); continue;
                }

                if (p.Kind == 3) // Огненный шар беса -> в игрока
                {
                    if (p.X >= player.X && p.X <= player.X + Player.W && p.Y >= player.Y && p.Y <= player.Y + Player.H)
                    {
                        DamagePlayer(p.Damage, Math.Sign(p.VX));
                        projectiles[i] = projectiles[projectiles.Count - 1]; projectiles.RemoveAt(projectiles.Count - 1);
                    }
                    continue;
                }

                bool hit = false;
                foreach (var m in mobs) if (!m.Dead && p.X >= m.X && p.X <= m.X + Mob.W && p.Y >= m.Y && p.Y <= m.Y + Mob.H) { HitSlime(m, p.Damage, Math.Sign(p.VX)); hit = true; break; }
                if (!hit) foreach (var z in zombies) if (!z.Dead && p.X >= z.X && p.X <= z.X + Zombie.W && p.Y >= z.Y && p.Y <= z.Y + Zombie.H) { HitZombie(z, p.Damage, Math.Sign(p.VX)); hit = true; break; }
                if (!hit) foreach (var f in flyers) if (!f.Dead && p.X >= f.X && p.X <= f.X + FlyingEnemy.W && p.Y >= f.Y && p.Y <= f.Y + FlyingEnemy.H) { HitFlyer(f, p.Damage, Math.Sign(p.VX)); hit = true; break; }
                if (!hit && boss != null && p.X >= boss.X && p.X <= boss.X + boss.W && p.Y >= boss.Y && p.Y <= boss.Y + boss.H) { HitBoss(p.Damage); hit = true; }
                if (hit)
                {
                    if (p.Kind == 1) SpawnBurst(p.X, p.Y, Color.OrangeRed, 10, 120f);
                    projectiles[i] = projectiles[projectiles.Count - 1]; projectiles.RemoveAt(projectiles.Count - 1);
                }
            }
        }

        void HitSlime(Mob m, int dmg, float dir)
        {
            bool crit = rnd.Next(100) < 12; int fin = crit ? (int)(dmg * 1.6f) : dmg;
            m.HP -= fin; m.VX = dir * 210f; m.VY = -180f; m.OnGround = false;
            AddFloatingText((crit ? "КРИТ! " : "") + "-" + fin, m.X + 12, m.Y - 8, crit ? Color.Gold : Color.White);
            SpawnBurst(m.X + 12, m.Y + 9, Color.LightGreen, 8);
            if (m.HP <= 0) { m.Dead = true; SpawnDrop(m.X + 12, m.Y, ItemId.Gel, 1 + rnd.Next(3)); }
        }

        void HitZombie(Zombie z, int dmg, float dir)
        {
            bool crit = rnd.Next(100) < 12; int fin = crit ? (int)(dmg * 1.6f) : dmg;
            z.HP -= fin; z.VX = dir * 195f; z.VY = -160f; z.OnGround = false;
            AddFloatingText((crit ? "КРИТ! " : "") + "-" + fin, z.X + 14, z.Y - 8, crit ? Color.Gold : Color.White);
            SpawnBurst(z.X + 14, z.Y + 20, z.IsSkeleton ? Color.LightGray : Color.DarkRed, 10);
            if (z.HP <= 0)
            {
                z.HP = 0; z.Dead = true; z.DeathTimer = 3f;
                int roll = rnd.Next(100);
                if (z.IsSkeleton) { if (roll < 50) SpawnDrop(z.X + 14, z.Y + 20, ItemId.GoldOre, 1 + rnd.Next(2)); else SpawnDrop(z.X + 14, z.Y + 20, ItemId.Arrow, 5 + rnd.Next(8)); }
                else if (roll < 30) SpawnDrop(z.X + 14, z.Y + 20, ItemId.IronOre, 1 + rnd.Next(2));
                else if (roll < 55) SpawnDrop(z.X + 14, z.Y + 20, ItemId.Arrow, 3 + rnd.Next(5));
                else if (roll < 80) SpawnDrop(z.X + 14, z.Y + 20, ItemId.HealingPotion, 1);
            }
        }

        void HitFlyer(FlyingEnemy f, int dmg, float dir)
        {
            f.HP -= dmg; f.VX = dir * 210f; f.VY = -90f;
            AddFloatingText("-" + dmg, f.X + 14, f.Y - 8, Color.White);
            SpawnBurst(f.X + 14, f.Y + 13, f.IsImp ? Color.OrangeRed : Color.IndianRed, 8);
            if (f.HP <= 0)
            {
                f.Dead = true;
                if (f.IsImp && rnd.Next(100) < 40) SpawnDrop(f.X + 14, f.Y + 13, ItemId.Hellstone, 1 + rnd.Next(2));
                else if (rnd.Next(100) < 35) SpawnDrop(f.X + 14, f.Y + 13, ItemId.HealingPotion, 1);
            }
        }

        void HitBoss(int dmg)
        {
            if (boss == null) return;
            bool crit = rnd.Next(100) < 15; int fin = crit ? (int)(dmg * 1.5f) : dmg;
            boss.HP -= fin;
            AddFloatingText((crit ? "КРИТ! " : "") + "-" + fin, boss.X + boss.W / 2f, boss.Y - 10, crit ? Color.Gold : Color.Orange);
            SpawnBurst(boss.X + boss.W / 2f, boss.Y + boss.H / 2f, boss.IsKingSlime ? Color.DeepSkyBlue : Color.Red, 10);
            if (boss.IsKingSlime && rnd.Next(100) < 30 && mobs.Count < 10)
                mobs.Add(new Mob { X = boss.X + boss.W / 2f, Y = boss.Y, VX = rnd.Next(-160, 160), VY = -350f, HP = 22, MaxHP = 22, Variant = 1 });

            if (boss.HP <= boss.MaxHP / 2 && boss.Phase == 1)
            {
                boss.Phase = 2;
                AddFloatingText((boss.IsKingSlime ? "Король Слизней" : "Глаз Ночи") + " в ярости!", ClientSize.Width / 2f, ClientSize.Height * 0.25f, Color.Red, false);
            }
            if (boss.HP <= 0)
            {
                SpawnBurst(boss.X + boss.W / 2f, boss.Y + boss.H / 2f, Color.Gold, 45, 260f);
                SpawnDrop(boss.X + 36, boss.Y + 36, ItemId.GoldBar, 8 + rnd.Next(6));
                SpawnDrop(boss.X + 36, boss.Y + 36, ItemId.HealingPotion, 3);
                if (boss.IsKingSlime) SpawnDrop(boss.X + 36, boss.Y + 36, ItemId.Gel, 20);
                else SpawnDrop(boss.X + 36, boss.Y + 36, ItemId.Arrow, 30);
                AddFloatingText((boss.IsKingSlime ? "Король Слизней" : "Глаз Ночи") + " повержен!", ClientSize.Width / 2f, ClientSize.Height * 0.3f, Color.Gold, false);
                boss = null;
            }
        }

        void MoveEntity(ref float ex, ref float ey, ref float evx, ref float evy, int ew, int eh, ref bool onGround, float dt, bool autoJump)
        {
            float nx = ex + evx * dt;
            if (nx < 0 || nx + ew > WORLD_W * TILE) evx = 0;
            else
            {
                int x1 = (int)(nx / TILE), x2 = (int)((nx + ew - 1) / TILE), y1 = (int)(ey / TILE), y2 = (int)((ey + eh - 1) / TILE);
                bool hit = false;
                for (int y = y1; y <= y2 && !hit; y++) for (int x = x1; x <= x2 && !hit; x++)
                    if (InBounds(x, y) && IsSolid(world[x, y])) hit = true;
                if (!hit) ex = nx; else { if (autoJump && onGround) { evy = -460f; onGround = false; } evx = 0; }
            }
            float oldB = ey + eh, ny = ey + evy * dt; onGround = false;
            int mx1 = (int)(ex / TILE), mx2 = (int)((ex + ew - 1) / TILE), my1 = (int)(ny / TILE), my2 = (int)((ny + eh - 1) / TILE);
            for (int y = my1; y <= my2; y++) for (int x = mx1; x <= mx2; x++)
            {
                if (!InBounds(x, y)) continue; TileId t = world[x, y];
                bool plat = t == TileId.Platform && evy >= 0 && oldB <= y * TILE + 6;
                if (IsSolid(t) || plat)
                {
                    if (evy >= 0) { ey = y * TILE - eh; onGround = true; } else if (IsSolid(t)) ey = (y + 1) * TILE;
                    evy = 0; return;
                }
            }
            ey = ny;
        }

        void UpdateMobs(float dt)
        {
            float light = GetLightLevel(GetTimeOfDay());
            if (mobs.Count < (light < 0.4f ? 6 : 3))
            {
                mobSpawnTimer -= dt;
                if (mobSpawnTimer <= 0)
                {
                    mobSpawnTimer = 4.5f + (float)rnd.NextDouble() * 4f;
                    int tx = Clamp((int)(player.X / TILE) + (rnd.Next(2) == 0 ? -1 : 1) * (15 + rnd.Next(12)), 3, WORLD_W - 4);
                    int v = (player.Y / TILE > surfaceY[tx] + 15) ? 2 : (light < 0.4f ? rnd.Next(2) : 0);
                    int hp = v == 0 ? 25 : (v == 1 ? 45 : 70);
                    mobs.Add(new Mob { X = tx * TILE, Y = (surfaceY[tx] - 2) * TILE, HP = hp, MaxHP = hp, Variant = v });
                }
            }
            for (int i = mobs.Count - 1; i >= 0; i--)
            {
                var m = mobs[i]; if (m.Dead) { mobs.RemoveAt(i); continue; }
                m.VY = Math.Min(1100f, m.VY + 1650f * dt); m.JumpTimer -= dt;
                if (m.OnGround && m.JumpTimer <= 0) { m.Facing = player.X >= m.X ? 1 : -1; m.VX = m.Facing * (m.Variant == 1 ? 190f : 155f); m.VY = -420f; m.OnGround = false; m.JumpTimer = 1.2f + (float)rnd.NextDouble(); }
                MoveEntity(ref m.X, ref m.Y, ref m.VX, ref m.VY, Mob.W, Mob.H, ref m.OnGround, dt, false);
                if (m.Y > WORLD_H * TILE + 80) { mobs.RemoveAt(i); continue; }
                if (m.DamageCooldown > 0) m.DamageCooldown -= dt;
                if (m.DamageCooldown <= 0 && m.X < player.X + Player.W && m.X + Mob.W > player.X && m.Y < player.Y + Player.H && m.Y + Mob.H > player.Y)
                { DamagePlayer(m.Variant == 2 ? 18 : (m.Variant == 1 ? 13 : 9), player.X - m.X); m.DamageCooldown = 0.9f; }
            }
        }

        void UpdateZombies(float dt)
        {
            float light = GetLightLevel(GetTimeOfDay());
            bool underground = player.Y / TILE > surfaceY[Clamp((int)(player.X / TILE), 0, WORLD_W - 1)] + 15;
            if ((light < 0.35f || underground) && zombies.Count < 6)
            {
                zombieSpawnTimer -= dt;
                if (zombieSpawnTimer <= 0)
                {
                    zombieSpawnTimer = 5f + (float)rnd.NextDouble() * 4f;
                    int tx = Clamp((int)(player.X / TILE) + (rnd.Next(2) == 0 ? -1 : 1) * (17 + rnd.Next(12)), 3, WORLD_W - 4);
                    int type = rnd.Next(5);
                    int sy = underground ? Clamp((int)(player.Y / TILE) - 3, 5, WORLD_H - 10) : surfaceY[tx] - 3;
                    if (!IsSolid(world[tx, sy]))
                        zombies.Add(new Zombie { X = tx * TILE, Y = sy * TILE, HP = underground ? 95 : ZombieHP[type], MaxHP = underground ? 95 : ZombieHP[type], Type = type, IsSkeleton = underground });
                }
            }
            for (int i = zombies.Count - 1; i >= 0; i--)
            {
                var z = zombies[i];
                if (z.Dead) { z.DeathTimer -= dt; if (z.DeathTimer <= 0) zombies.RemoveAt(i); continue; }
                if (!z.IsSkeleton && light > 0.65f && z.Y < surfaceY[Clamp((int)(z.X / TILE), 0, WORLD_W - 1)] * TILE)
                { z.HP -= (int)Math.Max(1, 28 * dt); if (z.HP <= 0) { z.Dead = true; z.DeathTimer = 3f; continue; } }
                z.VY = Math.Min(1100f, z.VY + 1700f * dt); z.Facing = player.X >= z.X ? 1 : -1;
                if (z.OnGround) { z.VX = z.Facing * (z.IsSkeleton ? 120f : ZombieSpeed[z.Type]); z.WalkPhase += dt * 10f; }
                if (z.JumpCooldown > 0) z.JumpCooldown -= dt;
                MoveEntity(ref z.X, ref z.Y, ref z.VX, ref z.VY, Zombie.W, Zombie.H, ref z.OnGround, dt, z.JumpCooldown <= 0);
                if (!z.OnGround) z.JumpCooldown = 0.5f;
                if (z.Y > WORLD_H * TILE + 80) { zombies.RemoveAt(i); continue; }
                if (z.DamageCooldown > 0) z.DamageCooldown -= dt;
                if (z.DamageCooldown <= 0 && z.X < player.X + Player.W && z.X + Zombie.W > player.X && z.Y < player.Y + Player.H && z.Y + Zombie.H > player.Y)
                { DamagePlayer(z.IsSkeleton ? 20 : ZombieDamage[z.Type], player.X - z.X); z.DamageCooldown = 0.9f; }
            }
        }

        bool FlyerHitsWall(float fx, float fy)
        {
            int x1 = (int)(fx / TILE), x2 = (int)((fx + FlyingEnemy.W - 1) / TILE);
            int y1 = (int)(fy / TILE), y2 = (int)((fy + FlyingEnemy.H - 1) / TILE);
            for (int y = y1; y <= y2; y++)
                for (int x = x1; x <= x2; x++)
                    if (!InBounds(x, y) || IsSolid(world[x, y])) return true;
            return false;
        }

        void UpdateFlyers(float dt)
        {
            float light = GetLightLevel(GetTimeOfDay());
            int ptx = Clamp((int)(player.X / TILE), 0, WORLD_W - 1);
            bool underground = player.Y / TILE > surfaceY[ptx] + 10;
            bool inHell = player.Y / TILE >= WORLD_H - 34;

            if (((light < 0.35f && !underground) || inHell) && flyers.Count < 4)
            {
                flyerSpawnTimer -= dt;
                if (flyerSpawnTimer <= 0)
                {
                    flyerSpawnTimer = 6f + (float)rnd.NextDouble() * 4f;
                    float sx = ClampF(player.X + (rnd.Next(2) == 0 ? -1 : 1) * 560, 2 * TILE, (WORLD_W - 3) * TILE);
                    float sy = ClampF(player.Y - 140, 2 * TILE, (WORLD_H - 4) * TILE);
                    int tx = (int)(sx / TILE), ty = (int)(sy / TILE);
                    if (!FlyerHitsWall(sx, sy) && walls[tx, ty] != WallId.WoodWall)
                        flyers.Add(new FlyingEnemy { X = sx, Y = sy, HP = inHell ? 80 : 50, MaxHP = inHell ? 80 : 50, IsImp = inHell, ShootTimer = 2f });
                }
            }

            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                if (f.Dead || (!f.IsImp && light > 0.65f)) { flyers.RemoveAt(i); continue; }

                f.Phase += dt * 3f;
                float dx = (player.X + 14) - (f.X + 14), dy = (player.Y + 20) - (f.Y + 13) + (float)Math.Sin(f.Phase) * 45f;
                float d = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                f.VX += (dx / d * (f.IsImp ? 115f : 155f) - f.VX) * 2.4f * dt;
                f.VY += (dy / d * (f.IsImp ? 115f : 155f) - f.VY) * 2.4f * dt;

                // Отскок от твёрдых блоков (как в Terraria)
                bool stuck = FlyerHitsWall(f.X, f.Y);
                float nx = f.X + f.VX * dt;
                if (stuck || !FlyerHitsWall(nx, f.Y)) f.X = nx;
                else f.VX = -f.VX * 0.75f;

                float ny = f.Y + f.VY * dt;
                if (stuck || !FlyerHitsWall(f.X, ny)) f.Y = ny;
                else f.VY = -f.VY * 0.75f;

                if (f.IsImp)
                {
                    f.ShootTimer -= dt;
                    if (f.ShootTimer <= 0 && d < 520f)
                    {
                        f.ShootTimer = 2.6f;
                        projectiles.Add(new Projectile { X = f.X + 14, Y = f.Y + 13, VX = dx / d * 360f, VY = dy / d * 360f, Damage = 22, Kind = 3, Life = 3f });
                    }
                }
                if (f.DamageCooldown > 0) f.DamageCooldown -= dt;
                if (f.DamageCooldown <= 0 && f.X < player.X + Player.W && f.X + FlyingEnemy.W > player.X && f.Y < player.Y + Player.H && f.Y + FlyingEnemy.H > player.Y)
                { DamagePlayer(f.IsImp ? 20 : 14, player.X - f.X); f.DamageCooldown = 1f; }
            }
        }

        void UpdateBoss(float dt)
        {
            if (boss == null) return;
            if (!boss.IsKingSlime && GetLightLevel(GetTimeOfDay()) > 0.65f) { boss.Y -= 420f * dt; if (boss.Y < -200) boss = null; return; }
            float pcx = player.X + 14, pcy = player.Y + 26, bcx = boss.X + boss.W / 2f, bcy = boss.Y + boss.H / 2f;

            if (boss.IsKingSlime)
            {
                boss.VY = Math.Min(1100f, boss.VY + 1500f * dt);
                boss.ActionTimer -= dt;
                if (boss.OnGround && boss.ActionTimer <= 0)
                {
                    boss.VX = Math.Sign(pcx - bcx) * (boss.Phase == 2 ? 290f : 210f);
                    boss.VY = boss.Phase == 2 ? -640f : -540f;
                    boss.OnGround = false;
                    boss.ActionTimer = boss.Phase == 2 ? 0.8f : 1.4f;
                }
                MoveEntity(ref boss.X, ref boss.Y, ref boss.VX, ref boss.VY, boss.W, boss.H, ref boss.OnGround, dt, false);
            }
            else
            {
                if (boss.Dashing) { boss.DashTimer -= dt; boss.X += boss.VX * dt; boss.Y += boss.VY * dt; if (boss.DashTimer <= 0) boss.Dashing = false; }
                else
                {
                    boss.VX = (pcx + (float)Math.Sin(worldTimeSec * 1.8) * 190f - bcx) * 2.5f;
                    boss.VY = (pcy - 180f + (float)Math.Cos(worldTimeSec * 2.4) * 50f - bcy) * 2.5f;
                    boss.X += boss.VX * dt; boss.Y += boss.VY * dt;
                    boss.ActionTimer -= dt;
                    if (boss.ActionTimer <= 0)
                    {
                        float dx = pcx - bcx, dy = pcy - bcy, d = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                        float spd = boss.Phase == 2 ? 560f : 420f;
                        boss.VX = dx / d * spd; boss.VY = dy / d * spd; boss.Dashing = true; boss.DashTimer = 0.65f; boss.ActionTimer = boss.Phase == 2 ? 1.5f : 2.5f;
                    }
                }
            }

            if (boss.DamageCooldown > 0) boss.DamageCooldown -= dt;
            if (boss.DamageCooldown <= 0 && boss.X < player.X + Player.W && boss.X + boss.W > player.X && boss.Y < player.Y + Player.H && boss.Y + boss.H > player.Y)
            { DamagePlayer(boss.Phase == 2 ? 28 : 20, player.X - boss.X); boss.DamageCooldown = 0.9f; }
        }

        // ================= МЫШЬ В МИРЕ =================
        void TryRightClickInteract()
        {
            Point mp = PointToClient(MousePosition);
            int tx = (int)((mp.X + camX) / TILE), ty = (int)((mp.Y + camY) / TILE);
            if (!InBounds(tx, ty)) return;
            if (Dist2(tx + 0.5f, ty + 0.5f, (player.X + 14) / TILE, (player.Y + 26) / TILE) > MAX_RANGE * MAX_RANGE) return;

            if (world[tx, ty] == TileId.Chest)
            {
                long key = ((long)tx << 20) | (uint)ty;
                if (!chests.ContainsKey(key)) { var arr = new InvSlot[12]; for (int i = 0; i < 12; i++) arr[i] = new InvSlot(); chests[key] = arr; }
                openChestKey = key; RefreshCraftList(); state = GameState.Inventory; rightDown = false;
            }
        }

        void HandleMouseActions(float dt)
        {
            if (swingTimer > 0) { swingTimer -= dt; PerformSwordHitCheck(); }

            var slot = invSlots[selectedSlot];
            var meta = slot != null && !slot.IsEmpty() ? items[slot.Id] : null;
            Point mp = PointToClient(MousePosition);
            float wmx = mp.X + camX, wmy = mp.Y + camY;
            int tx = (int)(wmx / TILE), ty = (int)(wmy / TILE);
            bool inRange = Dist2(tx + 0.5f, ty + 0.5f, (player.X + 14) / TILE, (player.Y + 26) / TILE) <= MAX_RANGE * MAX_RANGE;

            if (leftDown && meta != null)
            {
                if (meta.Tool == ToolKind.Consumable && useCooldown <= 0)
                {
                    useCooldown = meta.Cooldown; leftDown = false;
                    if (slot.Id == ItemId.HealingPotion) TryQuickHeal();
                    else if (slot.Id == ItemId.ManaPotion && playerMana < maxMana)
                    { ConsumeItem(ItemId.ManaPotion, 1); playerMana = Math.Min(maxMana, playerMana + 50); AddFloatingText("+50 MP", player.X + 14, player.Y - 14, Color.DeepSkyBlue); }
                    else if (slot.Id == ItemId.ObsidianPotion)
                    { ConsumeItem(ItemId.ObsidianPotion, 1); lavaImmunityTimer = 45f; AddFloatingText("Иммунитет к лаве 45с!", player.X + 14, player.Y - 14, Color.MediumPurple); }
                    else if (slot.Id == ItemId.HeartCrystal && maxHP < 200)
                    { ConsumeItem(ItemId.HeartCrystal, 1); maxHP += 20; playerHP = Math.Min(maxHP, playerHP + 20); AddFloatingText("Макс. HP +20!", player.X + 14, player.Y - 14, Color.HotPink); }
                    else if (slot.Id == ItemId.ManaCrystal && maxMana < 200)
                    { ConsumeItem(ItemId.ManaCrystal, 1); maxMana += 20; playerMana = Math.Min(maxMana, playerMana + 20); AddFloatingText("Макс. MP +20!", player.X + 14, player.Y - 14, Color.DodgerBlue); }
                    else if (slot.Id == ItemId.SuspiciousEye)
                    {
                        if (GetLightLevel(GetTimeOfDay()) < 0.35f && boss == null)
                        { ConsumeItem(ItemId.SuspiciousEye, 1); boss = new BossEntity { X = player.X + 260, Y = player.Y - 300, HP = 650, MaxHP = 650, IsKingSlime = false }; AddFloatingText("Пробудился Глаз Ночи!", ClientSize.Width / 2f, ClientSize.Height * 0.25f, Color.MediumPurple, false); }
                        else AddFloatingText("Нужна ночь и нет другого босса!", player.X + 14, player.Y - 14, Color.Orange);
                    }
                    else if (slot.Id == ItemId.SlimeCrown && boss == null)
                    { ConsumeItem(ItemId.SlimeCrown, 1); boss = new BossEntity { X = player.X + 260, Y = player.Y - 240, HP = 750, MaxHP = 750, IsKingSlime = true }; AddFloatingText("Король Слизней пробудился!", ClientSize.Width / 2f, ClientSize.Height * 0.25f, Color.DeepSkyBlue, false); }
                    return;
                }
                else if (meta.Tool == ToolKind.Bow && useCooldown <= 0)
                {
                    if (ConsumeItem(ItemId.Arrow, 1))
                    {
                        useCooldown = meta.Cooldown;
                        float dx = wmx - (player.X + 14), dy = wmy - (player.Y + 20), len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                        facing = dx >= 0 ? 1 : -1;
                        projectiles.Add(new Projectile { X = player.X + 14, Y = player.Y + 20, VX = dx / len * 760f, VY = dy / len * 760f, Damage = meta.Damage, Kind = 0 });
                    }
                    else { AddFloatingText("Нет стрел!", player.X + 14, player.Y - 10, Color.Orange); leftDown = false; }
                    return;
                }
                else if (meta.Tool == ToolKind.Magic && useCooldown <= 0)
                {
                    if (playerMana >= meta.ManaCost)
                    {
                        playerMana -= meta.ManaCost; useCooldown = meta.Cooldown;
                        float dx = wmx - (player.X + 14), dy = wmy - (player.Y + 20), len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                        facing = dx >= 0 ? 1 : -1;
                        projectiles.Add(new Projectile { X = player.X + 14, Y = player.Y + 20, VX = dx / len * 620f, VY = dy / len * 620f, Damage = meta.Damage, Kind = 1, Life = 2.5f });
                    }
                    else { AddFloatingText("Мало маны!", player.X + 14, player.Y - 10, Color.DodgerBlue); leftDown = false; }
                    return;
                }
                else if (meta.Tool == ToolKind.Bomb && useCooldown <= 0)
                {
                    useCooldown = meta.Cooldown; leftDown = false;
                    if (ConsumeItem(ItemId.Bomb, 1))
                    {
                        float dx = wmx - (player.X + 14), dy = wmy - (player.Y + 20), len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                        projectiles.Add(new Projectile { X = player.X + 14, Y = player.Y + 20, VX = dx / len * 380f, VY = dy / len * 380f - 120f, Damage = meta.Damage, Kind = 2, Life = 2.0f });
                    }
                    return;
                }
                else if (meta.Tool == ToolKind.Sword && useCooldown <= 0)
                {
                    useCooldown = meta.Cooldown; swingDuration = meta.Cooldown * 0.85f; swingTimer = swingDuration;
                    swingDir = (wmx >= player.X + 14) ? 1 : -1; facing = swingDir; swingHits.Clear(); return;
                }
                else if (meta.Tool == ToolKind.Hammer && inRange && InBounds(tx, ty))
                {
                    if (walls[tx, ty] != WallId.None && useCooldown <= 0)
                    {
                        useCooldown = 0.22f; WallId w = walls[tx, ty]; walls[tx, ty] = WallId.None;
                        SpawnBurst(tx * TILE + 16, ty * TILE + 16, Color.Gray, 6);
                        SpawnDrop(tx * TILE + 16, ty * TILE + 16, WallToItem(w), 1);
                    }
                    return;
                }
                else if ((meta.Tool == ToolKind.Pickaxe || meta.Tool == ToolKind.Axe) && inRange && InBounds(tx, ty) && world[tx, ty] != TileId.Air)
                {
                    TileId cur = world[tx, ty];
                    if ((cur == TileId.Obsidian || cur == TileId.Hellstone) && meta.Power < 55)
                    { AddFloatingText("Нужна кирка мощнее (55%+)!", tx * TILE + 16, ty * TILE - 8, Color.Orange); leftDown = false; return; }
                    if (cur == TileId.Chest && chests.TryGetValue(((long)tx << 20) | (uint)ty, out var cArr))
                        foreach (var cs in cArr) if (!cs.IsEmpty()) return;

                    if (tx != miningTx || ty != miningTy)
                    {
                        miningTx = tx; miningTy = ty; miningProgress = 0f;
                        float power = meta.Power;
                        if (meta.Tool == ToolKind.Axe && (cur == TileId.Wood || cur == TileId.Leaves || cur == TileId.Cactus || cur == TileId.Planks || cur == TileId.Platform)) power *= 2.5f;
                        miningRequired = Math.Max(0.08f, GetTileHardness(cur) / Math.Max(15f, power));
                    }
                    miningProgress += dt;
                    if (swingTimer <= 0) { swingDuration = 0.20f; swingTimer = 0.20f; swingDir = (wmx >= player.X + 14) ? 1 : -1; }
                    if (miningProgress >= miningRequired) { BreakTile(tx, ty, meta.Power); miningTx = -1; miningTy = -1; miningProgress = 0f; }
                    return;
                }
            }
            miningTx = -1; miningTy = -1; miningProgress = 0f;

            if (rightDown && meta != null && inRange && InBounds(tx, ty))
            {
                if (meta.PlaceTile != TileId.Air && world[tx, ty] == TileId.Air)
                {
                    if (IsSolid(meta.PlaceTile) && PlayerIntersectsTile(tx, ty)) return;
                    if (HasAdjacentSupport(tx, ty))
                    {
                        world[tx, ty] = meta.PlaceTile;
                        if (IsSolid(meta.PlaceTile)) { liqType[tx, ty] = 0; liqLvl[tx, ty] = 0; }
                        if (meta.PlaceTile == TileId.Chest)
                        {
                            long key = ((long)tx << 20) | (uint)ty;
                            var arr = new InvSlot[12]; for (int i = 0; i < 12; i++) arr[i] = new InvSlot(); chests[key] = arr;
                        }
                        ConsumeItem(slot.Id, 1);
                    }
                }
                else if (meta.PlaceWall != WallId.None && walls[tx, ty] == WallId.None)
                { walls[tx, ty] = meta.PlaceWall; ConsumeItem(slot.Id, 1); }
            }
        }

        void PerformSwordHitCheck()
        {
            var slot = invSlots[selectedSlot]; if (slot == null || slot.IsEmpty()) return;
            int dmg = items[slot.Id].Damage; if (dmg <= 0) return;
            float cx = player.X + 14 + swingDir * 24f, cy = player.Y + 26, r2 = 62f * 62f;
            foreach (var m in mobs) if (!m.Dead && !swingHits.Contains(m) && Dist2(cx, cy, m.X + 12, m.Y + 9) <= r2) { swingHits.Add(m); HitSlime(m, dmg, swingDir); }
            foreach (var z in zombies) if (!z.Dead && !swingHits.Contains(z) && Dist2(cx, cy, z.X + 14, z.Y + 26) <= r2) { swingHits.Add(z); HitZombie(z, dmg, swingDir); }
            foreach (var f in flyers) if (!f.Dead && !swingHits.Contains(f) && Dist2(cx, cy, f.X + 14, f.Y + 13) <= r2) { swingHits.Add(f); HitFlyer(f, dmg, swingDir); }
            if (boss != null && !swingHits.Contains(boss) && Dist2(cx, cy, boss.X + boss.W / 2f, boss.Y + boss.H / 2f) <= 92f * 92f) { swingHits.Add(boss); HitBoss(dmg); }
        }

        static float Dist2(float x1, float y1, float x2, float y2) => (x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2);
        bool PlayerIntersectsTile(int tx, int ty) => tx >= (int)(player.X / TILE) && tx <= (int)((player.X + Player.W - 1) / TILE) && ty >= (int)(player.Y / TILE) && ty <= (int)((player.Y + Player.H - 1) / TILE);

        bool HasAdjacentSupport(int tx, int ty)
        {
            if (walls[tx, ty] != WallId.None) return true;
            int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
            for (int i = 0; i < 4; i++) if (InBounds(tx + dx[i], ty + dy[i]) && world[tx + dx[i], ty + dy[i]] != TileId.Air) return true;
            return false;
        }

        void BreakTile(int tx, int ty, int power)
        {
            TileId t = world[tx, ty]; if (t == TileId.Air) return;
            if ((t == TileId.Obsidian || t == TileId.Hellstone) && power < 55) return;
            if (t == TileId.Wood || t == TileId.Cactus)
            {
                int cy = ty;
                while (InBounds(tx, cy) && world[tx, cy] == t)
                { world[tx, cy] = TileId.Air; SpawnDrop(tx * TILE + 16, cy * TILE + 16, TileToItem(t), 1); SpawnBurst(tx * TILE + 16, cy * TILE + 16, t == TileId.Wood ? Color.SaddleBrown : Color.Green, 5); cy--; }
                if (t == TileId.Wood)
                    for (int lx = tx - 3; lx <= tx + 3; lx++) for (int ly = cy - 4; ly <= cy + 2; ly++)
                        if (InBounds(lx, ly) && world[lx, ly] == TileId.Leaves) { world[lx, ly] = TileId.Air; if (rnd.Next(100) < 22) SpawnDrop(lx * TILE + 16, ly * TILE + 16, ItemId.Leaves, 1); }
                return;
            }
            world[tx, ty] = TileId.Air;
            if (t == TileId.Chest) chests.Remove(((long)tx << 20) | (uint)ty);
            SpawnBurst(tx * TILE + 16, ty * TILE + 16, items.ContainsKey(TileToItem(t)) ? items[TileToItem(t)].IconColor : Color.Gray, 8);
            SpawnDrop(tx * TILE + 16, ty * TILE + 16, TileToItem(t), 1);
        }

        float GetTileHardness(TileId t)
        {
            switch (t)
            {
                case TileId.Torch: case TileId.Leaves: case TileId.Platform: return 5f;
                case TileId.Dirt: case TileId.Sand: case TileId.Snow: case TileId.Grass: case TileId.Ash: return 14f;
                case TileId.Planks: case TileId.Wood: case TileId.Cactus: case TileId.Workbench: return 22f;
                case TileId.Ice: case TileId.Stone: case TileId.Brick: case TileId.Furnace: case TileId.Chest: case TileId.Crystal: return 32f;
                case TileId.CoalOre: return 38f;
                case TileId.IronOre: return 50f;
                case TileId.GoldOre: case TileId.HeartCrystal: return 68f;
                case TileId.Obsidian: return 85f;
                case TileId.Hellstone: return 95f;
                default: return 25f;
            }
        }

        static ItemId TileToItem(TileId t)
        {
            switch (t)
            {
                case TileId.Dirt: case TileId.Grass: return ItemId.Dirt;
                case TileId.Stone: return ItemId.Stone;
                case TileId.Wood: case TileId.Cactus: return ItemId.Wood;
                case TileId.Leaves: return ItemId.Leaves;
                case TileId.Sand: return ItemId.Sand;
                case TileId.Snow: return ItemId.Snow;
                case TileId.Ice: return ItemId.Ice;
                case TileId.CoalOre: return ItemId.Coal;
                case TileId.IronOre: return ItemId.IronOre;
                case TileId.GoldOre: return ItemId.GoldOre;
                case TileId.Ash: return ItemId.Ash;
                case TileId.Hellstone: return ItemId.Hellstone;
                case TileId.Obsidian: return ItemId.Obsidian;
                case TileId.Crystal: return ItemId.Crystal;
                case TileId.HeartCrystal: return ItemId.HeartCrystal;
                case TileId.Torch: return ItemId.Torch;
                case TileId.Planks: return ItemId.Planks;
                case TileId.Platform: return ItemId.Platform;
                case TileId.Workbench: return ItemId.Workbench;
                case TileId.Furnace: return ItemId.Furnace;
                case TileId.Chest: return ItemId.Chest;
                case TileId.Brick: return ItemId.Brick;
                default: return ItemId.None;
            }
        }

        static ItemId WallToItem(WallId w)
        {
            switch (w)
            {
                case WallId.DirtWall: case WallId.SandWall: return ItemId.DirtWall;
                case WallId.StoneWall: return ItemId.StoneWall;
                case WallId.WoodWall: return ItemId.WoodWall;
                case WallId.ObsidianWall: return ItemId.ObsidianWall;
                default: return ItemId.None;
            }
        }

        // ================= ОСВЕЩЕНИЕ И ТУМАН =================
        void ComputeViewportLighting(int sx0, int sy0, int sx1, int sy1, float dayLight)
        {
            int x0 = Math.Max(0, sx0 - 10), y0 = Math.Max(0, sy0 - 10);
            int x1 = Math.Min(WORLD_W - 1, sx1 + 10), y1 = Math.Min(WORLD_H - 1, sy1 + 10);
            float skyVal = 0.16f + dayLight * 0.84f;
            int ptx = Clamp((int)((player.X + 14) / TILE), 0, WORLD_W - 1), pty = Clamp((int)((player.Y + 26) / TILE), 0, WORLD_H - 1);
            bool holdingTorch = invSlots[selectedSlot]?.Id == ItemId.Torch || invSlots[selectedSlot]?.Id == ItemId.FireStaff || invSlots[selectedSlot]?.Id == ItemId.FierySword;

            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    TileId t = world[x, y];
                    float v = 0f;
                    if (t == TileId.Air && walls[x, y] == WallId.None && y <= surfaceY[x] + 2) v = skyVal;
                    else if (t == TileId.Torch || liqType[x, y] == 2) v = 1.0f;
                    else if (t == TileId.Furnace || t == TileId.Hellstone) v = 0.80f;
                    else if (t == TileId.HeartCrystal || t == TileId.Crystal) v = 0.72f;
                    else if (y >= WORLD_H - 28) v = 0.25f; // Жар Преисподней
                    lightMap[x, y] = v;
                }
            lightMap[ptx, pty] = Math.Max(lightMap[ptx, pty], holdingTorch ? 0.96f : 0.48f);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = y0 + 1; y < y1; y++) for (int x = x0 + 1; x < x1; x++)
                {
                    float dec = IsSolid(world[x, y]) ? 0.23f : 0.085f;
                    float nb = Math.Max(Math.Max(lightMap[x - 1, y], lightMap[x + 1, y]), Math.Max(lightMap[x, y - 1], lightMap[x, y + 1]));
                    if (nb - dec > lightMap[x, y]) lightMap[x, y] = nb - dec;
                }
                for (int y = y1 - 1; y > y0; y--) for (int x = x1 - 1; x > x0; x--)
                {
                    float dec = IsSolid(world[x, y]) ? 0.23f : 0.085f;
                    float nb = Math.Max(Math.Max(lightMap[x - 1, y], lightMap[x + 1, y]), Math.Max(lightMap[x, y - 1], lightMap[x, y + 1]));
                    if (nb - dec > lightMap[x, y]) lightMap[x, y] = nb - dec;
                }
            }
        }

        static Bitmap MakeLightGlow16(int kind)
        {
            var bmp = new Bitmap(LIGHT_TEX_SIZE, LIGHT_TEX_SIZE);
            Color col = kind == 0 ? Color.FromArgb(255, 190, 80) :
                        kind == 1 ? Color.FromArgb(255, 120, 40) :
                        kind == 2 ? Color.FromArgb(120, 220, 255) :
                                    Color.FromArgb(255, 240, 180);
            for (int y = 0; y < LIGHT_TEX_SIZE; y++)
                for (int x = 0; x < LIGHT_TEX_SIZE; x++)
                {
                    float dx = (x + 0.5f) / LIGHT_TEX_SIZE * 2f - 1f;
                    float dy = (y + 0.5f) / LIGHT_TEX_SIZE * 2f - 1f;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    float a = ClampF(1f - d, 0f, 1f);
                    a = a * a * 150f;
                    bmp.SetPixel(x, y, Color.FromArgb((int)a, col));
                }
            return bmp;
        }

        void DrawLightingGlows(Graphics g, int camXi, int camYi, int startX, int startY, int endX, int endY)
        {
            for (int y = startY; y <= endY; y++)
                for (int x = startX; x <= endX; x++)
                {
                    TileId t = world[x, y];
                    int kind = -1;
                    float radius = 0f;
                    if (t == TileId.Torch) { kind = 0; radius = 104f; }
                    else if (t == TileId.Furnace || t == TileId.Hellstone) { kind = 1; radius = 82f; }
                    else if (t == TileId.HeartCrystal || t == TileId.Crystal) { kind = 2; radius = 76f; }
                    else if (liqType[x, y] == 2 && Hash(x, y) > 0.92f) { kind = 1; radius = 58f; }
                    if (kind < 0) continue;
                    float wx = x * TILE + TILE / 2f - camXi;
                    float wy = y * TILE + TILE / 2f - camYi;
                    var old = g.InterpolationMode;
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(lightGlow16[kind], new Rectangle((int)(wx - radius / 2f), (int)(wy - radius / 2f), (int)radius, (int)radius));
                    g.InterpolationMode = old;
                }

            bool torchInHand = invSlots[selectedSlot]?.Id == ItemId.Torch || invSlots[selectedSlot]?.Id == ItemId.FireStaff || invSlots[selectedSlot]?.Id == ItemId.FierySword;
            float dayLight = GetLightLevel(GetTimeOfDay());
            if (!torchInHand && dayLight >= 0.75f) return;
            float playerRadius = torchInHand ? 112f : 54f;
            float px = player.X + Player.W / 2f - camXi;
            float py = player.Y + Player.H / 2f - camYi;
            var oldMode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(lightGlow16[3], new Rectangle((int)(px - playerRadius / 2f), (int)(py - playerRadius / 2f), (int)playerRadius, (int)playerRadius));
            g.InterpolationMode = oldMode;
        }

        void UpdateFogOfWar()
        {
            if (minimapBmp == null) return;
            int ptx = (int)((player.X + 14) / TILE), pty = (int)((player.Y + 26) / TILE);
            for (int dx = -16; dx <= 16; dx++) for (int dy = -12; dy <= 12; dy++)
            {
                if (dx * dx + dy * dy > 256) continue;
                int tx = ptx + dx, ty = pty + dy;
                if (!InBounds(tx, ty)) continue;
                if (!explored[tx, ty] || liqType[tx, ty] != 0) { explored[tx, ty] = true; SetMinimapPixel(tx, ty); }
            }
        }

        void UpdateParticles(float dt)
        {
            if (!UseParticles) { particles.Clear(); return; }
            particleTimer -= dt;
            if (particleTimer <= 0 && particles.Count < MaxParticles / 2)
            {
                particleTimer = 0.14f;
                float px = camX + (float)rnd.NextDouble() * ClientSize.Width;
                int tx = Clamp((int)(px / TILE), 0, WORLD_W - 1);
                particles.Add(new Particle { X = px, Y = (surfaceY[tx] - 2) * TILE, VX = (float)(rnd.NextDouble() * 30 - 15), VY = 22f, Life = 3.5f, Color = Color.FromArgb(140, 190, 220, 160), Size = 2 });
            }
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i]; if (p.Gravity) p.VY += 550f * dt;
                p.X += p.VX * dt; p.Y += p.VY * dt; p.Life -= dt;
                if (p.Life <= 0) { particles[i] = particles[particles.Count - 1]; particles.RemoveAt(particles.Count - 1); continue; }
                particles[i] = p;
            }
        }

        void UpdateFloats(float dt)
        {
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i]; f.Y += f.VY * dt; f.Life -= dt;
                if (f.Life <= 0) { floats[i] = floats[floats.Count - 1]; floats.RemoveAt(floats.Count - 1); continue; }
                floats[i] = f;
            }
        }

        void UpdateMenuHover()
        {
            Point mp = PointToClient(MousePosition);
            if (state == GameState.Menu) { hoverContinue = SaveExists() && btnContinue.Contains(mp); hoverPlay = btnPlay.Contains(mp); hoverSettings = btnSettings.Contains(mp); hoverQuit = btnQuit.Contains(mp); }
            else { hoverBack = btnBack.Contains(mp); hoverFps = btnFpsToggle.Contains(mp); hoverGraphicsMinus = btnGraphicsMinus.Contains(mp); hoverGraphicsPlus = btnGraphicsPlus.Contains(mp); hoverInvMainMenu = btnInvMainMenu.Contains(mp); }
        }

        // ================= ОТРИСОВКА =================
        protected override void OnPaint(PaintEventArgs e)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;

            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.None;

            if (state == GameState.Menu) { DrawMainMenu(g); return; }
            if (state == GameState.Settings) { DrawSettings(g); return; }

            float tod = GetTimeOfDay(), light = GetLightLevel(tod);

            if (UseSkyGradient)
            {
                if (Math.Abs(light - lastSkyLight) > 0.01f || skyBrush == null || lastSkyW != W || lastSkyH != H)
                {
                    skyBrush?.Dispose();
                    Color top = LerpColor(Color.FromArgb(10, 14, 34), Color.FromArgb(80, 150, 228), light);
                    Color bot = LerpColor(Color.FromArgb(24, 32, 58), Color.FromArgb(182, 220, 248), light);
                    skyBrush = new LinearGradientBrush(new Rectangle(0, 0, W, H), top, bot, 90f);
                    lastSkyLight = light; lastSkyW = W; lastSkyH = H;
                }
                g.FillRectangle(skyBrush, 0, 0, W, H);
            }
            else g.Clear(Color.FromArgb(115, 175, 230));

            if (UseStars && light < 0.5f)
                using (var sb = new SolidBrush(Color.FromArgb((int)((0.5f - light) * 2f * 220f), 255, 255, 255)))
                    for (int i = 0; i < StarCount; i++) g.FillRectangle(sb, Hash(i, 1) * W, Hash(i, 2) * H * 0.55f, 2, 2);

            if (UseSunCore && light > 0.3f)
            {
                float sx = (tod / 0.72f) * W, sy = H * 0.14f + Math.Abs(tod - 0.36f) * H * 0.55f;
                int a = (int)((light - 0.3f) / 0.7f * 255);
                if (UseSunMoonGlow) using (var gl = new SolidBrush(Color.FromArgb(a / 6, 255, 240, 170))) g.FillEllipse(gl, sx - 80, sy - 80, 160, 160);
                using (var cr = new SolidBrush(Color.FromArgb(a, 255, 248, 200))) g.FillEllipse(cr, sx - 32, sy - 32, 64, 64);
            }
            if (UseMoonCore && light < 0.7f)
            {
                float mt = (tod - 0.52f) / 0.48f; if (mt < 0) mt += 1f;
                using (var cr = new SolidBrush(Color.FromArgb((int)((0.7f - light) / 0.7f * 240), 230, 235, 255)))
                    g.FillEllipse(cr, mt * W - 28, H * 0.15f + Math.Abs(mt - 0.5f) * H * 0.45f - 28, 56, 56);
            }

            if (UseClouds)
                for (int i = 0; i < CloudCount; i++)
                {
                    float span = W + 500f;
                    float cx = ((i * 337f + (float)worldTimeSec * 11f - (UseParallaxClouds ? camX * 0.12f : 0)) % span + span) % span - 250f;
                    DrawCloud(g, cx, 42 + (i % 3) * 58, light, UseCloudDetails);
                }

            if (UseHills)
            {
                DrawHills(g, 0.25f, 56f, -36f, LerpColor(Color.FromArgb(28, 38, 62), Color.FromArgb(165, 195, 222), light));
                DrawHills(g, 0.40f, 40f, 0f, LerpColor(Color.FromArgb(20, 28, 48), Color.FromArgb(142, 175, 204), light));
            }

            int camXi = (int)Math.Floor(camX), camYi = (int)Math.Floor(camY);
            int startX = Math.Max(0, camXi / TILE - 1), startY = Math.Max(0, camYi / TILE - 1);
            int endX = Math.Min(WORLD_W - 1, (camXi + W) / TILE + 1), endY = Math.Min(WORLD_H - 1, (camYi + H) / TILE + 1);

            if (UseLighting) ComputeViewportLighting(startX, startY, endX, endY, light);

            // Тёмно-красный фон Преисподней
            int hellScreenY = (WORLD_H - 28) * TILE - camYi;
            if (hellScreenY < H)
                using (var hellBg = new SolidBrush(Color.FromArgb(38, 12, 10)))
                    g.FillRectangle(hellBg, 0, Math.Max(0, hellScreenY), W, H - Math.Max(0, hellScreenY));

            for (int y = startY; y <= endY; y++)
                for (int x = startX; x <= endX; x++)
                {
                    TileId b = world[x, y]; WallId w = walls[x, y]; byte lt = liqType[x, y];
                    if (b == TileId.Air && w == WallId.None && lt == 0) continue;

                    float l = UseLighting ? lightMap[x, y] : 1f;
                    int sx = x * TILE - camXi, sy = y * TILE - camYi;
                    if (l <= 0.02f) { g.FillRectangle(Brushes.Black, sx, sy, TILE, TILE); continue; }

                    if (w != WallId.None && !IsSolid(b)) g.DrawImageUnscaled(wallTex[w], sx, sy);
                    if (b != TileId.Air)
                    {
                        var variants = tileTex[b];
                        int v = UseTextureVariants ? (int)(Hash(x * 3 + 11, y * 5 + 7) * variants.Length) % variants.Length : 0;
                        g.DrawImageUnscaled(variants[v], sx, sy);
                    }
                    if (lt != 0 && !IsSolid(b))
                    {
                        bool fullAbove = InBounds(x, y - 1) && liqType[x, y - 1] == lt;
                        int lh = fullAbove ? TILE : Clamp(liqLvl[x, y] * TILE / 8, 4, TILE);
                        g.FillRectangle(lt == 1 ? brWater : brLava, sx, sy + (TILE - lh), TILE, lh);
                        if (!fullAbove && lt == 2) g.FillRectangle(brLavaRim, sx, sy + (TILE - lh), TILE, 3);
                    }
                    if (UseLighting && l < 0.98f)
                    {
                        int da = Clamp((int)((1f - l) * 235f), 0, 235);
                        if (da > 2) g.FillRectangle(shadeBrushes[da], sx, sy, TILE, TILE);
                    }
                }

            if (UseLighting) DrawLightingGlows(g, camXi, camYi, startX, startY, endX, endY);

            foreach (var d in drops)
                if (itemIcons.TryGetValue(d.Id, out var ico)) g.DrawImage(ico, (int)(d.X - camX), (int)(d.Y - camY + Math.Sin(d.Age * 5f) * 3f), 20, 20);

            foreach (var p in projectiles)
            {
                int px = (int)(p.X - camX), py = (int)(p.Y - camY);
                if (p.Kind == 0) g.DrawLine(penYellow2, px, py, px - p.VX * 0.025f, py - p.VY * 0.025f);
                else if (p.Kind == 2) { g.FillEllipse(Brushes.Black, px - 6, py - 6, 12, 12); g.FillEllipse(Brushes.Orange, px - 2, py - 8, 4, 4); }
                else g.FillEllipse(p.Kind == 1 ? Brushes.OrangeRed : Brushes.Magenta, px - 6, py - 6, 12, 12);
            }

            if (hookActive)
            {
                g.DrawLine(penChain, player.X + 14 - camX, player.Y + 20 - camY, hookX - camX, hookY - camY);
                g.FillEllipse(Brushes.Silver, hookX - camX - 5, hookY - camY - 5, 10, 10);
            }

            foreach (var m in mobs) DrawMob(g, m);
            foreach (var z in zombies) DrawZombie(g, z);
            foreach (var f in flyers) DrawFlyer(g, f);
            if (boss != null) DrawBoss(g, boss);
            DrawPlayer(g);
            DrawSwingArc(g);

            if (UseParticles)
                foreach (var p in particles)
                    using (var br = new SolidBrush(p.Color)) g.FillRectangle(br, p.X - camX, p.Y - camY, p.Size, p.Size);

            if (state == GameState.Playing)
            {
                Point mp = PointToClient(MousePosition);
                int tx = (int)((mp.X + camX) / TILE), ty = (int)((mp.Y + camY) / TILE);
                bool inRange = Dist2(tx + 0.5f, ty + 0.5f, (player.X + 14) / TILE, (player.Y + 26) / TILE) <= MAX_RANGE * MAX_RANGE;
                int cxr = tx * TILE - camXi, cyr = ty * TILE - camYi;
                g.DrawRectangle(inRange ? penYellow2 : penGray1, cxr, cyr, TILE, TILE);
                if (miningTx == tx && miningTy == ty && miningProgress > 0)
                {
                    float prog = Math.Min(1f, miningProgress / miningRequired);
                    g.FillRectangle(brBlack180, cxr, cyr - 7, TILE, 5);
                    g.FillRectangle(Brushes.Gold, cxr, cyr - 7, (int)(TILE * prog), 5);
                    for (int s = 0; s < (int)(prog * 4); s++) g.DrawLine(Pens.Black, cxr + 4 + s * 6, cyr + 4, cxr + 12 + s * 5, cyr + 26);
                }
            }

            if (damageFlash > 0) using (var fb = new SolidBrush(Color.FromArgb((int)(damageFlash * 100), 190, 20, 20))) g.FillRectangle(fb, 0, 0, W, H);
            DrawHUD(g, light);
            if (state == GameState.Inventory) DrawInventory(g);

            foreach (var f in floats)
            {
                int fx = (int)(f.WorldSpace ? f.X - camX : f.X), fy = (int)(f.WorldSpace ? f.Y - camY : f.Y);
                using (var b = new SolidBrush(Color.FromArgb(Clamp((int)(f.Life / f.MaxLife * 255), 0, 255), f.Color)))
                    g.DrawString(f.Text, fDmg, b, fx, fy, sfCenter);
            }
        }

        void DrawSwingArc(Graphics g)
        {
            if (swingTimer <= 0) return;
            var slot = invSlots[selectedSlot]; if (slot == null || slot.IsEmpty()) return;
            float t = 1f - swingTimer / Math.Max(0.01f, swingDuration);
            float ang = swingDir > 0 ? (-75f + t * 150f) : (255f - t * 150f);
            double rad = ang * Math.PI / 180.0;
            float px = player.X + 14 - camX, py = player.Y + 22 - camY;
            float len = items[slot.Id].Tool == ToolKind.Sword ? 46f : 32f;
            using (var p = new Pen(items[slot.Id].IconColor, 5)) g.DrawLine(p, px, py, px + (float)Math.Cos(rad) * len, py + (float)Math.Sin(rad) * len);
        }

        void DrawMob(Graphics g, Mob m)
        {
            int mx = (int)(m.X - camX), my = (int)(m.Y - camY);
            Color body = m.Variant == 0 ? Color.FromArgb(205, 70, 200, 90) : (m.Variant == 1 ? Color.FromArgb(205, 70, 140, 235) : Color.FromArgb(215, 220, 65, 65));
            using (var b = new SolidBrush(body)) g.FillRectangle(b, mx, my + 4, Mob.W, Mob.H - 4);
            using (var t = new SolidBrush(Color.FromArgb(140, 255, 255, 255))) g.FillRectangle(t, mx + 4, my + 1, Mob.W - 8, 5);
            g.FillRectangle(Brushes.Black, mx + (m.Facing > 0 ? 14 : 4), my + 7, 3, 3);
            if (m.HP < m.MaxHP) { g.FillRectangle(Brushes.Black, mx, my - 6, Mob.W, 3); g.FillRectangle(Brushes.Red, mx, my - 6, Mob.W * m.HP / m.MaxHP, 3); }
        }

        void DrawZombie(Graphics g, Zombie z)
        {
            int sx = (int)(z.X - camX), sy = (int)(z.Y - camY);
            if (z.Dead) { g.FillRectangle(z.IsSkeleton ? Brushes.LightGray : Brushes.DarkOliveGreen, sx, sy + Zombie.H - 12, Zombie.W, 12); return; }
            if (!z.IsSkeleton && zombieWalkFrames[z.Type] != null && zombieWalkFrames[z.Type][0] != null)
            {
                var bmp = zombieWalkFrames[z.Type][z.OnGround ? (((int)(z.WalkPhase * 0.6f) % 4) + 4) % 4 : 0];
                if (bmp != null) { g.DrawImage(bmp, z.Facing < 0 ? new Rectangle(sx + Zombie.W, sy, -Zombie.W, Zombie.H) : new Rectangle(sx, sy, Zombie.W, Zombie.H)); goto hp; }
            }
            Color col = z.IsSkeleton ? Color.Gainsboro : ZombieColor[z.Type];
            using (var b = new SolidBrush(col))
            {
                g.FillRectangle(b, sx + 5, sy + 14, 18, 22); g.FillRectangle(b, sx + 6, sy + 2, 16, 12);
                g.FillRectangle(b, sx + (z.Facing > 0 ? 18 : -2), sy + 16, 12, 5);
            }
            g.FillRectangle(z.IsSkeleton ? Brushes.Gray : Brushes.DarkSlateGray, sx + 6, sy + 36, 6, 16);
            g.FillRectangle(z.IsSkeleton ? Brushes.Gray : Brushes.DarkSlateGray, sx + 16, sy + 36, 6, 16);
            g.FillRectangle(z.IsSkeleton ? Brushes.Black : Brushes.Red, sx + (z.Facing > 0 ? 16 : 8), sy + 6, 4, 3);
        hp:
            if (z.HP < z.MaxHP) { g.FillRectangle(Brushes.Black, sx, sy - 7, Zombie.W, 3); g.FillRectangle(Brushes.Red, sx, sy - 7, Zombie.W * z.HP / z.MaxHP, 3); }
        }

        void DrawFlyer(Graphics g, FlyingEnemy f)
        {
            int sx = (int)(f.X - camX), sy = (int)(f.Y - camY);
            if (f.IsImp)
            {
                g.FillEllipse(Brushes.OrangeRed, sx, sy + 2, 26, 22);
                g.FillPolygon(Brushes.DarkRed, new[] { new Point(sx + 4, sy + 6), new Point(sx + 9, sy - 4), new Point(sx + 12, sy + 4) });
                g.FillPolygon(Brushes.DarkRed, new[] { new Point(sx + 14, sy + 4), new Point(sx + 18, sy - 4), new Point(sx + 22, sy + 6) });
                g.FillRectangle(Brushes.Yellow, sx + 8, sy + 9, 4, 4); g.FillRectangle(Brushes.Yellow, sx + 16, sy + 9, 4, 4);
            }
            else
            {
                g.FillEllipse(Brushes.WhiteSmoke, sx, sy, 26, 22);
                g.FillEllipse(Brushes.Crimson, sx + (f.VX >= 0 ? 12 : 4), sy + 5, 10, 10);
                g.FillEllipse(Brushes.Black, sx + (f.VX >= 0 ? 15 : 7), sy + 8, 4, 4);
            }
            if (f.HP < f.MaxHP) { g.FillRectangle(Brushes.Black, sx, sy - 6, 26, 3); g.FillRectangle(Brushes.Red, sx, sy - 6, 26 * f.HP / f.MaxHP, 3); }
        }

        void DrawBoss(Graphics g, BossEntity b)
        {
            int sx = (int)(b.X - camX), sy = (int)(b.Y - camY);
            if (b.IsKingSlime)
            {
                using (var sb = new SolidBrush(Color.FromArgb(205, 45, 145, 245))) g.FillRectangle(sb, sx, sy + 14, b.W, b.H - 14);
                g.FillPolygon(Brushes.Gold, new[] { new Point(sx + 22, sy + 16), new Point(sx + 22, sy), new Point(sx + 34, sy + 10), new Point(sx + 42, sy), new Point(sx + 50, sy + 10), new Point(sx + 62, sy), new Point(sx + 62, sy + 16) });
                g.FillRectangle(Brushes.Black, sx + 26, sy + 28, 7, 7); g.FillRectangle(Brushes.Black, sx + 50, sy + 28, 7, 7);
            }
            else
            {
                g.FillEllipse(b.Phase == 2 ? Brushes.DarkRed : Brushes.GhostWhite, sx, sy, b.W, b.H);
                g.DrawEllipse(Pens.Red, sx, sy, b.W, b.H);
                g.FillEllipse(Brushes.Crimson, sx + 22, sy + 22, 28, 28);
                g.FillEllipse(Brushes.Black, sx + 30, sy + 30, 12, 12);
            }
        }

        void DrawPlayer(Graphics g)
        {
            int px = (int)Math.Round(player.X - camX), py = (int)Math.Round(player.Y - camY);
            int alpha = (invulnTimer > 0 && ((int)(invulnTimer * 20) % 2 == 0)) ? 120 : 255;
            int swing = (player.OnGround && Math.Abs(player.VX) > 1) ? (int)(Math.Sin(walkTime * 16f) * 4f) : 0;

            Color legCol = !armorSlots[2].IsEmpty() ? items[armorSlots[2].Id].IconColor : Color.FromArgb(55, 55, 82);
            Color bodyCol = !armorSlots[1].IsEmpty() ? items[armorSlots[1].Id].IconColor : Color.FromArgb(55, 125, 200);
            Color headCol = !armorSlots[0].IsEmpty() ? items[armorSlots[0].Id].IconColor : Color.FromArgb(95, 62, 34);

            using (var leg = new SolidBrush(Color.FromArgb(alpha, legCol)))
            {
                g.FillRectangle(leg, px + 5, py + 32, 7, 20 - Math.Max(0, swing));
                g.FillRectangle(leg, px + 16, py + 32, 7, 20 - Math.Max(0, -swing));
            }
            using (var shirt = new SolidBrush(Color.FromArgb(alpha, bodyCol)))
            {
                g.FillRectangle(shirt, px + 5, py + 15, 18, 17);
                g.FillRectangle(shirt, px, py + 16 + Math.Max(0, swing), 5, 14);
                g.FillRectangle(shirt, px + 23, py + 16 + Math.Max(0, -swing), 5, 14);
            }
            using (var skin = new SolidBrush(Color.FromArgb(alpha, 243, 205, 160))) g.FillRectangle(skin, px + 6, py + 1, 16, 14);
            using (var hair = new SolidBrush(Color.FromArgb(alpha, headCol)))
                g.FillRectangle(hair, px + 5, py, 18, !armorSlots[0].IsEmpty() ? 9 : 5);

            int ex = facing > 0 ? px + 13 : px + 8;
            g.FillRectangle(Brushes.Black, ex, py + 7, 3, 3);
            g.FillRectangle(Brushes.Black, ex + 5, py + 7, 3, 3);
        }

        void DrawHUD(Graphics g, float light)
        {
            int W = ClientSize.Width, H = ClientSize.Height;

            // HP + Мана
            g.FillRectangle(brHpBg, 14, 28, 224, 20);
            g.FillRectangle(brHpFill, 16, 30, (int)(220 * (float)playerHP / maxHP), 16);
            g.DrawRectangle(penWhite1, 14, 28, 224, 20);
            g.DrawString($"HP: {playerHP}/{maxHP}   Защита: {GetTotalDefense()}", fSmall, brWhite, 22, 31);

            g.FillRectangle(brHpBg, 14, 52, 224, 16);
            g.FillRectangle(brManaFill, 16, 54, (int)(220 * playerMana / maxMana), 12);
            g.DrawRectangle(penWhite1, 14, 52, 224, 16);
            g.DrawString($"MP: {(int)playerMana}/{maxMana}", fSmall, brWhite, 22, 53);

            string status = (light > 0.5f ? "День" : (light > 0.2f ? "Сумерки" : "Ночь"));
            if (potionCooldown > 0) status += $" | Зелье: {Math.Ceiling(potionCooldown)}с";
            if (lavaImmunityTimer > 0) status += $" | Анти-лава: {Math.Ceiling(lavaImmunityTimer)}с";
            g.DrawString(status, fHud, brWhite, 16, 72);

            if (oxygen < 99f)
            {
                int oxW = 140, oxX = (W - oxW) / 2, oxY = H - 96;
                g.FillRectangle(brHpBg, oxX, oxY, oxW, 12);
                g.FillRectangle(Brushes.DeepSkyBlue, oxX + 2, oxY + 2, (int)((oxW - 4) * oxygen / 100f), 8);
            }

            string hint = "A/D — идти | Space — прыг/плыть | E — крюк | H — зелье | M — карта | F5 — сохранить | Tab/Esc — инвентарь";
            g.DrawString(hint, fHud, Brushes.Black, 11, 9);
            g.DrawString(hint, fHud, brWhite, 10, 8);
            if (settingShowFps) g.DrawString($"FPS: {fpsDisplay} | {GraphicsNames[Q]}", fHudBold, brWhite, W - 210, 8);

            if (minimapBmp != null && state == GameState.Playing)
            {
                if (showFullMap)
                {
                    int mw = Math.Min(W - 80, WORLD_W * 2), mh = Math.Min(H - 120, WORLD_H * 2), mx = (W - mw) / 2, my = (H - mh) / 2;
                    g.FillRectangle(brBlack180, mx - 4, my - 4, mw + 8, mh + 8);
                    g.DrawImage(minimapBmp, mx, my, mw, mh);
                    g.DrawRectangle(penYellow2, mx, my, mw, mh);
                    g.FillEllipse(Brushes.Yellow, mx + (player.X / (WORLD_W * TILE)) * mw - 4, my + (player.Y / (WORLD_H * TILE)) * mh - 4, 8, 8);
                }
                else
                {
                    int mw = 190, mh = 86, mx = W - mw - 14, my = 32;
                    g.FillRectangle(brBlack180, mx - 2, my - 2, mw + 4, mh + 4);
                    g.DrawImage(minimapBmp, mx, my, mw, mh);
                    g.DrawRectangle(penGray1, mx - 2, my - 2, mw + 4, mh + 4);
                    g.FillRectangle(Brushes.Yellow, mx + (player.X / (WORLD_W * TILE)) * mw - 2, my + (player.Y / (WORLD_H * TILE)) * mh - 2, 4, 4);
                }
            }

            if (boss != null)
            {
                int bw = 420, bh = 22, bx = (W - bw) / 2, by = H - 116;
                g.FillRectangle(brHpBg, bx - 2, by - 2, bw + 4, bh + 4);
                g.FillRectangle(boss.IsKingSlime ? Brushes.DodgerBlue : Brushes.MediumPurple, bx, by, (int)(bw * (float)boss.HP / boss.MaxHP), bh);
                g.DrawRectangle(penWhite1, bx - 2, by - 2, bw + 4, bh + 4);
                g.DrawString($"{(boss.IsKingSlime ? "Король Слизней" : "Глаз Ночи")}: {boss.HP}/{boss.MaxHP}", fHudBold, brWhite, W / 2f, by + 2, sfCenter);
            }

            for (int i = 0; i < 10; i++) DrawSlot(g, hotRects[i], invSlots[i], i == selectedSlot, ((i + 1) % 10).ToString());
            var cur = invSlots[selectedSlot];
            if (cur != null && !cur.IsEmpty()) g.DrawString(items[cur.Id].Name, fHudBold, brWhite, hotRects[0].X, hotRects[0].Y - 22);
        }

        // ================= ИНВЕНТАРЬ + БРОНЯ + ТУЛТИПЫ =================
        void DrawInventory(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            g.FillRectangle(brDim, 0, 0, W, H);

            for (int i = 0; i < 40; i++) DrawSlot(g, invRects[i], invSlots[i], i == selectedSlot, i < 10 ? ((i + 1) % 10).ToString() : "");

            string[] armNames = { "Шл", "Бр", "Нг" };
            for (int i = 0; i < 3; i++) DrawSlot(g, armorRects[i], armorSlots[i], false, armNames[i]);
            g.DrawString($"Защ: {GetTotalDefense()}", fSmall, Brushes.Gold, armorRects[0].X, armorRects[2].Bottom + 6);

            if (openChestKey != -1 && chests.TryGetValue(openChestKey, out var cSlots))
            {
                g.DrawString("СУНДУК", fHudBold, Brushes.Gold, 24, 250);
                for (int i = 0; i < 12; i++) DrawSlot(g, chestRects[i], cSlots[i], false, "");
            }
            else
            {
                g.DrawString("Наведи на предмет — характеристики | ПКМ по броне — надеть | Колесо — прокрутка крафта", fHud, Brushes.LightGray, 24, 255);
            }

            if (recipeRects.Length > 0)
            {
                int rx = recipeRects[0].X;
                g.DrawString($"КРАФТ (доступно: {visibleRecipes.Count})", fHudBold, Brushes.Gold, rx, 26);
                for (int i = 0; i < recipeRects.Length; i++)
                {
                    int idx = i + recipeScroll;
                    if (idx >= visibleRecipes.Count) break;
                    var (rec, can) = visibleRecipes[idx];
                    Rectangle r = recipeRects[i];
                    g.FillRectangle(can ? brSlotSel : brSlotBg, r);
                    g.DrawRectangle(can ? penYellow2 : penGray1, r);
                    if (itemIcons.TryGetValue(rec.Result, out var ico)) g.DrawImage(ico, r.X + 7, r.Y + 6, 28, 28);
                    string needs = "";
                    foreach (var n in rec.Needs) { if (needs != "") needs += ", "; needs += $"{items[n.Item1].Name} {CountItem(n.Item1)}/{n.Item2}"; }
                    g.DrawString($"{items[rec.Result].Name} ×{rec.ResultCount}", fHudBold, can ? brWhite : Brushes.Gray, r.X + 42, r.Y + 3);
                    g.DrawString(needs, fSmall, can ? Brushes.LightGreen : Brushes.IndianRed, r.X + 42, r.Y + 21);
                }
            }

            DrawModernButton(g, btnInvSettings, "⚙ Настройки", hoverInvSettings, Color.FromArgb(60, 110, 180), Color.FromArgb(40, 85, 145));
            DrawModernButton(g, btnInvSave, "💾 Сохранить", hoverInvSave, Color.FromArgb(50, 150, 90), Color.FromArgb(35, 120, 70));
            DrawModernButton(g, btnInvMainMenu, "В меню", hoverInvMainMenu, Color.FromArgb(140, 90, 55), Color.FromArgb(110, 70, 40));

            Point mp = PointToClient(MousePosition);
            if (heldSlot != null && !heldSlot.IsEmpty())
            {
                if (itemIcons.TryGetValue(heldSlot.Id, out var ico)) g.DrawImage(ico, mp.X + 6, mp.Y + 6, 32, 32);
                if (heldSlot.Count > 1) g.DrawString(heldSlot.Count.ToString(), fSmall, brWhite, mp.X + 6, mp.Y + 34);
            }
            else
            {
                ItemId hoveredId = FindHoveredItem(mp);
                if (hoveredId != ItemId.None) DrawItemTooltip(g, hoveredId, mp);
            }
        }

        ItemId FindHoveredItem(Point mp)
        {
            for (int i = 0; i < 40; i++) if (invRects[i].Contains(mp) && !invSlots[i].IsEmpty()) return invSlots[i].Id;
            for (int i = 0; i < 3; i++) if (armorRects[i].Contains(mp) && !armorSlots[i].IsEmpty()) return armorSlots[i].Id;
            if (openChestKey != -1 && chests.TryGetValue(openChestKey, out var cs))
                for (int i = 0; i < 12; i++) if (chestRects[i].Contains(mp) && !cs[i].IsEmpty()) return cs[i].Id;
            for (int i = 0; i < recipeRects.Length; i++)
            {
                int idx = i + recipeScroll;
                if (idx < visibleRecipes.Count && recipeRects[i].Contains(mp)) return visibleRecipes[idx].rec.Result;
            }
            return ItemId.None;
        }

        void DrawItemTooltip(Graphics g, ItemId id, Point mp)
        {
            var m = items[id];
            var lines = new List<(string text, Color col)>();
            Color rareCol = m.Rarity == 0 ? Color.White : m.Rarity == 1 ? Color.DeepSkyBlue : m.Rarity == 2 ? Color.LightGreen : m.Rarity == 3 ? Color.Orange : Color.MediumPurple;
            lines.Add((m.Name, rareCol));

            if (m.Damage > 0) lines.Add(($"Урон: {m.Damage} ({(m.Tool == ToolKind.Bow || m.Tool == ToolKind.Magic ? "дальний" : "ближний")})", Color.LightCoral));
            if (m.Damage > 0 && m.Crit > 0) lines.Add(($"Шанс крита: {m.Crit}%", Color.Khaki));
            if (m.ManaCost > 0) lines.Add(($"Расход маны: {m.ManaCost}", Color.CornflowerBlue));
            if (m.Power > 0)
            {
                string kind = m.Tool == ToolKind.Pickaxe ? "кирки" : (m.Tool == ToolKind.Axe ? "топора" : "молота");
                lines.Add(($"Мощность {kind}: {m.Power}%", Color.LightSkyBlue));
            }
            if (m.Defense > 0) lines.Add(($"Защита: +{m.Defense}", Color.LightGreen));
            if (m.PlaceTile != TileId.Air || m.PlaceWall != WallId.None) lines.Add(("Можно разместить (ПКМ)", Color.Silver));
            if (!string.IsNullOrEmpty(m.Desc)) lines.Add((m.Desc, Color.LightGray));

            float maxW = 0;
            foreach (var l in lines) maxW = Math.Max(maxW, g.MeasureString(l.text, fHud).Width);
            int bw = (int)Math.Ceiling(maxW) + 20, bh = lines.Count * 19 + 14;
            int bx = Math.Min(mp.X + 16, ClientSize.Width - bw - 8);
            int by = Math.Min(mp.Y + 16, ClientSize.Height - bh - 8);

            g.FillRectangle(brBlack180, bx + 3, by + 3, bw, bh);
            g.FillRectangle(brTooltipBg, bx, by, bw, bh);
            using (var border = new Pen(rareCol, 1)) g.DrawRectangle(border, bx, by, bw, bh);

            for (int i = 0; i < lines.Count; i++)
                using (var br = new SolidBrush(lines[i].col))
                    g.DrawString(lines[i].text, i == 0 ? fHudBold : fHud, br, bx + 10, by + 7 + i * 19);
        }

        void DrawSlot(Graphics g, Rectangle r, InvSlot sl, bool sel, string badge)
        {
            g.FillRectangle(sel ? brSlotSel : brSlotBg, r);
            g.DrawRectangle(sel ? penYellow3 : penGray1, r);
            if (sl != null && !sl.IsEmpty() && itemIcons.TryGetValue(sl.Id, out var ico))
            {
                g.DrawImage(ico, r.X + 9, r.Y + 9, r.Width - 18, r.Height - 18);
                if (sl.Count > 1) g.DrawString(sl.Count.ToString(), fSmall, brWhite, r.X + 4, r.Y + r.Height - 15);
            }
            if (!string.IsNullOrEmpty(badge)) g.DrawString(badge, fSmall, Brushes.Silver, r.X + 3, r.Y + 2);
        }

        // ================= МЕНЮ И ФОН =================
        void DrawMainMenu(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            titlePulse += 0.04f;
            using (var sky = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(12, 18, 42), Color.FromArgb(72, 124, 186), 90f))
                g.FillRectangle(sky, 0, 0, W, H);
            for (int i = 0; i < 6; i++) DrawCloud(g, ((i * 290f + menuTime * 18f) % (W + 600)) - 300f, 65 + (i % 3) * 55, 0.9f, true);
            DrawHillsMenu(g, W, H, 0.3f, 95f, H * 0.58f, Color.FromArgb(45, 72, 112));
            DrawHillsMenu(g, W, H, 0.6f, 70f, H * 0.70f, Color.FromArgb(38, 82, 108));
            g.FillRectangle(Brushes.SaddleBrown, 0, H - 110, W, 110);
            g.FillRectangle(Brushes.ForestGreen, 0, H - 110, W, 14);

            g.DrawString("TERRAFORGE", fTitle, Brushes.Black, W / 2f + 5, 48, sfCenter);
            g.DrawString("TERRAFORGE", fTitle, Brushes.Gold, W / 2f, 44, sfCenter);
            g.DrawString("v4.1 Hell & Water • 16×16 Light • Лава • Броня • Магия • 2 Босса", fHudBold, brWhite, W / 2f, 145, sfCenter);

            if (SaveExists()) DrawModernButton(g, btnContinue, "▶  ПРОДОЛЖИТЬ", hoverContinue, Color.FromArgb(65, 145, 210), Color.FromArgb(45, 115, 175));
            DrawModernButton(g, btnPlay, "🌍  НОВЫЙ МИР", hoverPlay, Color.FromArgb(50, 180, 90), Color.FromArgb(30, 140, 70));
            DrawModernButton(g, btnSettings, "⚙  НАСТРОЙКИ", hoverSettings, Color.FromArgb(60, 110, 190), Color.FromArgb(40, 85, 150));
            DrawModernButton(g, btnQuit, "✖  ВЫХОД", hoverQuit, Color.FromArgb(180, 55, 55), Color.FromArgb(140, 40, 40));
        }

        void DrawSettings(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(15, 20, 40), Color.FromArgb(40, 70, 120), 90f))
                g.FillRectangle(bg, 0, 0, W, H);
            g.DrawString("НАСТРОЙКИ", fBtn, brWhite, W / 2f, 140, sfCenter);
            DrawModernButton(g, btnFpsToggle, "FPS: " + (settingShowFps ? "ВКЛ" : "ВЫКЛ"), hoverFps, Color.FromArgb(60, 100, 170), Color.FromArgb(40, 80, 140));
            DrawModernButton(g, btnGraphicsBox, "Графика: " + GraphicsNames[Q], false, Color.FromArgb(50, 75, 120), Color.FromArgb(50, 75, 120));
            DrawModernButton(g, btnGraphicsMinus, "−", hoverGraphicsMinus, Color.FromArgb(160, 70, 70), Color.FromArgb(120, 50, 50));
            DrawModernButton(g, btnGraphicsPlus, "+", hoverGraphicsPlus, Color.FromArgb(70, 150, 80), Color.FromArgb(50, 120, 60));
            DrawModernButton(g, btnBack, "←  НАЗАД", hoverBack, Color.FromArgb(140, 90, 60), Color.FromArgb(110, 70, 45));
            if (settingsReturnState == GameState.Inventory) DrawModernButton(g, btnInvMainMenu, "В МЕНЮ", hoverInvMainMenu, Color.FromArgb(140, 90, 60), Color.FromArgb(110, 70, 45));
        }

        void DrawModernButton(Graphics g, Rectangle r, string text, bool hover, Color normal, Color pressed)
        {
            g.FillRectangle(brBlack140, r.X + 4, r.Y + 5, r.Width, r.Height);
            using (var br = new SolidBrush(hover ? pressed : normal)) g.FillRectangle(br, r);
            g.DrawRectangle(hover ? penYellow2 : penWhite1, r);
            g.DrawString(text, fBtn, brWhite, r, sfCenterMid);
        }

        void DrawCloud(Graphics g, float x, float y, float light, bool detailed)
        {
            using (var br = new SolidBrush(Color.FromArgb((int)(90 + 135 * light), 255, 255, 255)))
            {
                if (detailed) { g.FillEllipse(br, x, y, 95, 28); g.FillEllipse(br, x + 26, y - 14, 82, 34); g.FillEllipse(br, x + 60, y - 2, 100, 28); }
                else g.FillRectangle(br, x, y, 120, 28);
            }
        }

        void DrawHills(Graphics g, float parallax, float amp, float baseOff, Color col)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            float baseY = (1680f - camY) * parallax + H * 0.58f + baseOff;
            int idx = 0; hillPtsBuffer[idx++] = new PointF(-16, H + 30);
            int step = Math.Max(16, W / 90);
            for (int sx = -16; sx <= W + step && idx < hillPtsBuffer.Length - 2; sx += step)
            {
                float wx = (sx + camX) * parallax;
                hillPtsBuffer[idx++] = new PointF(sx, baseY - (float)(Math.Sin(wx * 0.0045f) * amp + Math.Sin(wx * 0.0113f + 1.7f) * amp * 0.55f));
            }
            hillPtsBuffer[idx++] = new PointF(W + 32, H + 30);
            var pts = new PointF[idx]; Array.Copy(hillPtsBuffer, pts, idx);
            using (var br = new SolidBrush(col)) g.FillPolygon(br, pts);
        }

        void DrawHillsMenu(Graphics g, int W, int H, float par, float amp, float baseY, Color col)
        {
            var pts = new List<PointF> { new PointF(-10, H + 10) };
            for (int x = -10; x <= W + 20; x += 20)
            {
                float wx = x + menuTime * 12f * par;
                pts.Add(new PointF(x, baseY - (float)(Math.Sin(wx * 0.006f) * amp + Math.Sin(wx * 0.014f) * amp * 0.4f)));
            }
            pts.Add(new PointF(W + 20, H + 10));
            using (var br = new SolidBrush(col)) g.FillPolygon(br, pts.ToArray());
        }

        static Color LerpColor(Color a, Color b, float t)
        {
            t = ClampF(t, 0, 1);
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static float Hash(int x, int y)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / (float)0xffffff; }
        }
        static float Fbm1D(float x) { int xi = (int)Math.Floor(x); float fx = x - xi; fx = fx * fx * (3 - 2 * fx); return Hash(xi, 0) + (Hash(xi + 1, 0) - Hash(xi, 0)) * fx; }
        static float ValueNoise(float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return (Hash(ix, iy) + (Hash(ix + 1, iy) - Hash(ix, iy)) * fx) * (1 - fy) + (Hash(ix, iy + 1) + (Hash(ix + 1, iy + 1) - Hash(ix, iy + 1)) * fx) * fy;
        }
        static float Fbm2D(float x, float y)
        {
            float sum = 0, amp = 1, freq = 1, norm = 0;
            for (int i = 0; i < 3; i++) { sum += ValueNoise(x * freq, y * freq) * amp; norm += amp; amp *= 0.5f; freq *= 2; }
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