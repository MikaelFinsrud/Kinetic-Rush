using UnityEditor;
using UnityEngine;

public sealed class FracturePreview : EditorWindow
{
    const string Root = "Assets/_Project/Prefabs/Environment/";
    const string Castle = Root + "Polyart - Dreamscape Castle/";
    static readonly string[] Paths =
    {
        Root + "Breakable/BreakableGlassOneShot 1x0.5.prefab",
        Castle + "Props/Storage/PF_WoodenCrate_01.prefab",
        Castle + "Building/Modules/Keep/PF_Wall_01.prefab"
    };
    static readonly string[] Views = { "All", "Glass", "Crate", "Wall" };

    [SerializeField] int view;
    [SerializeField] float yaw = -16, pitch = -12;
    [SerializeField] bool fractures = true;
    PreviewRenderUtility preview;
    Material overlay;
    MaterialPropertyBlock block;
    readonly MeshFilter[] samples = new MeshFilter[3];
    Vector2 scroll;

    [MenuItem("Tools/Kinetic Rush/Fracture Preview")]
    public static void Open()
    {
        var window = GetWindow<FracturePreview>("Fracture Preview");
        window.minSize = new Vector2(680, 400);
        window.Show();
    }

    void OnDisable()
    {
        preview?.Cleanup();
        preview = null;
        if (overlay) DestroyImmediate(overlay);
    }

    void Initialize()
    {
        preview = new PreviewRenderUtility();
        preview.camera.orthographic = true;
        preview.camera.transform.position = Vector3.back * 8;
        preview.camera.clearFlags = CameraClearFlags.SolidColor;
        preview.camera.backgroundColor = new Color(.19f,.23f,.29f);
        preview.ambientColor = new Color(.55f,.58f,.65f);
        preview.lights[0].transform.rotation = Quaternion.Euler(40,-35,0);
        preview.lights[0].intensity = 1.35f;
        preview.lights[1].transform.rotation = Quaternion.Euler(-10,140,0);
        preview.lights[1].intensity = .6f;
        block = new MaterialPropertyBlock();
        overlay = new Material(Shader.Find("Hidden/Kinetic Rush/Destructible Fractures"))
            { hideFlags = HideFlags.HideAndDontSave };
        for (int i=0; i<Paths.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Paths[i]);
            if (prefab) samples[i] = prefab.GetComponentInChildren<MeshFilter>();
        }
    }

    void DrawSamples(float aspect)
    {
        DestructibleVisualConfig.Global.look.Apply(block, 1f);
        preview.camera.orthographicSize = Mathf.Max(1.45f, (view == 0 ? 4.15f : 1.5f)/aspect);
        for (int i=0; i<samples.Length; i++)
        {
            if (view != 0 && view != i+1) continue;
            var filter = samples[i];
            if (!filter || !filter.sharedMesh) continue;
            var mesh = filter.sharedMesh;
            var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
            var scale = filter.transform.lossyScale;
            var size = Vector3.Scale(mesh.bounds.size, scale);
            scale *= 2.15f / Mathf.Max(size.x,size.y,size.z);
            var center = Vector3.right * (view == 0 ? (i-1)*2.72f : 0);
            var rotation = Quaternion.Euler(pitch,yaw,0) * filter.transform.rotation;
            var matrix = Matrix4x4.TRS(center,rotation,scale) * Matrix4x4.Translate(-mesh.bounds.center);
            for (int sub=0; sub<mesh.subMeshCount && sub<materials.Length; sub++)
            {
                preview.DrawMesh(mesh,matrix,materials[sub],sub);
                if (fractures) preview.DrawMesh(mesh,matrix,overlay,sub,block);
            }
        }
        preview.Render(true);
    }

    void OnGUI()
    {
        var config = DestructibleVisualConfig.Global;
        if (!config)
        {
            EditorGUILayout.HelpBox("Missing global DestructibleVisualConfig in Resources.", MessageType.Error);
            return;
        }
        using var row = new EditorGUILayout.HorizontalScope();
        using (new EditorGUILayout.VerticalScope())
        {
            view = GUILayout.Toolbar(view, Views);
            Rect rect = GUILayoutUtility.GetRect(100,100,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            var e = Event.current;
            if (rect.Contains(e.mousePosition) && e.type == EventType.MouseDrag && e.button == 0)
            {
                yaw -= e.delta.x;
                pitch = Mathf.Clamp(pitch+e.delta.y,-85,85);
                e.Use();
                Repaint();
            }
            if (e.type == EventType.Repaint)
            {
                if (preview == null) Initialize();
                preview.BeginPreview(rect, GUIStyle.none);
                DrawSamples(rect.width/rect.height);
                GUI.DrawTexture(rect,preview.EndPreview());
            }
            GUILayout.Label("Drag to rotate   •   Samples scaled to fit", EditorStyles.centeredGreyMiniLabel);
        }
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(305)))
        {
            if (GUILayout.Button("Select global config")) Selection.activeObject = config;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            fractures = EditorGUILayout.ToggleLeft("Show fractures", fractures, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Changes here apply to all destructibles except their local overrides.", MessageType.Info);
            using (var inspector = new SerializedObject(config))
            {
                float oldWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 115;
                DestructibleVisualConfigEditor.DrawSettings(inspector);
                EditorGUIUtility.labelWidth = oldWidth;
            }
            if (GUILayout.Button("Front view")) yaw = pitch = 0;
            if (GUILayout.Button("Reset global look"))
            {
                Undo.RecordObject(config, "Reset global fractures");
                config.look = new DestructibleVisuals.Settings();
                EditorUtility.SetDirty(config);
                config.NotifyChanged();
            }
            EditorGUILayout.EndScrollView();
        }
    }

    void OnInspectorUpdate() => Repaint();
}
