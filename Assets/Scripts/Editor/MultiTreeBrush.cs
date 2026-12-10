using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// MULTI-TREE BRUSH (editor tool, not in the game)
// Triggered by: the menu Tools > Disente > Multi-Tree Brush, then "Start Painting".
// Does: paints a random mix of the ticked terrain tree types in one stroke.
//       Click-drag in the Scene view to paint, Shift + drag to erase, Ctrl+Z to undo a stroke.
public class MultiTreeBrush : EditorWindow
{
    Terrain terrain;
    bool painting;
    bool[] use = new bool[0];      // which tree types to paint
    float[] weight = new float[0]; // how often each type is picked

    float brushRadius = 6f;
    int treesPerStamp = 3;
    float spacing = 3f;
    Vector2 heightRange = new Vector2(0.85f, 1.25f);
    Vector2 widthRange = new Vector2(0.85f, 1.2f);
    bool lockWidthToHeight = true;
    bool randomRotation = true;

    Vector3 lastStamp;
    bool hasLastStamp;
    Vector2 scroll;

    [MenuItem("Tools/Disente/Multi-Tree Brush")]
    static void Open()
    {
        GetWindow<MultiTreeBrush>("Multi-Tree Brush");
    }

    void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        if (terrain == null) terrain = Terrain.activeTerrain;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    // Selecting a terrain in the Hierarchy picks it for the brush
    void OnSelectionChange()
    {
        Terrain selected = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Terrain>() : null;
        if (selected != null)
        {
            terrain = selected;
            Repaint();
        }
    }

    // ---------- The window ----------

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);
        if (terrain == null || terrain.terrainData == null)
        {
            EditorGUILayout.HelpBox("Pick a terrain (or select one in the Hierarchy).", MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        TreePrototype[] protos = terrain.terrainData.treePrototypes;
        MakeTreeList();

        // Tree types
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Trees to mix", EditorStyles.boldLabel);
        if (protos.Length == 0) EditorGUILayout.HelpBox("This terrain has no trees. Add them in the terrain's Paint Trees tab first.", MessageType.Warning);
        for (int i = 0; i < protos.Length; i++)
        {
            EditorGUILayout.BeginHorizontal();
            string name = protos[i].prefab != null ? protos[i].prefab.name : "Tree " + i;
            use[i] = EditorGUILayout.ToggleLeft(name, use[i], GUILayout.Width(150));
            using (new EditorGUI.DisabledScope(!use[i]))
                weight[i] = EditorGUILayout.Slider(weight[i], 0.05f, 5f);
            EditorGUILayout.EndHorizontal();
        }

        // Brush settings
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Brush", EditorStyles.boldLabel);
        brushRadius = EditorGUILayout.Slider(new GUIContent("Brush Radius (m)"), brushRadius, 1f, 50f);
        treesPerStamp = EditorGUILayout.IntSlider(new GUIContent("Trees per Stamp", "How many trees each dab of the brush tries to place."), treesPerStamp, 1, 30);
        spacing = EditorGUILayout.Slider(new GUIContent("Spacing (m)", "Minimum distance between trees."), spacing, 0.5f, 20f);

        // Size / rotation variation
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Variation", EditorStyles.boldLabel);
        heightRange = RangeField("Height Scale", heightRange, 0.3f, 3f);
        lockWidthToHeight = EditorGUILayout.Toggle(new GUIContent("Keep Proportions", "Width follows height."), lockWidthToHeight);
        if (!lockWidthToHeight) widthRange = RangeField("Width Scale", widthRange, 0.3f, 3f);
        randomRotation = EditorGUILayout.Toggle("Random Rotation", randomRotation);

        // Start / stop button
        EditorGUILayout.Space();
        Color oldColor = GUI.backgroundColor;
        GUI.backgroundColor = painting ? new Color(1f, 0.55f, 0.55f) : new Color(0.6f, 1f, 0.6f);
        if (GUILayout.Button(painting ? "Stop Painting" : "Start Painting", GUILayout.Height(34)))
        {
            painting = !painting;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = oldColor;

        EditorGUILayout.HelpBox("Scene view: click-drag to paint a mix of the ticked trees.\nShift + drag to erase trees (any type).\nCtrl+Z undoes a stroke.", MessageType.None);
        EditorGUILayout.LabelField("Trees on this terrain: " + terrain.terrainData.treeInstanceCount, EditorStyles.miniLabel);
        EditorGUILayout.EndScrollView();
    }

    // One tick box + weight per tree type (all ticked, equal weight at first)
    void MakeTreeList()
    {
        int count = terrain != null && terrain.terrainData != null ? terrain.terrainData.treePrototypes.Length : 0;
        if (use.Length == count) return;

        use = new bool[count];
        weight = new float[count];
        for (int i = 0; i < count; i++)
        {
            use[i] = true;
            weight[i] = 1f;
        }
    }

    // Which terrain the brush paints on
    public void SetTerrain(Terrain t)
    {
        terrain = t;
        MakeTreeList();
    }

    static Vector2 RangeField(string label, Vector2 range, float min, float max)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PrefixLabel(label);
        range.x = EditorGUILayout.FloatField(range.x, GUILayout.Width(45));
        EditorGUILayout.MinMaxSlider(ref range.x, ref range.y, min, max);
        range.y = EditorGUILayout.FloatField(range.y, GUILayout.Width(45));
        EditorGUILayout.EndHorizontal();

        range.x = Mathf.Clamp(range.x, min, max);
        range.y = Mathf.Clamp(range.y, range.x, max);
        return range;
    }

    // ---------- Painting in the Scene view ----------

    void OnSceneGUI(SceneView view)
    {
        if (!painting || terrain == null) return;

        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id); // don't select objects while painting

        // Where the mouse points on the terrain
        TerrainCollider col = terrain.GetComponent<TerrainCollider>();
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        RaycastHit hit;
        if (col == null || !col.Raycast(ray, out hit, 100000f)) return;

        // Draw the brush circle (green = paint, red = erase)
        bool erase = e.shift;
        Handles.color = erase ? new Color(1f, 0.3f, 0.3f, 0.9f) : new Color(0.4f, 1f, 0.5f, 0.9f);
        Handles.DrawWireDisc(hit.point, hit.normal, brushRadius);
        Handles.color = new Color(Handles.color.r, Handles.color.g, Handles.color.b, 0.08f);
        Handles.DrawSolidDisc(hit.point, hit.normal, brushRadius);
        if (e.type == EventType.MouseMove) view.Repaint();

        if (e.alt || e.button != 0) return; // Alt = orbit the camera

        if (e.type == EventType.MouseDown)
        {
            hasLastStamp = false;
            Stamp(hit.point, erase);
            e.Use();
        }
        else if (e.type == EventType.MouseDrag)
        {
            // Stamp again after moving half a brush
            if (!hasLastStamp || Vector3.Distance(hit.point, lastStamp) > brushRadius * 0.5f) Stamp(hit.point, erase);
            e.Use();
        }
        else if (e.type == EventType.MouseUp)
        {
            hasLastStamp = false;
            e.Use();
        }
    }

    // One dab of the brush (paint, or erase if "erase" is true)
    public void Stamp(Vector3 center, bool erase)
    {
        lastStamp = center;
        hasLastStamp = true;
        if (terrain == null) return;
        MakeTreeList();

        TerrainData data = terrain.terrainData;
        Vector3 terrainPos = terrain.transform.position;
        Vector3 size = data.size;
        Undo.RegisterCompleteObjectUndo(data, erase ? "Erase Trees" : "Paint Trees");

        var trees = new List<TreeInstance>(data.treeInstances);

        if (erase)
        {
            EraseTrees(trees, center, size, terrainPos);
            return;
        }

        // Weighted list of the ticked tree types
        var choices = new List<int>();
        var weights = new List<float>();
        float totalWeight = 0f;
        for (int i = 0; i < use.Length && i < data.treePrototypes.Length; i++)
        {
            if (!use[i] || weight[i] <= 0f) continue;
            choices.Add(i);
            weights.Add(weight[i]);
            totalWeight += weight[i];
        }
        if (choices.Count == 0) return;

        // Trees already nearby, to keep the spacing
        var nearby = new List<Vector3>();
        float reach = brushRadius + spacing;
        foreach (var tree in trees)
        {
            Vector3 world = Vector3.Scale(tree.position, size) + terrainPos;
            if (Flat(world - center).magnitude <= reach) nearby.Add(world);
        }

        int placed = 0;
        for (int attempt = 0; attempt < treesPerStamp * 6 && placed < treesPerStamp; attempt++)
        {
            // Random spot inside the brush
            Vector2 random = Random.insideUnitCircle * brushRadius;
            Vector3 world = center + new Vector3(random.x, 0f, random.y);
            Vector3 local = world - terrainPos;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue; // off the terrain

            // Too close to another tree?
            bool tooClose = false;
            foreach (var other in nearby)
            {
                if (Flat(other - world).magnitude < spacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            int type = PickType(choices, weights, totalWeight);
            float height = Random.Range(heightRange.x, heightRange.y);
            float width = lockWidthToHeight ? height : Random.Range(widthRange.x, widthRange.y);

            var instance = new TreeInstance();
            instance.position = new Vector3(local.x / size.x, terrain.SampleHeight(world) / size.y, local.z / size.z);
            instance.prototypeIndex = type;
            instance.heightScale = height;
            instance.widthScale = width;
            instance.rotation = randomRotation ? Random.Range(0f, Mathf.PI * 2f) : 0f;
            instance.color = Color.white;
            instance.lightmapColor = Color.white;
            terrain.AddTreeInstance(instance);

            nearby.Add(world);
            placed++;
        }

        if (placed > 0) terrain.Flush();
        Repaint();
    }

    void EraseTrees(List<TreeInstance> trees, Vector3 center, Vector3 size, Vector3 terrainPos)
    {
        int before = trees.Count;
        for (int i = trees.Count - 1; i >= 0; i--)
        {
            Vector3 world = Vector3.Scale(trees[i].position, size) + terrainPos;
            if (Flat(world - center).magnitude <= brushRadius) trees.RemoveAt(i);
        }
        if (trees.Count != before) terrain.terrainData.treeInstances = trees.ToArray();
        terrain.Flush();
        Repaint();
    }

    // Random tree type, picked more often the higher its weight
    static int PickType(List<int> choices, List<float> weights, float totalWeight)
    {
        float pick = Random.value * totalWeight;
        for (int i = 0; i < choices.Count; i++)
        {
            pick -= weights[i];
            if (pick <= 0f) return choices[i];
        }
        return choices[0];
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}
