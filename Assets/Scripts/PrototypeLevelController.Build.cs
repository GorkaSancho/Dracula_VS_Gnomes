using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public sealed partial class PrototypeLevelController
{
#if UNITY_EDITOR
    public void GenerateSceneLevel(GameObject enemyPrefab, GameObject keyPrefab)
    {
        if (Application.isPlaying)
            return;

        if (enemyPrefab == null || keyPrefab == null)
        {
            Debug.LogError("No s'ha pogut generar el nivell: falta el prefab del gnom o la clau.", this);
            return;
        }

        gnomePrefab = enemyPrefab;
        keyModelPrefab = keyPrefab;
        if (keyModelPrefab.GetComponentInChildren<MeshFilter>(true) == null)
        {
            Debug.LogError("El prefab de la clau ha de contenir una malla.", this);
            return;
        }

        Transform oldLevel = generatedLevelRoot;
        if (oldLevel == null)
        {
            GameObject existingLevel = GameObject.Find("Nivell de prova - mansio dels gnoms");
            if (existingLevel != null)
                oldLevel = existingLevel.transform;
        }

        if (oldLevel != null)
            Undo.DestroyObjectImmediate(oldLevel.gameObject);

        GameObject root = new GameObject("Nivell de prova - mansio dels gnoms");
        Undo.RegisterCreatedObjectUndo(root, "Generar nivell dels gnoms");
        generatedLevelRoot = root.transform;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;
        generatedLevelRoot.position = transform.position;
        generatedLevelRoot.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        generatedLevelRoot.localScale = Vector3.one;
        levelRoot = generatedLevelRoot;

        ResetMazePassages();
        gnomes.Clear();
        runeTokens.Clear();
        BuildLevel();

        generatedLevelVersion = SceneLevelVersion;
        EditorUtility.SetDirty(this);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif


    private void BuildLevel()
    {
        Material darkStone = CreateMaterial(new Color(0.11f, 0.10f, 0.14f));
        Material floor = CreateMaterial(new Color(0.25f, 0.23f, 0.2f));
        Material wood = CreateMaterial(new Color(0.22f, 0.075f, 0.035f));
        Material gold = CreateMaterial(new Color(0.95f, 0.58f, 0.09f), true);
        Material rune = CreateMaterial(new Color(0.25f, 0.8f, 0.95f), true);

        BuildMansion(darkStone, floor);
        BuildFirstMaze(darkStone);
        BuildKeyAndFirstDoor(wood, gold);
        BuildRuneDoor(wood, rune);
        BuildMaze(darkStone);
    }

    private void ResetMazePassages()
    {
        Array.Clear(firstMazePassages, 0, firstMazePassages.Length);
        Array.Clear(mazePassages, 0, mazePassages.Length);
    }


    private void BuildMansion(Material darkStone, Material floor)
    {
        float centerZ = (MansionStartZ + MansionEndZ) * 0.5f;
        float length = MansionEndZ - MansionStartZ;
        float wallHeight = MansionWallHeight;

        CreatePrimitive(PrimitiveType.Cube, "Terra de la mansio",
            new Vector3(0f, -0.22f, centerZ), new Vector3(MansionHalfWidth * 2f, 0.4f, length),
            floor, levelRoot, true);

        CreateWallBlock("Paret oest", new Vector3(-MansionHalfWidth, wallHeight * 0.5f, centerZ),
            length, wallHeight, true, darkStone);
        CreateWallBlock("Paret est", new Vector3(MansionHalfWidth, wallHeight * 0.5f, centerZ),
            length, wallHeight, true, darkStone);
        CreateWallBlock("Façana oest",
            new Vector3(-9f, wallHeight * 0.5f, MansionStartZ), 13.5f, wallHeight, false, darkStone);
        CreateWallBlock("Façana est",
            new Vector3(9f, wallHeight * 0.5f, MansionStartZ), 13.5f, wallHeight, false, darkStone);
        CreateWallBlock("Paret del fons",
            new Vector3(0f, wallHeight * 0.5f, MansionEndZ), MansionHalfWidth * 2f, wallHeight, false, darkStone);

        foreach (float dividerZ in new[] { FirstDoorZ, RuneDoorZ })
        {
            CreateWallBlock("Paret de separacio oest",
                new Vector3(-9f, wallHeight * 0.5f, dividerZ), 13.5f, wallHeight, false, darkStone);
            CreateWallBlock("Paret de separacio est",
                new Vector3(9f, wallHeight * 0.5f, dividerZ), 13.5f, wallHeight, false, darkStone);
        }

        AddPointLight("Torxa del laberint inicial", new Vector3(0f, 4.6f, 36f), new Color(1f, 0.62f, 0.3f));
        AddPointLight("Torxa de les runes", new Vector3(0f, 4.6f, 50f), new Color(0.35f, 0.72f, 1f));
        AddPointLight("Llum del laberint", new Vector3(0f, 4.6f, 76f), new Color(0.45f, 0.65f, 1f));
        AddPointLight("Llum de la sortida", new Vector3(0f, 4.6f, 102f), new Color(1f, 0.62f, 0.3f));
    }


    private void BuildKeyAndFirstDoor(Material wood, Material gold)
    {
        lockedDoor = CreatePrimitive(PrimitiveType.Cube, "Porta tancada amb clau",
            new Vector3(0f, MansionWallHeight * 0.5f, FirstDoorZ),
            new Vector3(4f, MansionWallHeight, 0.65f),
            wood, levelRoot, true);

        CreatePrimitive(PrimitiveType.Sphere, "Pany daurat",
            keyLockPosition,
            new Vector3(0.35f, 0.35f, 0.22f), gold, levelRoot, false);

        keyObject = new GameObject("Clau daurada");
        keyObject.transform.SetParent(levelRoot, false);
        keyObject.transform.localPosition = KeyHomePosition;
        keyObject.transform.localScale = Vector3.one;
        GameObject keyModel = Instantiate(keyModelPrefab, keyObject.transform);
        Quaternion keyRotation = Quaternion.Euler(0f, 0f, 90f);
        keyModel.transform.localScale = Vector3.one * KeyModelScale;
        keyModel.transform.localRotation = keyRotation;
        keyModel.transform.localPosition = -(keyRotation * (KeyModelBoundsCenter * KeyModelScale));
        BoxCollider keyCollider = keyObject.AddComponent<BoxCollider>();
        keyCollider.size = new Vector3(0.33f, 0.17f, 0.08f);
        keyBody = keyObject.AddComponent<Rigidbody>();
        keyBody.mass = 0.2f;
        keyBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
        keyGrab = keyObject.AddComponent<XRGrabInteractable>();
    }


    private void BuildFirstMaze(Material wallMaterial)
    {
        GenerateFirstMaze();

        float wallHeight = MansionWallHeight;
        for (int column = 0; column < FirstMazeWidth; column++)
        {
            for (int row = 0; row < FirstMazeHeight; row++)
            {
                float centerX = MazeMinX + (column + 0.5f) * MazeCellSize;
                float centerZ = FirstMazeMinZ + (row + 0.5f) * MazeCellSize;

                if (row == FirstMazeHeight - 1 || !firstMazePassages[column, row, 0])
                {
                    bool doorOpening = row == FirstMazeHeight - 1 &&
                                       column == FirstMazeWidth / 2;
                    if (!doorOpening)
                        CreateWallBlock("Mur del laberint inicial",
                            new Vector3(centerX, wallHeight * 0.5f, centerZ + MazeCellSize * 0.5f),
                            MazeCellSize, wallHeight, false, wallMaterial);
                }

                if (column == FirstMazeWidth - 1 || !firstMazePassages[column, row, 1])
                    CreateWallBlock("Mur del laberint inicial",
                        new Vector3(centerX + MazeCellSize * 0.5f, wallHeight * 0.5f, centerZ),
                        MazeCellSize, wallHeight, true, wallMaterial);

                if (row == 0 && column != FirstMazeWidth / 2)
                    CreateWallBlock("Mur del laberint inicial",
                        new Vector3(centerX, wallHeight * 0.5f, centerZ - MazeCellSize * 0.5f),
                        MazeCellSize, wallHeight, false, wallMaterial);

                if (column == 0)
                    CreateWallBlock("Mur del laberint inicial",
                        new Vector3(centerX - MazeCellSize * 0.5f, wallHeight * 0.5f, centerZ),
                        MazeCellSize, wallHeight, true, wallMaterial);
            }
        }

        CreateWorldText("TROBA LA CLAU I VIGILA EL GNOM",
            new Vector3(0f, 1.55f, 30f), new Vector3(9f, 0.6f, 1f), 1.8f);
        CreateGnome(new Vector2Int(6, 1), true);
    }


    private void GenerateFirstMaze()
    {
        bool[,] visited = new bool[FirstMazeWidth, FirstMazeHeight];
        List<Vector2Int> stack = new List<Vector2Int>();
        System.Random random = new System.Random(73);
        Vector2Int start = new Vector2Int(FirstMazeWidth / 2, 0);
        visited[start.x, start.y] = true;
        stack.Add(start);

        while (stack.Count > 0)
        {
            Vector2Int current = stack[stack.Count - 1];
            List<int> available = new List<int>();
            for (int direction = 0; direction < 4; direction++)
            {
                int nextX = current.x + DirectionX[direction];
                int nextZ = current.y + DirectionZ[direction];
                if (nextX >= 0 && nextX < FirstMazeWidth &&
                    nextZ >= 0 && nextZ < FirstMazeHeight && !visited[nextX, nextZ])
                    available.Add(direction);
            }

            if (available.Count == 0)
            {
                stack.RemoveAt(stack.Count - 1);
                continue;
            }

            int chosenDirection = available[random.Next(available.Count)];
            Vector2Int next = new Vector2Int(
                current.x + DirectionX[chosenDirection],
                current.y + DirectionZ[chosenDirection]);
            firstMazePassages[current.x, current.y, chosenDirection] = true;
            firstMazePassages[next.x, next.y, (chosenDirection + 2) % 4] = true;
            visited[next.x, next.y] = true;
            stack.Add(next);
        }
    }


    private void BuildRuneDoor(Material wood, Material rune)
    {
        runeDoor = CreatePrimitive(PrimitiveType.Cube, "Porta de les runes",
            new Vector3(0f, MansionWallHeight * 0.5f, RuneDoorZ),
            new Vector3(4f, MansionWallHeight, 0.65f), wood, levelRoot, true);

        CreateWorldText("PISTA: SOL > LLUNA > ESTRELLA",
            new Vector3(0f, 1.65f, 67f), new Vector3(10f, 0.8f, 1f), 2.1f);

        string[] labels = { "SOL", "LLUNA", "ESTRELLA" };
        for (int runeIndex = 0; runeIndex < labels.Length; runeIndex++)
        {
            Vector3 home = new Vector3((runeIndex - 1) * 5f, 0.85f, 69f);
            Vector3 slot = new Vector3((runeIndex - 1) * 2.2f, 0.85f, 73f);
            CreatePrimitive(PrimitiveType.Cube, "Base de la runa",
                new Vector3(home.x, 0.25f, home.z), new Vector3(1.6f, 0.5f, 0.8f),
                wood, levelRoot, true);
            CreatePrimitive(PrimitiveType.Cube, "Ranura de la runa",
                new Vector3(slot.x, 0.25f, slot.z), new Vector3(1.5f, 0.5f, 0.8f),
                rune, levelRoot, true);

            GameObject runeToken = CreatePrimitive(PrimitiveType.Cube, "Runa agafable: " + labels[runeIndex],
                home, new Vector3(0.85f, 0.7f, 0.35f), rune, levelRoot, true);
            runeToken.transform.localScale = new Vector3(0.85f, 0.7f, 0.35f);
            Rigidbody body = runeToken.AddComponent<Rigidbody>();
            body.mass = 0.45f;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            XRGrabInteractable grab = runeToken.AddComponent<XRGrabInteractable>();
            runeTokens.Add(new RuneToken
            {
                Root = runeToken.transform,
                Body = body,
                Grab = grab,
                HomePosition = home,
                SlotPosition = slot,
                Index = runeIndex
            });

            CreateWorldText(labels[runeIndex], new Vector3(home.x, 1.55f, home.z),
                new Vector3(2f, 0.65f, 1f), 2f);
            CreateWorldText((runeIndex + 1).ToString(), new Vector3(slot.x, 1.55f, slot.z),
                new Vector3(1f, 0.65f, 1f), 2f);
        }
    }


    private void BuildMaze(Material wallMaterial)
    {
        GenerateMaze();

        float wallHeight = MansionWallHeight;
        for (int column = 0; column < MazeWidth; column++)
        {
            for (int row = 0; row < MazeHeight; row++)
            {
                float centerX = MazeMinX + (column + 0.5f) * MazeCellSize;
                float centerZ = MazeMinZ + (row + 0.5f) * MazeCellSize;

                if (row == MazeHeight - 1 || !mazePassages[column, row, 0])
                {
                    bool exitOpening = row == MazeHeight - 1 && column == MazeWidth / 2;
                    if (!exitOpening)
                        CreateWallBlock("Mur del laberint",
                            new Vector3(centerX, wallHeight * 0.5f, centerZ + MazeCellSize * 0.5f),
                            MazeCellSize, wallHeight, false, wallMaterial);
                }

                if (column == MazeWidth - 1 || !mazePassages[column, row, 1])
                    CreateWallBlock("Mur del laberint",
                        new Vector3(centerX + MazeCellSize * 0.5f, wallHeight * 0.5f, centerZ),
                        MazeCellSize, wallHeight, true, wallMaterial);

                if (row == 0 && column != MazeWidth / 2)
                    CreateWallBlock("Mur del laberint",
                        new Vector3(centerX, wallHeight * 0.5f, centerZ - MazeCellSize * 0.5f),
                        MazeCellSize, wallHeight, false, wallMaterial);

                if (column == 0)
                    CreateWallBlock("Mur del laberint",
                        new Vector3(centerX - MazeCellSize * 0.5f, wallHeight * 0.5f, centerZ),
                        MazeCellSize, wallHeight, true, wallMaterial);
            }
        }

        float mazeEndZ = MazeMinZ + MazeHeight * MazeCellSize;
        float mazeHalfWidth = MazeWidth * MazeCellSize * 0.5f;
        float sideWallLength = MansionHalfWidth - mazeHalfWidth;
        if (sideWallLength > 0.01f)
        {
            float sideWallCenter = (mazeHalfWidth + MansionHalfWidth) * 0.5f;
            CreateWallBlock("Tancament oest del laberint",
                new Vector3(-sideWallCenter, wallHeight * 0.5f, mazeEndZ),
                sideWallLength, wallHeight, false, wallMaterial);
            CreateWallBlock("Tancament est del laberint",
                new Vector3(sideWallCenter, wallHeight * 0.5f, mazeEndZ),
                sideWallLength, wallHeight, false, wallMaterial);
        }

        CreateWorldText("MIRA ELS GNOMS PER ATURAR-LOS",
            new Vector3(0f, 1.55f, MazeMinZ + 2f), new Vector3(9f, 0.6f, 1f), 1.8f);
        CreateGnome(new Vector2Int(1, 2));
        CreateGnome(new Vector2Int(MazeWidth - 2, MazeHeight / 2));
        CreateGnome(new Vector2Int(MazeWidth / 2, MazeHeight - 1));
    }


    private void GenerateMaze()
    {
        bool[,] visited = new bool[MazeWidth, MazeHeight];
        List<Vector2Int> stack = new List<Vector2Int>();
        System.Random random = new System.Random(179);
        Vector2Int start = new Vector2Int(MazeWidth / 2, 0);
        visited[start.x, start.y] = true;
        stack.Add(start);

        while (stack.Count > 0)
        {
            Vector2Int current = stack[stack.Count - 1];
            List<int> available = new List<int>();
            for (int direction = 0; direction < 4; direction++)
            {
                int nextX = current.x + DirectionX[direction];
                int nextZ = current.y + DirectionZ[direction];
                if (nextX >= 0 && nextX < MazeWidth && nextZ >= 0 && nextZ < MazeHeight &&
                    !visited[nextX, nextZ])
                    available.Add(direction);
            }

            if (available.Count == 0)
            {
                stack.RemoveAt(stack.Count - 1);
                continue;
            }

            int chosenDirection = available[random.Next(available.Count)];
            Vector2Int next = new Vector2Int(
                current.x + DirectionX[chosenDirection],
                current.y + DirectionZ[chosenDirection]);
            mazePassages[current.x, current.y, chosenDirection] = true;
            mazePassages[next.x, next.y, (chosenDirection + 2) % 4] = true;
            visited[next.x, next.y] = true;
            stack.Add(next);
        }
    }


    private void CreateGnome(Vector2Int cell)
    {
        CreateGnome(cell, false);
    }


    private void CreateGnome(Vector2Int cell, bool usesFirstMaze)
    {
#if UNITY_EDITOR
        GameObject instance = !Application.isPlaying
            ? PrefabUtility.InstantiatePrefab(gnomePrefab, levelRoot) as GameObject
            : Instantiate(gnomePrefab, levelRoot);
#else
        GameObject instance = Instantiate(gnomePrefab, levelRoot);
#endif
        if (instance == null)
        {
            Debug.LogError("No s'ha pogut crear una instància del prefab del gnom.", this);
            return;
        }

        instance.name = usesFirstMaze ? "Gnom del primer laberint" : "Gnom del laberint";
        Transform root = instance.transform;
        root.localPosition = usesFirstMaze ? FirstMazeCellCenter(cell) : CellCenter(cell);
        PrototypeGnomeMarker marker = root.GetComponent<PrototypeGnomeMarker>();
        PrototypeGnomeEnemy enemy = root.GetComponent<PrototypeGnomeEnemy>();
        if (marker == null || enemy == null)
        {
            Debug.LogError(
                "El prefab del gnom necessita PrototypeGnomeMarker i PrototypeGnomeEnemy.",
                instance);
            return;
        }
        marker.UsesFirstMaze = usesFirstMaze;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Debug.LogError("El prefab del gnom no conté cap Renderer.", instance);
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        if (bounds.size.y < 0.01f)
        {
            Debug.LogError("El prefab del gnom té una alçada invàlida.", instance);
            return;
        }

        Vector3 groundPosition = levelRoot.TransformPoint(
            usesFirstMaze ? FirstMazeCellCenter(cell) : CellCenter(cell));
        root.position += Vector3.up * (groundPosition.y - bounds.min.y);

        Collider[] existingColliders = root.GetComponentsInChildren<Collider>(true);
        foreach (Collider existingCollider in existingColliders)
            existingCollider.enabled = false;

        Vector3 scale = root.lossyScale;
        CapsuleCollider collider = root.gameObject.AddComponent<CapsuleCollider>();
        collider.height = 1.8f / Mathf.Max(Mathf.Abs(scale.y), 0.001f);
        collider.radius = 0.35f / Mathf.Max(Mathf.Abs(scale.x), 0.001f);
        collider.center = new Vector3(0f, 0.9f / Mathf.Max(Mathf.Abs(scale.y), 0.001f), 0f);
        collider.isTrigger = true;

        gnomes.Add(new GnomeGuard
        {
            Root = root,
            Enemy = enemy,
            StartingPosition = root.localPosition,
            StartingRotation = root.localRotation,
            FaceHeight = bounds.size.y * 0.88f,
            UsesFirstMaze = usesFirstMaze
        });
    }


    private void CreateWorldText(
        string value, Vector3 localPosition, Vector3 localScale, float fontSize)
    {
        GameObject textObject = new GameObject("Inscripcio", typeof(TextMeshPro));
        textObject.transform.SetParent(levelRoot, false);
        textObject.transform.localPosition = localPosition;
        textObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        textObject.transform.localScale = localScale * 0.1f;

        TextMeshPro text = textObject.GetComponent<TextMeshPro>();
        text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
    }


    private static Material CreateMaterial(Color color, bool emissive = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        if (shader == null)
        {
            Debug.LogError("No s'ha trobat un shader compatible per als elements del nivell.");
            return null;
        }

        string name = "Mansion_" + ColorUtility.ToHtmlStringRGBA(color) +
                      (emissive ? "_Emissive" : string.Empty);
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            const string generatedFolder = "Assets/PrototypeGenerated";
            const string materialsFolder = generatedFolder + "/Materials";
            if (!AssetDatabase.IsValidFolder(generatedFolder))
                AssetDatabase.CreateFolder("Assets", "PrototypeGenerated");
            if (!AssetDatabase.IsValidFolder(materialsFolder))
                AssetDatabase.CreateFolder(generatedFolder, "Materials");

            string path = materialsFolder + "/" + name + ".mat";
            Material stored = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (stored != null)
            {
                stored.color = color;
                if (emissive)
                {
                    stored.EnableKeyword("_EMISSION");
                    stored.SetColor("_EmissionColor", color * 1.5f);
                }
                EditorUtility.SetDirty(stored);
                return stored;
            }

            Material generated = new Material(shader)
            {
                name = name,
                color = color
            };
            if (emissive)
            {
                generated.EnableKeyword("_EMISSION");
                generated.SetColor("_EmissionColor", color * 1.5f);
            }
            AssetDatabase.CreateAsset(generated, path);
            return generated;
        }
#endif

        Material material = new Material(shader)
        {
            name = name,
            color = color
        };
        if (emissive)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.5f);
        }

        return material;
    }


    private static GameObject CreatePrimitive(
        PrimitiveType type,
        string objectName,
        Vector3 localPosition,
        Vector3 localScale,
        Material material,
        Transform parent,
        bool keepCollider)
    {
        GameObject instance = GameObject.CreatePrimitive(type);
        instance.name = objectName;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = localPosition;
        instance.transform.localScale = localScale;
        Renderer renderer = instance.GetComponent<Renderer>();
        if (renderer != null && material != null)
            renderer.sharedMaterial = material;

        Collider collider = instance.GetComponent<Collider>();
        if (!keepCollider && collider != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEngine.Object.DestroyImmediate(collider);
            else
#endif
                UnityEngine.Object.Destroy(collider);
        }
        return instance;
    }


    private GameObject CreateWallBlock(
        string objectName, Vector3 localPosition, float length, float height,
        bool alongZ, Material material)
    {
        Vector3 size = alongZ
            ? new Vector3(MansionWallThickness, height, length)
            : new Vector3(length, height, MansionWallThickness);
        return CreatePrimitive(
            PrimitiveType.Cube, objectName, localPosition, size, material, levelRoot, true);
    }


    private void AddPointLight(string lightName, Vector3 localPosition, Color color)
    {
        GameObject lightObject = new GameObject(lightName);
        lightObject.transform.SetParent(levelRoot, false);
        lightObject.transform.localPosition = localPosition;
        Light pointLight = lightObject.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = color;
        pointLight.intensity = 4f;
        pointLight.range = 13f;
    }
}
