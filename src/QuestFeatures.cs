using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SilksongCheats
{
    internal sealed class QuestFeatures
    {
        private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo MarkerQuestField = typeof(QuestMapMarker).GetField("quest", PrivateInstance);
        private static readonly FieldInfo MarkerVisibleConditionField = typeof(QuestMapMarker).GetField("isVisibleCondition", PrivateInstance);
        private static readonly FieldInfo MarkerInitialPositionField = typeof(MapMarkerArrow).GetField("initialPos", PrivateInstance);
        private static readonly FieldInfo MapCameraField = typeof(InventoryMapManager).GetField("mapCamera", PrivateInstance);
        private static readonly FieldInfo GameMapField = typeof(InventoryMapManager).GetField("gameMap", PrivateInstance);
        private static readonly FieldInfo IsZoomedField = typeof(InventoryMapManager).GetField("isZoomed", PrivateInstance);

        private readonly HashSet<int> _trackedQuestIds = new HashSet<int>();
        private Vector2 _scroll;
        private string _status = "";

        public void Draw()
        {
            GUILayout.Label("Available quests (not accepted and not completed)");

            BasicQuestBase[] available;
            FullQuestBase[] active;
            try
            {
                var all = QuestManager.GetAllQuests() ?? Enumerable.Empty<BasicQuestBase>();
                available = all.Where(IsAvailableToTake).OrderBy(GetQuestName).ToArray();
                active = (QuestManager.GetActiveQuests() ?? Enumerable.Empty<FullQuestBase>())
                    .OrderBy(GetQuestName).ToArray();
            }
            catch (Exception ex)
            {
                GUILayout.Label("Quest data is not ready in this scene.");
                GUILayout.Label(ex.Message);
                return;
            }

            GUILayout.Label("Available: " + available.Length);
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(230f));
            if (available.Length == 0)
            {
                GUILayout.Label("No quests are currently available.");
            }
            foreach (var quest in available)
            {
                DrawQuest(quest, "AVAILABLE", canTrack: false);
            }

            GUILayout.Space(8f);
            GUILayout.Label("Active quests: " + active.Length);
            foreach (var quest in active)
            {
                DrawQuest(quest, quest.CanComplete ? "READY TO TURN IN" : "ACTIVE", canTrack: true);
            }
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Label(_status);
            }
        }

        private void DrawQuest(BasicQuestBase quest, string state, bool canTrack)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("[" + state + "] " + GetQuestName(quest));
            if (!string.IsNullOrEmpty(quest.Location))
            {
                GUILayout.Label("Location: " + quest.Location);
            }

            if (canTrack)
            {
                bool tracked = _trackedQuestIds.Contains(quest.GetInstanceID());
                if (GUILayout.Button(tracked ? "Hide highlighted quest point" : "Highlight quest point on map"))
                {
                    if (tracked)
                    {
                        _trackedQuestIds.Remove(quest.GetInstanceID());
                        _status = "Quest point hidden.";
                    }
                    else
                    {
                        _trackedQuestIds.Add(quest.GetInstanceID());
                        _status = "Quest point enabled. Open the world map.";
                    }
                }
            }
            else
            {
                GUILayout.Label("Accept this quest before tracking its current target.");
            }
            GUILayout.EndVertical();
        }

        public void DrawOverlay()
        {
            if (!TryGetOpenMap(out var gameMap, out var camera))
            {
                return;
            }

            foreach (var marker in gameMap.GetComponentsInChildren<QuestMapMarker>(true))
            {
                var quest = MarkerQuestField?.GetValue(marker) as BasicQuestBase;
                if (quest == null || !IsCurrentMarker(marker, quest))
                {
                    continue;
                }
                bool turnInMarker = IsTurnInMarker(marker, quest);
                if (!turnInMarker && !_trackedQuestIds.Contains(quest.GetInstanceID()))
                {
                    continue;
                }

                Vector2 initial = MarkerInitialPositionField != null
                    ? (Vector2)MarkerInitialPositionField.GetValue(marker)
                    : (Vector2)marker.transform.localPosition;
                Vector3 world = marker.transform.parent.TransformPoint(initial);
                Vector3 screen = camera.WorldToScreenPoint(world);
                if (screen.z <= 0f)
                {
                    continue;
                }

                // Keep the highlight visible even when the native quest pin is near/outside
                // the viewport, and pulse it so turn-in locations cannot blend into map art.
                float x = Mathf.Clamp(screen.x, 24f, Screen.width - 24f);
                float guiY = Mathf.Clamp(Screen.height - screen.y, 24f, Screen.height - 24f);
                float size = 30f + Mathf.PingPong(Time.unscaledTime * 9f, 10f);
                bool turnIn = turnInMarker;
                string prefix = turnIn ? "TURN IN: " : "QUEST: ";

                Color old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.92f);
                GUI.Box(new Rect(x - size * 0.5f - 3f, guiY - size * 0.5f - 3f, size + 6f, size + 6f), "");
                GUI.color = turnIn
                    ? new Color(0.25f, 1f, 0.3f, 1f)
                    : new Color(1f, 0.78f, 0.05f, 1f);
                GUI.Box(new Rect(x - size * 0.5f, guiY - size * 0.5f, size, size), turnIn ? "✓" : "◆");
                GUI.color = new Color(0f, 0f, 0f, 0.92f);
                GUI.Box(new Rect(x + size * 0.5f + 5f, guiY - 15f, 250f, 30f), "");
                GUI.color = Color.white;
                GUI.Label(new Rect(x + size * 0.5f + 12f, guiY - 12f, 238f, 24f), prefix + GetQuestName(quest));
                GUI.color = old;
            }
        }

        private static bool IsTurnInMarker(QuestMapMarker marker, BasicQuestBase quest)
        {
            int condition = MarkerVisibleConditionField != null
                ? Convert.ToInt32(MarkerVisibleConditionField.GetValue(marker))
                : 0;
            var completion = quest as IQuestWithCompletion;
            return condition == 1 && completion != null && completion.CanComplete;
        }

        private static bool IsCurrentMarker(QuestMapMarker marker, BasicQuestBase quest)
        {
            if (!quest.IsMapMarkerVisible)
            {
                return false;
            }

            // Shipped enum: Active=0, CanComplete=1, ActiveSteelSoulSpot=2.
            int condition = MarkerVisibleConditionField != null
                ? Convert.ToInt32(MarkerVisibleConditionField.GetValue(marker))
                : 0;
            if (condition == 1)
            {
                var completion = quest as IQuestWithCompletion;
                return completion == null || completion.CanComplete;
            }
            return condition == 0;
        }

        private static bool TryGetOpenMap(out GameMap gameMap, out Camera camera)
        {
            gameMap = null;
            camera = null;
            foreach (var manager in Resources.FindObjectsOfTypeAll<InventoryMapManager>())
            {
                if (manager == null || !manager.gameObject.activeInHierarchy)
                {
                    continue;
                }
                bool zoomed = IsZoomedField != null && (bool)IsZoomedField.GetValue(manager);
                var candidateMap = GameMapField?.GetValue(manager) as GameMap;
                var candidateCamera = MapCameraField?.GetValue(manager) as Camera;
                if (zoomed && candidateMap != null && candidateMap.gameObject.activeInHierarchy &&
                    candidateCamera != null && candidateCamera.enabled)
                {
                    gameMap = candidateMap;
                    camera = candidateCamera;
                    return true;
                }
            }
            return false;
        }

        private static bool IsAvailableToTake(BasicQuestBase quest)
        {
            if (quest == null || quest.IsAccepted || quest.IsHidden || !quest.IsAvailable)
            {
                return false;
            }
            var completion = quest as IQuestWithCompletion;
            return completion == null || !completion.IsCompleted;
        }

        private static string GetQuestName(BasicQuestBase quest)
        {
            if (quest == null)
            {
                return "Unknown quest";
            }
            string popup = quest.GetPopupName();
            return string.IsNullOrEmpty(popup) ? quest.name : popup;
        }
    }
}
