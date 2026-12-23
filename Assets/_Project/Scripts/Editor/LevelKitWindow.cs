using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KineticRush.Editor
{
    public sealed class LevelKitWindow : EditorWindow
    {
        private const string k_Environment = "Assets/_Project/Prefabs/Environment/";
        private const string k_Metal = "Assets/_Project/Prefabs/PushPullTargets/Metal/";
        private const int k_CellHeight = 140;
        private const int k_CellWidth = 155;
        private static readonly string[] s_roots =
        {
            k_Environment.TrimEnd('/'), k_Metal.TrimEnd('/'), "Assets/_Project/VFX"
        };

        private static readonly string[] s_categories =
        {
            "All", "Assemblies", "Buildings", "Towers", "Interiors", "Modular",
            "Terrain", "Foliage", "Props", "Hazards", "Fixed", "Loose", "Suspended", "Effects"
        };

        private readonly List<string> _paths = new();
        private readonly List<string> _matches = new();
        private int _category;
        private string _search = "";
        private Vector2 _scroll;
        private GUIStyle _caption;

        [MenuItem("Tools/Kinetic Rush/Level Kit")]
        private static void Open() => GetWindow<LevelKitWindow>("Level Kit");

        private void OnEnable() => RefreshLibrary();

        private void RefreshLibrary()
        {
            _paths.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", s_roots))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    _paths.Add(path);
            }
            _paths.Sort(StringComparer.OrdinalIgnoreCase);
            Filter();
        }

        private void Filter()
        {
            _matches.Clear();
            _scroll = Vector2.zero;
            string[] terms = _search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (string path in _paths)
            {
                if (!InCategory(path, s_categories[_category])) continue;
                string label = path.Replace('_', ' ');
                if (Array.TrueForAll(terms, term => label.Contains(term.Replace('_', ' '), StringComparison.OrdinalIgnoreCase)))
                    _matches.Add(path);
            }
        }

        private static bool InCategory(string path, string category)
        {
            bool Has(string value) => path.Contains(value, StringComparison.OrdinalIgnoreCase);
            return category switch
            {
                "All" => true,
                "Assemblies" => Has(k_Environment + "Assemblies/"),
                "Buildings" => Has("/Buildings/") || Has("/BuildingsFull/") || Has("/Structures/") || Has("CastleHouse") || Has("Shop_Assembled") || Has("Gatehouse"),
                "Towers" => Has("Tower") || Has("Keep"),
                "Interiors" => !Has("NoInterior") && (Has("Interior") || Has("/Church/") || Has("/Dungeon/") || Has("Ceiling")),
                "Modular" => Has("/Building/") || Has("/Ruins/") || Has("/Platforms/") || Has("/Bridges/"),
                "Terrain" => Has("/Stones/") || Has("/Rocks/") || Has("Cliff") || Has("Mountain") || Has("/Terrain/") || Has("Island"),
                "Foliage" => Has("/Foliage/") || Has("/Trees/") || Has("Ivy") || Has("Fern") || Has("Foliage/"),
                "Props" => Has("/Props/") || Has("/Doodads/") || Has("/Decorations/"),
                "Hazards" => Has(k_Environment + "Hazards/"),
                "Effects" => Has("/VFX/") || Has("/Atmosphere/"),
                _ => Has(k_Metal + category + "/")
            };
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUI.BeginChangeCheck();
            _category = EditorGUILayout.Popup(_category, s_categories, EditorStyles.toolbarPopup, GUILayout.Width(108));
            _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck()) Filter();
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) RefreshLibrary();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField($"{_matches.Count} prefabs   •   Drag into Scene or Hierarchy", EditorStyles.miniLabel);

            int columns = Mathf.Max(1, Mathf.FloorToInt((position.width - 18) / k_CellWidth));
            float width = (position.width - 18) / columns;
            int rows = (_matches.Count + columns - 1) / columns;
            Rect viewport = new Rect(0, 40, position.width, Mathf.Max(0, position.height - 40));
            _scroll = GUI.BeginScrollView(viewport, _scroll, new Rect(0, 0, width * columns, rows * k_CellHeight));
            int first = Mathf.FloorToInt(_scroll.y / k_CellHeight) * columns;
            int last = Mathf.Min(_matches.Count, first + (Mathf.CeilToInt(viewport.height / k_CellHeight) + 1) * columns);
            for (int i = first; i < last; i++)
                DrawTile(_matches[i], new Rect(i % columns * width, i / columns * k_CellHeight, width, k_CellHeight));
            GUI.EndScrollView();
            if (AssetPreview.IsLoadingAssetPreviews()) Repaint();
        }

        private void DrawTile(string path, Rect tile)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) return;
            var preview = AssetPreview.GetAssetPreview(prefab) ?? AssetPreview.GetMiniThumbnail(prefab);
            GUI.Box(tile, GUIContent.none);
            if (preview) GUI.DrawTexture(new Rect(tile.x + 4, tile.y + 4, tile.width - 8, 94), preview, ScaleMode.ScaleToFit);
            _caption ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var label = Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
            GUI.Label(new Rect(tile.x + 4, tile.y + 98, tile.width - 8, 40), new GUIContent(label, path), _caption);
            var evt = Event.current;
            if (!tile.Contains(evt.mousePosition) || evt.button != 0) return;
            if (evt.type == EventType.MouseDown)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.objectReferences = new UnityEngine.Object[] { prefab };
                evt.Use();
            }
            else if (evt.type == EventType.MouseDrag && DragAndDrop.objectReferences.Length == 1)
            {
                DragAndDrop.StartDrag(DragAndDrop.objectReferences[0].name);
                evt.Use();
            }
        }
    }
}
