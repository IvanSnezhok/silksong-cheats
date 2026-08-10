using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using UnityEngine;

namespace SilksongCheats
{
    [BepInPlugin(Guid, "Silksong Cheats", "1.2.1")]
    public class SilksongCheatsPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.silksong.cheats";

        private const int WindowId = 0x51C50;

        /// <summary>
        /// Currency setters clamp to the game's own cap, so topping up by a large step every
        /// frame parks the counter at the cap without us having to know what the cap is.
        /// </summary>
        private const int CurrencyStep = 1_000_000;

        private ConfigEntry<KeyCode> _toggleKey;
        private ConfigEntry<bool> _openOnStart;

        private bool _menuOpen;
        private Rect _window = new Rect(40f, 40f, 420f, 0f);

        private MapCheats _mapCheats;
        private QuestFeatures _questFeatures;
        private int _tab;

        private bool _godMode;
        private bool _infiniteSilk;
        private bool _infiniteHealth;
        private bool _infiniteRosaries;
        private bool _infiniteShards;
        private bool _instaKill;
        private bool _noNailDamage;

        private void Awake()
        {
            _toggleKey = Config.Bind(
                "Keybinds", "GUI Toggle Key", KeyCode.Backslash,
                "Key that opens and closes the cheat menu. Accepts any UnityEngine.KeyCode name. " +
                "Backslash is the physical key that carries the apostrophe on the Ukrainian " +
                "layout; the apostrophe character itself also toggles the menu on any layout.");

            _openOnStart = Config.Bind(
                "General", "Open Menu On Start", false,
                "Show the cheat menu as soon as the game starts.");

            _menuOpen = _openOnStart.Value;
            _mapCheats = new MapCheats(this);
            _questFeatures = new QuestFeatures();

            Logger.LogInfo($"Silksong Cheats loaded. Press {_toggleKey.Value} or ' to toggle the menu.");
        }

        private void OnDestroy()
        {
            _mapCheats?.SetRevealFullMap(false);
        }

        private void Update()
        {
            // The game re-reads these every frame, so pushing them every frame keeps
            // the toggles authoritative even when the game resets its own state.
            ApplyCheatManagerState();
            ApplyPlayerDataCheats();
            _mapCheats?.Update();
        }

        private void ApplyCheatManagerState()
        {
            CheatManager.Invincibility = _godMode
                ? CheatManager.InvincibilityStates.FullInvincible
                : CheatManager.InvincibilityStates.Off;

            if (_instaKill)
            {
                CheatManager.NailDamage = CheatManager.NailDamageStates.InstaKill;
            }
            else if (_noNailDamage)
            {
                CheatManager.NailDamage = CheatManager.NailDamageStates.NoDamage;
            }
            else
            {
                CheatManager.NailDamage = CheatManager.NailDamageStates.Normal;
            }
        }

        /// <summary>
        /// PlayerData.instance spawns a fresh singleton when none exists, which would corrupt
        /// state outside an active save, so everything goes through HasInstance first.
        /// </summary>
        internal static PlayerData GetPlayerDataSafe()
        {
            return PlayerData.HasInstance ? PlayerData.instance : null;
        }

        private void ApplyPlayerDataCheats()
        {
            var pd = GetPlayerDataSafe();
            if (pd == null)
            {
                return;
            }

            // Silk and health are refilled through HeroController rather than by writing the
            // fields directly: the hero methods also refresh the silk spool and fire the heal
            // event, which is what keeps the HUD in sync.
            var hero = HeroController.UnsafeInstance;

            if (_infiniteSilk && hero != null)
            {
                var missingSilk = pd.CurrentSilkMax - pd.silk;
                if (missingSilk > 0)
                {
                    hero.AddSilk(missingSilk, heroEffect: false);
                }
            }

            if (_infiniteHealth && hero != null)
            {
                hero.RefillHealthToMax();
            }

            if (_infiniteRosaries)
            {
                pd.AddGeo(CurrencyStep);
            }

            if (_infiniteShards)
            {
                pd.AddShards(CurrencyStep);
            }
        }

        /// <summary>
        /// The Ukrainian layout types U+02BC, not the ASCII quote, and some layouts emit the
        /// typographic U+2019. Accepting all three keeps the apostrophe working whatever the
        /// active layout is, independently of the physical-key binding.
        /// </summary>
        private static bool IsApostrophe(char c)
        {
            return c == '\'' || c == 'ʼ' || c == '’';
        }

        private void OnGUI()
        {
            // Silksong drives input through the new Input System, where UnityEngine.Input
            // throws. IMGUI events come straight from the engine, so they still work.
            var e = Event.current;
            if (e != null && e.type == EventType.KeyDown &&
                (e.keyCode == _toggleKey.Value || IsApostrophe(e.character)))
            {
                _menuOpen = !_menuOpen;
                e.Use();
            }

            _questFeatures?.DrawOverlay();

            if (!_menuOpen)
            {
                return;
            }

            _window = GUILayout.Window(WindowId, _window, DrawWindow, "Silksong Cheats");
        }

        private void DrawWindow(int id)
        {
            GUILayout.Space(4f);
            _tab = GUILayout.Toolbar(_tab, new[] { "Cheats", "Map", "Quests" });
            GUILayout.Space(6f);

            if (_tab == 0)
            {
                DrawCheatsTab();
            }
            else if (_tab == 1)
            {
                DrawMapTab();
            }
            else
            {
                _questFeatures.Draw();
            }

            GUILayout.Space(8f);
            if (GUILayout.Button("Close menu"))
            {
                _menuOpen = false;
            }
            GUILayout.Label($"Toggle key: {_toggleKey.Value} or '");
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
        }

        private void DrawCheatsTab()
        {
            _godMode = GUILayout.Toggle(_godMode, " Invincibility");
            _infiniteHealth = GUILayout.Toggle(_infiniteHealth, " Infinite health");
            _infiniteSilk = GUILayout.Toggle(_infiniteSilk, " Infinite silk");
            _infiniteRosaries = GUILayout.Toggle(_infiniteRosaries, " Infinite rosaries");
            _infiniteShards = GUILayout.Toggle(_infiniteShards, " Infinite shell shards");

            GUILayout.Space(6f);
            GUILayout.Label("Nail damage");
            var insta = GUILayout.Toggle(_instaKill, " Insta-kill enemies");
            if (insta != _instaKill)
            {
                _instaKill = insta;
                if (insta) _noNailDamage = false;
            }
            var noDmg = GUILayout.Toggle(_noNailDamage, " Nail deals no damage");
            if (noDmg != _noNailDamage)
            {
                _noNailDamage = noDmg;
                if (noDmg) _instaKill = false;
            }

            GUILayout.Space(6f);
            GUILayout.Label("One-off");
            if (GUILayout.Button("Refill silk"))
            {
                var pd = GetPlayerDataSafe();
                var hero = HeroController.UnsafeInstance;
                if (pd != null && hero != null)
                {
                    var missing = pd.CurrentSilkMax - pd.silk;
                    if (missing > 0) hero.AddSilk(missing, heroEffect: false);
                }
            }
            if (GUILayout.Button("Refill health"))
            {
                HeroController.UnsafeInstance?.RefillHealthToMax();
            }
            if (GUILayout.Button("+10000 rosaries"))
            {
                GetPlayerDataSafe()?.AddGeo(10000);
            }
            if (GUILayout.Button("+10000 shell shards"))
            {
                GetPlayerDataSafe()?.AddShards(10000);
            }
        }

        private void DrawMapTab()
        {
            bool reveal = GUILayout.Toggle(_mapCheats.RevealFullMap,
                " Reveal full map (unvisited rooms are blue)");
            _mapCheats.SetRevealFullMap(reveal);

            GUILayout.Space(6f);
            GUILayout.Label("Marker teleport");
            GUILayout.Label("Arm teleport, close this menu, open the world map's marker placement, " +
                            "then place a marker on the destination room.");
            if (GUILayout.Button(_mapCheats.TeleportOnNextMarkerPlacement
                ? "Cancel marker teleport"
                : "Teleport on next marker placement"))
            {
                _mapCheats.SetMarkerTeleportArmed(!_mapCheats.TeleportOnNextMarkerPlacement);
            }
            if (!string.IsNullOrEmpty(_mapCheats.Status))
            {
                GUILayout.Label(_mapCheats.Status);
            }
            GUILayout.Label("The clicked room is loaded through one of its native transition gates " +
                            "to avoid spawning Hornet inside walls or hazards.");
        }
    }
}
