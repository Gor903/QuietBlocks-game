using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using QuietBlocks.Core;
using QuietBlocks.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace QuietBlocks.Tests
{
    // Кадры для витрин, не проверка кода: снимает store-shots.yml, позиции выставляются здесь
    [Category("StoreShots")]
    public class StoreShots
    {
        // Кадры на раскладку сцены перед съёмкой
        const int Settle = 10;

        // Рекорд держится выше любого счёта на кадрах, иначе HUD подтянет его к счёту
        const int ShownBest = 6480;

        sealed class Store
        {
            public string Name;
            public int Width;
            public int Height;
            public int InsetTop;
            public int InsetBottom;
        }

        static readonly Store[] Stores =
        {
            new Store { Name = "google-play", Width = 1080, Height = 1920 },
            // Вырез и полоса жестов iPhone 6.3", без них стрелка на кадре выше, чем на телефоне
            new Store { Name = "app-store", Width = 1206, Height = 2622, InsetTop = 186, InsetBottom = 102 },
            // iPad 13": строка состояния скрыта, снизу только полоса жестов
            new Store { Name = "app-store-ipad", Width = 2064, Height = 2752, InsetTop = 48, InsetBottom = 40 },
        };

        // Поле читается сверху вниз: точка это пусто, цифра это индекс цвета из PieceColor
        sealed class Shot
        {
            public string Name;
            public ScreenId Screen;
            public int Score;
            public int Combo;
            public string[] Board;
            public string[] Tray;
        }

        static readonly Shot[] Plan =
        {
            new Shot
            {
                Name = "1-start",
                Screen = ScreenId.Start,
                Score = 0,
                // Заставка полупрозрачная, поэтому под ней чистое поле, как в начале партии
                Board = new[]
                {
                    "........",
                    "........",
                    "........",
                    "........",
                    "........",
                    "........",
                    "........",
                    "........",
                },
                Tray = new[] { "sq2", "h3", "tee-up" },
            },
            new Shot
            {
                Name = "2-play",
                Screen = ScreenId.Play,
                Score = 1480,
                Board = new[]
                {
                    "........",
                    "........",
                    "..22....",
                    "..22.1..",
                    ".44..1..",
                    ".4...1..",
                    "33366.7.",
                    "333.6677",
                },
                Tray = new[] { "ell-0", "v4", "corner-tr" },
            },
            new Shot
            {
                Name = "3-almost",
                Screen = ScreenId.Play,
                Score = 2630,
                Combo = 2,
                Board = new[]
                {
                    "........",
                    "........",
                    "........",
                    "....11..",
                    "..5.11..",
                    "..55.2..",
                    "7.55.22.",
                    "7733344.",
                },
                Tray = new[] { "single", "rect32", "s-h" },
            },
            new Shot
            {
                Name = "4-combo",
                Screen = ScreenId.Play,
                Score = 5120,
                Combo = 4,
                Board = new[]
                {
                    "..1..2..",
                    "..1..2..",
                    "..1.....",
                    "4411.33.",
                    "44.1.33.",
                    ".5566677",
                    ".55.6.77",
                    "00.6677.",
                },
                Tray = new[] { "v2", "sq3", "z-v" },
            },
            new Shot
            {
                Name = "5-over",
                Screen = ScreenId.Over,
                Score = 3870,
                Board = new[]
                {
                    "1.22.334",
                    "1.22.334",
                    "11..5544",
                    "66.7.55.",
                    "66.7..00",
                    ".7733.00",
                    "4.7733.1",
                    "44..22.1",
                },
                Tray = new[] { "sq3", "h5", "ell-2" },
            },
        };

        string savedBest;
        string savedGame;
        string savedSound;
        bool savedRu;
        GameObject root;
        Camera camera;
        RenderTexture target;

        [SetUp]
        public void SetUp()
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "нужна видеокарта, без -nographics");
            Assume.That(Environment.GetEnvironmentVariable("QUIETBLOCKS_ARTIFACTS"), Is.Not.Null.And.Not.Empty, "папка для кадров не задана");

            savedBest = PlayerPrefs.GetString(SaveStore.KeyBest, "0");
            savedGame = PlayerPrefs.GetString(SaveStore.KeyGame, "");
            savedSound = PlayerPrefs.GetString(SaveStore.KeySound, "1");
            savedRu = Strings.TestRussian;
            PlayerPrefs.SetString(SaveStore.KeyBest, ShownBest.ToString());
            // Сохранённая партия сменила бы «Играть» на «Продолжить» на заставке
            PlayerPrefs.SetString(SaveStore.KeyGame, "");
            PlayerPrefs.SetString(SaveStore.KeySound, "1");
        }

        [TearDown]
        public void TearDown()
        {
            if (savedBest == null) return;
            Drop();
            Strings.TestRussian = savedRu;
            PlayerPrefs.SetString(SaveStore.KeyBest, savedBest);
            PlayerPrefs.SetString(SaveStore.KeyGame, savedGame);
            PlayerPrefs.SetString(SaveStore.KeySound, savedSound);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator Capture()
        {
            foreach (var store in Stores)
            {
                foreach (bool ru in new[] { true, false })
                {
                    // Заголовки и кнопки берут язык в конструкторе, поэтому сцена пересобирается
                    var game = Open(store, ru);
                    foreach (var shot in Plan)
                    {
                        Apply(game, shot);
                        for (int i = 0; i < Settle; i++) yield return null;
                        Save(store, ru, shot);
                    }
                    Drop();
                    yield return null;
                }
            }
        }

        GameRoot Open(Store store, bool ru)
        {
            Strings.TestRussian = ru;
            target = new RenderTexture(store.Width, store.Height, 24, RenderTextureFormat.ARGB32);
            root = new GameObject("QuietBlocks", typeof(GameRoot));

            camera = new GameObject("ShotCamera", typeof(Camera)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.Bg;
            camera.orthographic = true;
            camera.targetTexture = target;

            // Overlay в текстуру не рисуется, поэтому канвас на время съёмки отдан камере
            var canvas = root.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;

            var game = root.GetComponent<GameRoot>();
            var safe = new Rect(0f, store.InsetBottom, store.Width, store.Height - store.InsetTop - store.InsetBottom);
            game.TestResize(safe, store.Width, store.Height);
            return game;
        }

        void Drop()
        {
            if (root != null) Object.DestroyImmediate(root);
            if (camera != null) Object.DestroyImmediate(camera.gameObject);
            if (target != null) Object.DestroyImmediate(target);
        }

        static void Apply(GameRoot game, Shot shot)
        {
            game.TestState = new GameState
            {
                Board = ParseBoard(shot.Board),
                Tray = ParseTray(shot.Tray),
                Score = shot.Score,
                Combo = shot.Combo,
                Over = shot.Screen == ScreenId.Over,
            };
            game.TestScreen = shot.Screen;
        }

        void Save(Store store, bool ru, Shot shot)
        {
            Canvas.ForceUpdateCanvases();
            camera.Render();

            // RGB24: App Store не принимает кадры с прозрачностью
            var image = new Texture2D(store.Width, store.Height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0f, 0f, store.Width, store.Height), 0, 0);
            RenderTexture.active = active;

            string dir = Path.Combine(Environment.GetEnvironmentVariable("QUIETBLOCKS_ARTIFACTS"),
                "screenshots", store.Name, ru ? "ru" : "en");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, shot.Name + ".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }

        static int[] ParseBoard(string[] rows)
        {
            var board = BoardOps.CreateBoard();
            for (int y = 0; y < BoardOps.Size; y++)
            {
                string row = rows[y];
                for (int x = 0; x < BoardOps.Size; x++)
                {
                    char c = row[x];
                    if (c != '.') board[y * BoardOps.Size + x] = c - '0';
                }
            }
            return board;
        }

        static Piece[] ParseTray(string[] ids)
        {
            var tray = new Piece[BoardOps.Slots];
            for (int i = 0; i < tray.Length && i < ids.Length; i++)
            {
                tray[i] = string.IsNullOrEmpty(ids[i]) ? null : PieceSet.ById(ids[i]);
            }
            return tray;
        }
    }
}
