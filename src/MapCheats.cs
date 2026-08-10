using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SilksongCheats
{
    internal sealed class MapCheats
    {
        private static readonly FieldInfo LastMappedCountField = typeof(GameMap).GetField("lastMappedCount", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly SilksongCheatsPlugin _plugin;
        private readonly Dictionary<int, Color> _sceneColors = new Dictionary<int, Color>();
        private float _nextRevealRefresh;
        private int _lastRevealedMapId;
        private int _lastVisitedCount = -1;
        private readonly int[] _markerCounts = new int[5];
        private bool _markerSnapshotReady;

        public bool RevealFullMap { get; set; }
        public bool TeleportOnNextMarkerPlacement { get; private set; }
        public string Status { get; private set; } = "";

        public MapCheats(SilksongCheatsPlugin plugin)
        {
            _plugin = plugin;
        }

        public void Update()
        {
            CheckMarkerTeleport();

            if (RevealFullMap && Time.unscaledTime >= _nextRevealRefresh)
            {
                _nextRevealRefresh = Time.unscaledTime + 0.25f;
                ApplyFullMapReveal();
            }
        }

        public void SetMarkerTeleportArmed(bool armed)
        {
            TeleportOnNextMarkerPlacement = armed;
            CaptureMarkerCounts();
            Status = armed
                ? "Open the world map, enter marker placement, then place a marker on a room."
                : "Marker teleport cancelled.";
        }

        private void CaptureMarkerCounts()
        {
            var pd = SilksongCheatsPlugin.GetPlayerDataSafe();
            for (int i = 0; i < _markerCounts.Length; i++)
            {
                _markerCounts[i] = pd != null && pd.placedMarkers != null && i < pd.placedMarkers.Length &&
                                   pd.placedMarkers[i] != null
                    ? pd.placedMarkers[i].List.Count
                    : 0;
            }
            _markerSnapshotReady = pd != null;
        }

        private void CheckMarkerTeleport()
        {
            if (!TeleportOnNextMarkerPlacement)
            {
                return;
            }

            var pd = SilksongCheatsPlugin.GetPlayerDataSafe();
            var gm = GameManager.instance;
            var gameMap = gm != null ? gm.gameMap : null;
            if (pd == null || gameMap == null || pd.placedMarkers == null)
            {
                _markerSnapshotReady = false;
                return;
            }
            if (!_markerSnapshotReady)
            {
                CaptureMarkerCounts();
                return;
            }

            for (int type = 0; type < _markerCounts.Length && type < pd.placedMarkers.Length; type++)
            {
                var wrapped = pd.placedMarkers[type];
                int currentCount = wrapped != null ? wrapped.List.Count : 0;
                if (currentCount > _markerCounts[type])
                {
                    // MapMarkerMenu.PlaceMarker always appends and stores coordinates in
                    // GameMap-local space. Consume that marker so no save slot is occupied.
                    int addedIndex = currentCount - 1;
                    Vector2 mapLocal = wrapped.List[addedIndex];
                    wrapped.List.RemoveAt(addedIndex);
                    gameMap.SetupMapMarkers();
                    CaptureMarkerCounts();

                    var selected = FindRoomAtMapPosition(gameMap, mapLocal);
                    if (selected == null)
                    {
                        Status = "The marker was outside a room. Place another marker on a room.";
                        return;
                    }

                    TeleportOnNextMarkerPlacement = false;
                    _plugin.StartCoroutine(TeleportRoutine(selected.Name));
                    Status = "Teleporting to " + selected.Name + "…";
                    return;
                }
                _markerCounts[type] = currentCount;
            }
        }

        private static GameMapScene FindRoomAtMapPosition(GameMap gameMap, Vector2 mapLocal)
        {
            Vector3 world = gameMap.transform.TransformPoint(mapLocal);
            GameMapScene selected = null;
            float smallestArea = float.MaxValue;
            foreach (var scene in gameMap.GetComponentsInChildren<GameMapScene>(true))
            {
                var renderer = scene.GetComponent<SpriteRenderer>();
                if (renderer == null || renderer.sprite == null || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }
                Bounds bounds = renderer.bounds;
                if (world.x < bounds.min.x || world.x > bounds.max.x ||
                    world.y < bounds.min.y || world.y > bounds.max.y)
                {
                    continue;
                }
                float area = bounds.size.x * bounds.size.y;
                if (area < smallestArea)
                {
                    selected = scene;
                    smallestArea = area;
                }
            }
            return selected;
        }

        public void SetRevealFullMap(bool enabled)
        {
            if (RevealFullMap == enabled)
            {
                return;
            }

            RevealFullMap = enabled;
            _nextRevealRefresh = 0f;
            if (!enabled)
            {
                RestoreNormalMap();
            }
        }

        private void ApplyFullMapReveal()
        {
            var pd = SilksongCheatsPlugin.GetPlayerDataSafe();
            var gameMap = GameManager.instance != null ? GameManager.instance.gameMap : null;
            if (pd == null || gameMap == null || !gameMap.gameObject.activeInHierarchy)
            {
                return;
            }

            int mapId = gameMap.GetInstanceID();
            if (_lastRevealedMapId != mapId || _lastVisitedCount != pd.scenesVisited.Count)
            {
                // Use the game's own reveal path, but restore both PlayerData flags immediately.
                // The rendered map remains expanded without forging map ownership/exploration.
                bool oldMapAllRooms = pd.mapAllRooms;
                bool oldHasQuill = pd.hasQuill;
                try
                {
                    pd.mapAllRooms = true;
                    pd.hasQuill = true;
                    LastMappedCountField?.SetValue(gameMap, -1);
                    gameMap.SetupMap();
                    gameMap.WorldMap();
                }
                finally
                {
                    pd.mapAllRooms = oldMapAllRooms;
                    pd.hasQuill = oldHasQuill;
                }
                _lastRevealedMapId = mapId;
                _lastVisitedCount = pd.scenesVisited.Count;
            }

            foreach (var scene in gameMap.GetComponentsInChildren<GameMapScene>(true))
            {
                var renderer = scene.GetComponent<SpriteRenderer>();
                if (renderer == null)
                {
                    continue;
                }

                int id = renderer.GetInstanceID();
                if (!_sceneColors.TryGetValue(id, out var normal))
                {
                    normal = renderer.color;
                    _sceneColors[id] = normal;
                }

                // GameMapScene.IsVisited is unsuitable after mapAllRooms; the save collection
                // remains authoritative and is intentionally never modified here.
                if (!pd.scenesVisited.Contains(scene.Name))
                {
                    renderer.color = new Color(normal.r * 0.38f, normal.g * 0.55f, normal.b * 0.72f, Math.Max(normal.a, 0.72f));
                }
                else
                {
                    renderer.color = normal;
                }
            }
        }

        private void RestoreNormalMap()
        {
            var pd = SilksongCheatsPlugin.GetPlayerDataSafe();
            var gameMap = GameManager.instance != null ? GameManager.instance.gameMap : null;
            if (pd == null || gameMap == null)
            {
                _sceneColors.Clear();
                return;
            }

            foreach (var scene in gameMap.GetComponentsInChildren<GameMapScene>(true))
            {
                var renderer = scene.GetComponent<SpriteRenderer>();
                if (renderer != null && _sceneColors.TryGetValue(renderer.GetInstanceID(), out var normal))
                {
                    renderer.color = normal;
                }

                bool naturallyMapped = scene.InitialState == GameMapScene.States.Full ||
                                       pd.scenesMapped.Contains(scene.Name);
                if (!naturallyMapped)
                {
                    scene.SetNotMapped();
                }
            }
            _sceneColors.Clear();
            _lastRevealedMapId = 0;
            _lastVisitedCount = -1;
            LastMappedCountField?.SetValue(gameMap, -1);
            gameMap.SetupMap();
            if (gameMap.gameObject.activeInHierarchy)
            {
                gameMap.WorldMap();
            }
        }

        private IEnumerator TeleportRoutine(string sceneName)
        {
            var gm = GameManager.instance;
            if (gm == null || gm.IsInSceneTransition)
            {
                TeleportOnNextMarkerPlacement = true;
                CaptureMarkerCounts();
                Status = "Teleport unavailable during a scene transition; place another marker when it ends.";
                yield break;
            }

            string entryGate = null;
            var teleportMap = SceneTeleportMap.GetTeleportMap();
            if (teleportMap != null && teleportMap.TryGetValue(sceneName, out var info))
            {
                if (info.TransitionGates != null && info.TransitionGates.Count > 0)
                    entryGate = info.TransitionGates[0];
            }
            if (string.IsNullOrEmpty(entryGate))
            {
                TeleportOnNextMarkerPlacement = true;
                CaptureMarkerCounts();
                Status = "That room has no safe transition gate. Place another marker.";
                yield break;
            }

            gm.BeginSceneTransition(new GameManager.SceneLoadInfo
            {
                SceneName = sceneName,
                EntryGateName = entryGate,
                EntrySkip = true,
                Visualization = GameManager.SceneLoadVisualizations.Default
            });

            float timeout = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < timeout &&
                   (GameManager.instance == null || GameManager.instance.GetSceneNameString() != sceneName ||
                    GameManager.instance.IsInSceneTransition || HeroController.UnsafeInstance == null))
            {
                yield return null;
            }

            gm = GameManager.instance;
            var hero = HeroController.UnsafeInstance;
            if (gm == null || hero == null || gm.GetSceneNameString() != sceneName)
            {
                Status = "Teleport timed out; the selected room may not be loadable yet.";
                yield break;
            }

            // The native transition gate is the safe destination. Map art is not a collision
            // map, so treating click UV as a world coordinate can place Hornet in walls/void.
            Status = "Teleported safely to " + sceneName + ".";
        }
    }
}
