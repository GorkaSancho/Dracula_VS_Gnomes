using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class DraculaLevelAuthoring
{
    private const string ScenePath = "Assets/Scenes/Escena1.unity";
    private const string GnomeGuid = "fda39d072f0dcf84daf7b391ca3bd646";
    private const string KeyPath = "Assets/Prefabs/SkeletonKey/key.obj";
    private const int ForestTerrainDataVersion = 6;
    private const int TreesPerTile = 400;
    private const int ForestMarginTiles = 2;
    private const int ForestAlphamapResolution = 32;

    static DraculaLevelAuthoring()
    {
        EditorApplication.delayCall += GenerateIfMissing;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.delayCall += GenerateIfMissing;
    }

    [MenuItem("Tools/Dracula/Generate Mansion Level")]
    private static void GenerateFromMenu()
    {
        GenerateLevel(forceRebuild: true);
    }

    private static void GenerateIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            return;

        MenuOpcions menu = UnityEngine.Object.FindFirstObjectByType<MenuOpcions>(
            FindObjectsInactive.Include);
        if (menu == null)
            return;

        PrototypeLevelController controller = menu.GetComponent<PrototypeLevelController>();
        if (controller != null &&
            controller.GeneratedLevelRoot != null &&
            controller.GeneratedLevelVersion == PrototypeLevelController.SceneLevelVersion &&
            HasLinkedGnomePrefabs(controller.GeneratedLevelRoot))
            return;

        GenerateLevel(forceRebuild: controller != null && controller.GeneratedLevelRoot != null);
    }

    private static void GenerateLevel(bool forceRebuild)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            Debug.LogError("Obre Escena1 abans de generar el nivell.");
            return;
        }

        MenuOpcions menu = UnityEngine.Object.FindFirstObjectByType<MenuOpcions>(
            FindObjectsInactive.Include);
        if (menu == null)
        {
            Debug.LogError("No s'ha trobat el cartell amb MenuOpcions a Escena1.");
            return;
        }

        PrototypeLevelController controller = menu.GetComponent<PrototypeLevelController>();
        if (controller != null && controller.GeneratedLevelRoot != null && !forceRebuild &&
            controller.GeneratedLevelVersion == PrototypeLevelController.SceneLevelVersion)
            return;
        if (controller == null)
            controller = Undo.AddComponent<PrototypeLevelController>(menu.gameObject);

        GameObject gnome = EnsureGnomePrefab();
        GameObject keyModel = LoadPrefab(KeyPath);
        GameObject key = keyModel == null
            ? null
            : EnsureResourcePrefab(keyModel, "Assets/Resources/SkeletonKey/key.prefab", "SkeletonKey");
        Camera playerCamera = Camera.main;
        if (playerCamera == null)
        {
            Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Camera candidate in cameras)
            {
                if (candidate.CompareTag("MainCamera"))
                {
                    playerCamera = candidate;
                    break;
                }
            }
        }

        if (gnome == null || key == null || playerCamera == null)
        {
            Debug.LogError(
                "Falten assets per construir l'escena: " +
                (gnome == null ? "prefab del gnom " : string.Empty) +
                (key == null ? "model de clau " : string.Empty) +
                (playerCamera == null ? "càmera del jugador" : string.Empty));
            return;
        }

        AssignMenuReferences(menu, gnome, key, playerCamera);
        controller.GenerateSceneLevel(gnome, key);
        if (controller.GeneratedLevelRoot == null)
            return;

        RemoveGeneratedTerrainTiles();
        PrepareExistingTerrainTrees(controller.GeneratedLevelRoot);
        AddForestTerrainRing(controller.GeneratedLevelRoot);
        ConnectTerrainNeighbors();

        EditorUtility.SetDirty(menu);
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Nivell, laberint i terrenys guardats a Escena1.");
    }

    private static GameObject LoadPrefab(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return null;

        return AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
    }

    private static GameObject EnsureGnomePrefab()
    {
        string assetPath = AssetDatabase.GUIDToAssetPath(GnomeGuid);
        if (string.IsNullOrEmpty(assetPath))
        {
            Debug.LogError("No s'ha trobat el prefab Assets/Prefabs/Gnom.prefab.");
            return null;
        }

        GameObject prefabContents = PrefabUtility.LoadPrefabContents(assetPath);
        if (prefabContents == null)
        {
            Debug.LogError("No s'ha pogut obrir el prefab del gnom.", AssetDatabase.LoadAssetAtPath<GameObject>(assetPath));
            return null;
        }

        try
        {
            if (prefabContents.GetComponent<PrototypeGnomeMarker>() == null)
                prefabContents.AddComponent<PrototypeGnomeMarker>();
            if (prefabContents.GetComponent<PrototypeGnomeEnemy>() == null)
                prefabContents.AddComponent<PrototypeGnomeEnemy>();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(prefabContents, assetPath);
            if (savedPrefab == null)
            {
                Debug.LogError("No s'ha pogut desar el comportament del prefab del gnom.", prefabContents);
                return null;
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }

        return AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
    }

    private static bool HasLinkedGnomePrefabs(Transform levelRoot)
    {
        PrototypeGnomeMarker[] markers = levelRoot.GetComponentsInChildren<PrototypeGnomeMarker>(true);
        if (markers.Length == 0)
            return false;

        foreach (PrototypeGnomeMarker marker in markers)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(marker.gameObject))
                return false;
            if (marker.GetComponent<PrototypeGnomeEnemy>() == null)
                return false;
        }

        return true;
    }

    private static GameObject EnsureResourcePrefab(
        GameObject model, string prefabPath, string folderName)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (existing != null && existing.GetComponentInChildren<MeshFilter>(true) != null)
            return existing;

        string folderPath = "Assets/Resources/" + folderName;
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(folderPath))
            AssetDatabase.CreateFolder("Assets/Resources", folderName);

        GameObject wrapper = new GameObject(model.name);
        GameObject modelInstance = PrefabUtility.InstantiatePrefab(model) as GameObject;
        if (modelInstance == null)
            modelInstance = UnityEngine.Object.Instantiate(model);
        modelInstance.transform.SetParent(wrapper.transform, false);

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
        UnityEngine.Object.DestroyImmediate(wrapper);
        return savedPrefab;
    }

    private static void AssignMenuReferences(
        MenuOpcions menu, GameObject gnome, GameObject key, Camera playerCamera)
    {
        SerializedObject serializedMenu = new SerializedObject(menu);
        serializedMenu.FindProperty("gnomePrefab").objectReferenceValue = gnome;
        serializedMenu.FindProperty("keyModelPrefab").objectReferenceValue = key;
        serializedMenu.FindProperty("headCamera").objectReferenceValue = playerCamera;
        serializedMenu.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void RemoveGeneratedTerrainTiles()
    {
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Terrain terrain in terrains)
        {
            if (terrain.name.StartsWith("Generated Forest Terrain ", StringComparison.Ordinal) ||
                terrain.name.StartsWith("Forest Terrain ", StringComparison.Ordinal))
                Undo.DestroyObjectImmediate(terrain.gameObject);
        }
    }

    private static void PrepareExistingTerrainTrees(Transform levelRoot)
    {
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Terrain terrain in terrains)
        {
            TerrainData data = terrain.terrainData;
            if (data == null || data.treePrototypes.Length == 0)
                continue;

            TreePrototype[] compatiblePrototypes = GetCompatibleTreePrototypes(data, out int[] prototypeMap);

            List<TreeInstance> remainingTrees = new List<TreeInstance>(data.treeInstances.Length);
            int removedCount = 0;
            foreach (TreeInstance sourceTree in data.treeInstances)
            {
                TreeInstance tree = sourceTree;
                if (tree.prototypeIndex < 0 || tree.prototypeIndex >= prototypeMap.Length ||
                    prototypeMap[tree.prototypeIndex] < 0)
                {
                    removedCount++;
                    continue;
                }

                Vector3 worldPosition = terrain.transform.TransformPoint(
                    Vector3.Scale(tree.position, data.size));
                if (IsInsideMansion(levelRoot, worldPosition))
                {
                    removedCount++;
                    continue;
                }

                tree.prototypeIndex = prototypeMap[tree.prototypeIndex];
                remainingTrees.Add(tree);
            }

            bool prototypesChanged = compatiblePrototypes.Length != data.treePrototypes.Length;
            if (removedCount == 0 && !prototypesChanged)
                continue;

            TerrainData copy = UnityEngine.Object.Instantiate(data);
            copy.name = data.name + "_ForestCompatible";
            string path = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/PrototypeGenerated/Terrains/" + copy.name + ".asset");
            EnsureGeneratedFolders();
            AssetDatabase.CreateAsset(copy, path);
            copy.treePrototypes = compatiblePrototypes;
            copy.SetTreeInstances(remainingTrees.ToArray(), true);
            terrain.terrainData = copy;

            TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
            if (terrainCollider != null)
                terrainCollider.terrainData = copy;

            EditorUtility.SetDirty(terrain);
            Debug.Log(
                "Terrain preparat: " + removedCount +
                " arbres no compatibles o de dins la mansió retirats.", terrain);
        }
    }

    private static TreePrototype[] GetCompatibleTreePrototypes(
        TerrainData data, out int[] prototypeMap)
    {
        TreePrototype[] source = data.treePrototypes;
        prototypeMap = new int[source.Length];
        for (int i = 0; i < prototypeMap.Length; i++)
            prototypeMap[i] = -1;

        List<TreePrototype> compatible = new List<TreePrototype>(source.Length);
        for (int i = 0; i < source.Length; i++)
        {
            GameObject prefab = source[i].prefab;
            if (prefab == null || prefab.name.StartsWith("grass", StringComparison.OrdinalIgnoreCase))
                continue;

            prototypeMap[i] = compatible.Count;
            compatible.Add(source[i]);
        }

        return compatible.ToArray();
    }

    private static void AddForestTerrainRing(Transform levelRoot)
    {
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Terrain sourceTerrain = null;
        TreePrototype[] forestPrototypes = null;
        int[] prototypeMap = null;
        foreach (Terrain terrain in terrains)
        {
            if (terrain.terrainData == null)
                continue;

            TreePrototype[] compatible = GetCompatibleTreePrototypes(
                terrain.terrainData, out int[] candidateMap);
            if (compatible.Length > 0)
            {
                sourceTerrain = terrain;
                forestPrototypes = compatible;
                prototypeMap = candidateMap;
                break;
            }
        }

        if (sourceTerrain == null)
        {
            Debug.LogError("No s'ha trobat cap Terrain amb arbres prototip per ampliar el bosc.");
            return;
        }

        TerrainData sourceData = sourceTerrain.terrainData;
        if (forestPrototypes == null || forestPrototypes.Length == 0)
        {
            Debug.LogError("El Terrain base no té cap prefab d'arbre compatible.", sourceTerrain);
            return;
        }

        Vector3 size = sourceData.size;
        if (size.x <= 0f || size.z <= 0f)
        {
            Debug.LogError("El Terrain base té unes dimensions no vàlides.", sourceTerrain);
            return;
        }

        GetTerrainBounds(terrains, out Vector2 minimum, out Vector2 maximum);
        GetMansionWorldBounds(levelRoot, out Vector2 mansionMinimum, out Vector2 mansionMaximum);
        minimum = Vector2.Min(minimum, mansionMinimum);
        maximum = Vector2.Max(maximum, mansionMaximum);

        Vector3 sourcePosition = sourceTerrain.transform.position;
        int firstColumn = Mathf.FloorToInt((minimum.x - sourcePosition.x) / size.x) - ForestMarginTiles;
        int lastColumn = Mathf.CeilToInt((maximum.x - sourcePosition.x) / size.x) + ForestMarginTiles;
        int firstRow = Mathf.FloorToInt((minimum.y - sourcePosition.z) / size.z) - ForestMarginTiles;
        int lastRow = Mathf.CeilToInt((maximum.y - sourcePosition.z) / size.z) + ForestMarginTiles;

        float[,] heights = sourceData.GetHeights(
            0, 0, sourceData.heightmapResolution, sourceData.heightmapResolution);
        float[,,] alphamaps = CreateTerrainAlphamaps(sourceData);
        int created = 0;
        int planted = 0;
        for (int column = firstColumn; column <= lastColumn; column++)
        {
            for (int row = firstRow; row <= lastRow; row++)
            {
                Vector3 position = sourcePosition + new Vector3(column * size.x, 0f, row * size.z);
                if (TerrainAlreadyCovers(terrains, position, size))
                    continue;

                bool addTrees = !TileOverlapsMansion(levelRoot, position, size);
                string dataName = "Forest_TerrainData_" + column + "_" + row +
                                  "_v" + ForestTerrainDataVersion;
                TerrainData tileData = GetOrCreateForestData(
                    sourceData, dataName, heights, alphamaps, forestPrototypes, prototypeMap,
                    new Vector2Int(column, row), addTrees);

                planted += tileData.treeInstances.Length;

                GameObject terrainObject = Terrain.CreateTerrainGameObject(tileData);
                terrainObject.name = "Forest Terrain " + column + "_" + row;
                terrainObject.transform.position = position;
                Terrain terrainComponent = terrainObject.GetComponent<Terrain>();
                terrainComponent.drawTreesAndFoliage = true;
                terrainComponent.treeDistance = 500f;
                terrainComponent.treeBillboardDistance = 75f;
                Undo.RegisterCreatedObjectUndo(terrainObject, "Ampliar el bosc");
                created++;
            }
        }

        Debug.Log(
            "S'han afegit " + created + " tiles de Terrain i " + planted +
            " arbres del sistema Paint Trees de Unity.");
    }

    private static TerrainData GetOrCreateForestData(
        TerrainData sourceData, string assetName, float[,] heights, float[,,] alphamaps,
        TreePrototype[] treePrototypes, int[] prototypeMap, Vector2Int tile, bool addTrees)
    {
        EnsureGeneratedFolders();
        string assetPath = "Assets/PrototypeGenerated/Terrains/" + assetName + ".asset";
        TerrainData existing = AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);
        if (existing != null)
            return existing;

        TerrainData tileData = new TerrainData
        {
            heightmapResolution = sourceData.heightmapResolution,
            alphamapResolution = ForestAlphamapResolution,
            size = sourceData.size,
            terrainLayers = sourceData.terrainLayers,
            treePrototypes = treePrototypes
        };
        tileData.name = assetName;
        tileData.SetHeights(0, 0, heights);
        if (alphamaps != null)
            tileData.SetAlphamaps(0, 0, alphamaps);
        if (addTrees)
            tileData.SetTreeInstances(
                CreateTreeInstances(tileData, sourceData, prototypeMap, tile), true);
        else
            tileData.SetTreeInstances(new TreeInstance[0], true);

        AssetDatabase.CreateAsset(tileData, assetPath);
        return tileData;
    }

    private static float[,,] CreateTerrainAlphamaps(TerrainData sourceData)
    {
        int layerCount = sourceData.terrainLayers.Length;
        if (layerCount == 0)
            return null;

        int sourceWidth = sourceData.alphamapWidth;
        int sourceHeight = sourceData.alphamapHeight;
        float[,,] source = sourceData.GetAlphamaps(0, 0, sourceWidth, sourceHeight);
        float[,,] result = new float[ForestAlphamapResolution, ForestAlphamapResolution, layerCount];
        for (int z = 0; z < ForestAlphamapResolution; z++)
        {
            for (int x = 0; x < ForestAlphamapResolution; x++)
            {
                float u = x / (float)(ForestAlphamapResolution - 1);
                float v = z / (float)(ForestAlphamapResolution - 1);
                for (int layer = 0; layer < layerCount; layer++)
                    result[z, x, layer] = SampleAlphamap(source, u, v, layer);
            }
        }

        return result;
    }

    private static float SampleAlphamap(float[,,] alphamaps, float u, float v, int layer)
    {
        int width = alphamaps.GetLength(1);
        int height = alphamaps.GetLength(0);
        float x = u * (width - 1);
        float z = v * (height - 1);
        int x0 = Mathf.FloorToInt(x);
        int z0 = Mathf.FloorToInt(z);
        int x1 = Mathf.Min(x0 + 1, width - 1);
        int z1 = Mathf.Min(z0 + 1, height - 1);
        float lower = Mathf.Lerp(alphamaps[z0, x0, layer], alphamaps[z0, x1, layer], x - x0);
        float upper = Mathf.Lerp(alphamaps[z1, x0, layer], alphamaps[z1, x1, layer], x - x0);
        return Mathf.Lerp(lower, upper, z - z0);
    }

    private static TreeInstance[] CreateTreeInstances(
        TerrainData tileData, TerrainData sourceData, int[] prototypeMap, Vector2Int tile)
    {
        List<TreeInstance> templates = new List<TreeInstance>();
        List<int> compatiblePrototypeIndices = new List<int>();
        for (int index = 0; index < prototypeMap.Length; index++)
        {
            if (prototypeMap[index] >= 0)
                compatiblePrototypeIndices.Add(index);
        }
        foreach (TreeInstance tree in sourceData.treeInstances)
        {
            if (tree.prototypeIndex >= 0 && tree.prototypeIndex < prototypeMap.Length &&
                prototypeMap[tree.prototypeIndex] >= 0)
                templates.Add(tree);
        }

        List<TreeInstance> trees = new List<TreeInstance>(TreesPerTile);
        System.Random random = new System.Random((tile.x + 113) * 397 ^ (tile.y + 71) * 7919);

        for (int i = 0; i < TreesPerTile; i++)
        {
            bool hasTemplate = templates.Count > 0;
            TreeInstance template = hasTemplate
                ? templates[random.Next(templates.Count)]
                : new TreeInstance
                {
                    widthScale = 1f,
                    heightScale = 1f,
                    color = Color.white,
                    lightmapColor = Color.white
                };
            int sourcePrototype = hasTemplate
                ? template.prototypeIndex
                : compatiblePrototypeIndices[random.Next(compatiblePrototypeIndices.Count)];
            float x = (float)random.NextDouble();
            float z = (float)random.NextDouble();
            float y = tileData.GetInterpolatedHeight(x, z) / Mathf.Max(tileData.size.y, 0.001f);
            trees.Add(new TreeInstance
            {
                position = new Vector3(x, y, z),
                prototypeIndex = prototypeMap[sourcePrototype],
                widthScale = template.widthScale * Mathf.Lerp(0.85f, 1.15f, (float)random.NextDouble()),
                heightScale = template.heightScale * Mathf.Lerp(0.85f, 1.15f, (float)random.NextDouble()),
                color = template.color,
                lightmapColor = template.lightmapColor
            });
        }

        return trees.ToArray();
    }

    private static bool TileOverlapsMansion(Transform levelRoot, Vector3 position, Vector3 size)
    {
        GetTileLocalBounds(levelRoot, position, size, out Vector2 minimum, out Vector2 maximum);
        return maximum.x > -PrototypeLevelController.MansionInteriorHalfWidth &&
               minimum.x < PrototypeLevelController.MansionInteriorHalfWidth &&
               maximum.y > PrototypeLevelController.MansionInteriorStartZ &&
               minimum.y < PrototypeLevelController.MansionInteriorEndZ;
    }

    private static void GetTileLocalBounds(
        Transform levelRoot, Vector3 position, Vector3 size, out Vector2 minimum, out Vector2 maximum)
    {
        Vector3[] corners =
        {
            levelRoot.InverseTransformPoint(position),
            levelRoot.InverseTransformPoint(position + new Vector3(size.x, 0f, 0f)),
            levelRoot.InverseTransformPoint(position + new Vector3(0f, 0f, size.z)),
            levelRoot.InverseTransformPoint(position + new Vector3(size.x, 0f, size.z))
        };
        minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (Vector3 corner in corners)
        {
            minimum = Vector2.Min(minimum, new Vector2(corner.x, corner.z));
            maximum = Vector2.Max(maximum, new Vector2(corner.x, corner.z));
        }
    }

    private static bool IsInsideMansion(Transform levelRoot, Vector3 worldPosition)
    {
        Vector3 local = levelRoot.InverseTransformPoint(worldPosition);
        return Mathf.Abs(local.x) < PrototypeLevelController.MansionInteriorHalfWidth &&
               local.z >= PrototypeLevelController.MansionInteriorStartZ &&
               local.z <= PrototypeLevelController.MansionInteriorEndZ;
    }

    private static void GetMansionWorldBounds(
        Transform levelRoot, out Vector2 minimum, out Vector2 maximum)
    {
        float halfWidth = PrototypeLevelController.MansionInteriorHalfWidth;
        float startZ = PrototypeLevelController.MansionInteriorStartZ;
        float endZ = PrototypeLevelController.MansionInteriorEndZ;
        Vector3[] corners =
        {
            levelRoot.TransformPoint(new Vector3(-halfWidth, 0f, startZ)),
            levelRoot.TransformPoint(new Vector3(halfWidth, 0f, startZ)),
            levelRoot.TransformPoint(new Vector3(-halfWidth, 0f, endZ)),
            levelRoot.TransformPoint(new Vector3(halfWidth, 0f, endZ))
        };
        minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (Vector3 corner in corners)
        {
            minimum = Vector2.Min(minimum, new Vector2(corner.x, corner.z));
            maximum = Vector2.Max(maximum, new Vector2(corner.x, corner.z));
        }
    }

    private static void GetTerrainBounds(Terrain[] terrains, out Vector2 minimum, out Vector2 maximum)
    {
        minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (Terrain terrain in terrains)
        {
            if (terrain.terrainData == null)
                continue;

            Vector3 position = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            minimum = Vector2.Min(minimum, new Vector2(position.x, position.z));
            maximum = Vector2.Max(maximum, new Vector2(position.x + size.x, position.z + size.z));
        }
    }

    private static bool TerrainAlreadyCovers(Terrain[] terrains, Vector3 position, Vector3 size)
    {
        foreach (Terrain terrain in terrains)
        {
            if (terrain.terrainData == null)
                continue;

            Vector3 otherPosition = terrain.transform.position;
            Vector3 otherSize = terrain.terrainData.size;
            if (Mathf.Abs(otherPosition.x - position.x) < 0.1f &&
                Mathf.Abs(otherPosition.z - position.z) < 0.1f &&
                Mathf.Abs(otherSize.x - size.x) < 0.1f &&
                Mathf.Abs(otherSize.z - size.z) < 0.1f)
                return true;
        }

        return false;
    }

    private static void ConnectTerrainNeighbors()
    {
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Terrain terrain in terrains)
        {
            if (terrain.terrainData == null)
                continue;

            Terrain left = FindTerrainAt(terrains, terrain, -1, 0);
            Terrain top = FindTerrainAt(terrains, terrain, 0, 1);
            Terrain right = FindTerrainAt(terrains, terrain, 1, 0);
            Terrain bottom = FindTerrainAt(terrains, terrain, 0, -1);
            terrain.SetNeighbors(left, top, right, bottom);
        }
    }

    private static Terrain FindTerrainAt(Terrain[] terrains, Terrain origin, int directionX, int directionZ)
    {
        Vector3 originPosition = origin.transform.position;
        Vector3 originSize = origin.terrainData.size;
        Vector3 target = originPosition + new Vector3(
            directionX * originSize.x,
            0f,
            directionZ * originSize.z);

        foreach (Terrain candidate in terrains)
        {
            if (candidate == origin || candidate.terrainData == null)
                continue;

            Vector3 position = candidate.transform.position;
            if (Mathf.Abs(position.x - target.x) < 0.1f &&
                Mathf.Abs(position.z - target.z) < 0.1f)
                return candidate;
        }

        return null;
    }

    private static void EnsureGeneratedFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/PrototypeGenerated"))
            AssetDatabase.CreateFolder("Assets", "PrototypeGenerated");
        if (!AssetDatabase.IsValidFolder("Assets/PrototypeGenerated/Terrains"))
            AssetDatabase.CreateFolder("Assets/PrototypeGenerated", "Terrains");
    }
}
