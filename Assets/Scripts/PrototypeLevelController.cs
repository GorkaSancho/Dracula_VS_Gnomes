using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed partial class PrototypeLevelController : MonoBehaviour
{
    public const int SceneLevelVersion = 8;
    public const float MansionInteriorHalfWidth = 15.75f;
    public const float MansionInteriorStartZ = 27f;
    public const float MansionInteriorEndZ = 114f;

    private const int FirstMazeWidth = 7;
    private const int FirstMazeHeight = 8;
    private const int MazeWidth = 7;
    private const int MazeHeight = 7;
    private const float MazeCellSize = 4.5f;
    private const float MazeMinX = -MazeWidth * MazeCellSize * 0.5f;
    private const float FirstMazeMinZ = 27f;
    private const float FirstDoorZ = 65f;
    private const float RuneDoorZ = 77f;
    private const float MazeMinZ = 79f;
    private const float MansionHalfWidth = MansionInteriorHalfWidth;
    private const float MansionStartZ = MansionInteriorStartZ;
    private const float MansionEndZ = MansionInteriorEndZ;
    private const float MansionWallHeight = 2.1f;
    private const float MansionWallThickness = 0.3f;
    private const float PuzzleStartX = 0f;
    private const float PuzzleStartZ = 24.5f;
    private const float KeyModelScale = 0.35f;
    private static readonly Vector3 KeyModelBoundsCenter =
        new Vector3(0.00336f, 0.51209f, 0.01978f);
    private static readonly Vector3 KeyHomePosition = new Vector3(-6f, 0.65f, 38f);
    private const float WalkSpeed = 2.8f;
    private static readonly int[] DirectionX = { 0, 1, 0, -1 };
    private static readonly int[] DirectionZ = { 1, 0, -1, 0 };

    private readonly List<GnomeGuard> gnomes = new List<GnomeGuard>();
    private readonly List<RuneToken> runeTokens = new List<RuneToken>();
    private readonly bool[,,] firstMazePassages = new bool[FirstMazeWidth, FirstMazeHeight, 4];
    private readonly bool[,,] mazePassages = new bool[MazeWidth, MazeHeight, 4];

    [SerializeField] private bool useXRLocomotion = true;
    private XROrigin xrOrigin;
    private Transform playerRoot;
    private readonly List<LocomotionProvider> pausedLocomotionProviders = new List<LocomotionProvider>();

    private bool UsesXRLocomotion => useXRLocomotion && xrOrigin != null;

    private Vector3 PlayerPosition
    {
        get
        {
            Vector3 position = playerCamera.transform.position;
            position.y = playerRoot.position.y;
            return position;
        }
    }

    private Camera playerCamera;
    private CharacterController characterController;
    [SerializeField] private Transform generatedLevelRoot;
    [SerializeField] private int generatedLevelVersion;
    public Transform GeneratedLevelRoot => generatedLevelRoot;
    public int GeneratedLevelVersion => generatedLevelVersion;
    private Transform levelRoot;
    private InputAction moveAction;
    private GameObject gnomePrefab;
    private GameObject keyModelPrefab;
    private GameObject keyObject;
    private GameObject lockedDoor;
    private GameObject runeDoor;
    private Vector3 puzzleStartPosition;
    private Quaternion puzzleStartRotation;
    private readonly Vector3 keyLockPosition = new Vector3(1.25f, 1.45f, FirstDoorZ - 0.45f);
    private Vector3 KeyLockLocalPosition => keyLockPosition;
    private XRGrabInteractable keyGrab;
    private Rigidbody keyBody;
    private bool begun;
    private bool playing;
    private bool keyWasSelected;
    private bool firstDoorUnlocked;
    private bool caughtSequenceActive;
    private float caughtCooldown;

    private sealed class GnomeGuard
    {
        public Transform Root;
        public PrototypeGnomeEnemy Enemy;
        public Vector3 StartingPosition;
        public Quaternion StartingRotation;
        public float FaceHeight;
        public bool UsesFirstMaze;
        public Vector2Int LastPlayerCell;
        public Vector2Int LastCell;
        public Vector2Int NextCell;
        public float NextPathUpdate;
        public bool HasPath;
    }

    private sealed class RuneToken
    {
        public Transform Root;
        public Rigidbody Body;
        public XRGrabInteractable Grab;
        public Vector3 HomePosition;
        public Vector3 SlotPosition;
        public int Index;
        public bool WasSelected;
        public bool IsPlaced;
    }

    public void Begin(Camera cameraToUse, GameObject enemyPrefab, GameObject keyPrefab)
    {
        if (begun)
            return;

        if (cameraToUse == null || enemyPrefab == null)
        {
            Debug.LogError(
                "Falten referències per iniciar: " +
                (cameraToUse == null ? "càmera " : string.Empty) +
                (enemyPrefab == null ? "prefab del gnom" : string.Empty), this);
            return;
        }

        keyModelPrefab = keyPrefab != null
            ? keyPrefab
            : Resources.Load<GameObject>("SkeletonKey/key");

        if (keyModelPrefab == null)
        {
            Debug.LogError(
                "Falta el model de la clau del nivell.", this);
            return;
        }

        if (keyModelPrefab.GetComponentInChildren<MeshFilter>(true) == null)
        {
            Debug.LogError("El prefab de la clau ornamental no conté cap malla.", keyModelPrefab);
            return;
        }

        if (generatedLevelRoot == null)
        {
            GameObject existingLevel = GameObject.Find("Nivell de prova - mansio dels gnoms");
            if (existingLevel != null)
                generatedLevelRoot = existingLevel.transform;
        }

        if (generatedLevelRoot == null)
        {
            Debug.LogError(
                "El nivell no existeix a l'escena. Genera'l amb Tools > Dracula > Generar nivell.", this);
            return;
        }

        begun = true;
        playerCamera = cameraToUse;
        gnomePrefab = enemyPrefab;
        xrOrigin = playerCamera.GetComponentInParent<XROrigin>();
        playerRoot = xrOrigin != null
            ? (xrOrigin.Origin != null ? xrOrigin.Origin.transform : xrOrigin.transform)
            : playerCamera.transform.root;
        levelRoot = generatedLevelRoot;

        ResetMazePassages();
        GenerateFirstMaze();
        GenerateMaze();
        if (!FindLevelObjects())
        {
            begun = false;
            return;
        }

        characterController = playerRoot.GetComponent<CharacterController>();
        if (characterController == null)
        {
            characterController = playerRoot.gameObject.AddComponent<CharacterController>();
            characterController.height = 1.8f;
            characterController.radius = 0.3f;
            characterController.center = new Vector3(0f, 0.9f, 0f);
        }

        puzzleStartPosition = levelRoot.TransformPoint(new Vector3(PuzzleStartX, 0f, PuzzleStartZ));
        puzzleStartRotation = levelRoot.rotation;

        HideStartupMenu();
        CreateInputActions();
        SetPlayerMovementEnabled(false);
        StartCoroutine(PlayForestIntro());
    }

    private bool FindLevelObjects()
    {
        gnomes.Clear();
        runeTokens.Clear();
        keyObject = FindLevelChild("Clau daurada");
        lockedDoor = FindLevelChild("Porta tancada amb clau");
        runeDoor = FindLevelChild("Porta de les runes");

        if (keyObject == null || lockedDoor == null || runeDoor == null)
        {
            Debug.LogError("El nivell generat no conté la clau o una de les portes.", generatedLevelRoot);
            return false;
        }

        keyBody = keyObject.GetComponent<Rigidbody>();
        keyGrab = keyObject.GetComponent<XRGrabInteractable>();
        if (keyBody == null || keyGrab == null)
        {
            Debug.LogError("La clau del nivell necessita Rigidbody i XRGrabInteractable.", keyObject);
            return false;
        }

        string[] labels = { "SOL", "LLUNA", "ESTRELLA" };
        for (int i = 0; i < labels.Length; i++)
        {
            GameObject runeObject = FindLevelChild("Runa agafable: " + labels[i]);
            if (runeObject == null)
            {
                Debug.LogError("Falta la runa " + labels[i] + " al nivell.", generatedLevelRoot);
                return false;
            }

            Vector3 home = new Vector3((i - 1) * 5f, 0.85f, 69f);
            Vector3 slot = new Vector3((i - 1) * 2.2f, 0.85f, 73f);
            Rigidbody body = runeObject.GetComponent<Rigidbody>();
            XRGrabInteractable grab = runeObject.GetComponent<XRGrabInteractable>();
            if (body == null || grab == null)
            {
                Debug.LogError("La runa " + labels[i] + " necessita Rigidbody i XRGrabInteractable.", runeObject);
                return false;
            }

            runeTokens.Add(new RuneToken
            {
                Root = runeObject.transform,
                Body = body,
                Grab = grab,
                HomePosition = home,
                SlotPosition = slot,
                Index = i
            });
        }

        PrototypeGnomeMarker[] markers = generatedLevelRoot.GetComponentsInChildren<PrototypeGnomeMarker>(true);
        foreach (PrototypeGnomeMarker marker in markers)
        {
            PrototypeGnomeEnemy enemy = marker.GetComponent<PrototypeGnomeEnemy>();
            if (enemy == null)
            {
                Debug.LogError("El prefab del gnom necessita el component PrototypeGnomeEnemy.", marker);
                return false;
            }

            Renderer[] renderers = marker.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Debug.LogError("El gnom del nivell no conté cap Renderer.", marker);
                return false;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            gnomes.Add(new GnomeGuard
            {
                Root = marker.transform,
                Enemy = enemy,
                StartingPosition = marker.transform.localPosition,
                StartingRotation = marker.transform.localRotation,
                FaceHeight = bounds.size.y * 0.88f,
                UsesFirstMaze = marker.UsesFirstMaze
            });
        }

        if (gnomes.Count == 0)
        {
            Debug.LogError("El nivell generat no conté cap gnom.", generatedLevelRoot);
            return false;
        }

        return true;
    }

    private GameObject FindLevelChild(string objectName)
    {
        Transform child = generatedLevelRoot.Find(objectName);
        return child != null ? child.gameObject : null;
    }


    private void OnDisable()
    {
        RestoreXRLocomotion();
        if (moveAction != null)
        {
            moveAction.Disable();
            moveAction.Dispose();
            moveAction = null;
        }
    }

    private void Update()
    {
        if (!begun)
            return;

        if (!playing)
            return;

        if (!UsesXRLocomotion)
            MovePlayer();
        UpdateKeyLock();
        UpdateRunePlacement();
        UpdateGnomes();
        CheckMazeExit();

        if (caughtCooldown > 0f)
            caughtCooldown -= Time.deltaTime;
    }











    private IEnumerator PlayForestIntro()
    {
        playing = false;

        Vector3 start = playerRoot.position;
        Quaternion startRotation = playerRoot.rotation;
        Vector3 initialLocal = levelRoot.InverseTransformPoint(start);
        const float duration = 11f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            Vector3 destination = levelRoot.TransformPoint(
                new Vector3(PuzzleStartX, initialLocal.y, PuzzleStartZ));
            playerRoot.position = Vector3.Lerp(start, destination, progress);
            playerRoot.rotation = Quaternion.Slerp(startRotation, puzzleStartRotation, progress);

            yield return null;
        }

        Vector3 finalPosition = levelRoot.TransformPoint(
            new Vector3(PuzzleStartX, initialLocal.y, PuzzleStartZ));
        playerRoot.position = finalPosition;
        playerRoot.rotation = puzzleStartRotation;

        playing = true;
        SetPlayerMovementEnabled(true);
    }

    private void CreateInputActions()
    {
        moveAction = new InputAction("Moure Dracula", InputActionType.Value, expectedControlType: "Vector2");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow")
            .With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow")
            .With("Right", "<Keyboard>/rightArrow");
        moveAction.AddBinding("<XRController>{LeftHand}/primary2DAxis");

    }

    private void SetPlayerMovementEnabled(bool allowMovement)
    {
        if (UsesXRLocomotion)
        {
            moveAction?.Disable();
            if (allowMovement)
            {
                RestoreXRLocomotion();
            }
            else
            {
                foreach (LocomotionProvider provider in xrOrigin.GetComponentsInChildren<LocomotionProvider>(true))
                {
                    if (!provider.enabled || pausedLocomotionProviders.Contains(provider))
                        continue;

                    pausedLocomotionProviders.Add(provider);
                    provider.enabled = false;
                }
            }
        }
        else if (allowMovement)
        {
            moveAction?.Enable();
        }
        else
        {
            moveAction?.Disable();
        }
    }

    private void RestoreXRLocomotion()
    {
        foreach (LocomotionProvider provider in pausedLocomotionProviders)
        {
            if (provider != null)
                provider.enabled = true;
        }
        pausedLocomotionProviders.Clear();
    }

    private void MovePlayer()
    {
        Vector2 input = moveAction.ReadValue<Vector2>();
        if (input.sqrMagnitude < 0.001f)
            return;

        Vector3 forward = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 movement = Vector3.ClampMagnitude(right * input.x + forward * input.y, 1f);
        characterController.Move(movement * (WalkSpeed * Time.deltaTime));
    }










    private void RestartAtKeyPuzzle()
    {
        characterController.enabled = false;
        playerRoot.SetPositionAndRotation(puzzleStartPosition, puzzleStartRotation);
        characterController.enabled = true;

        if (lockedDoor == null)
            lockedDoor = CreatePrimitive(PrimitiveType.Cube, "Porta tancada amb clau",
                new Vector3(0f, MansionWallHeight * 0.5f, FirstDoorZ),
                new Vector3(4f, MansionWallHeight, 0.65f),
                CreateMaterial(new Color(0.22f, 0.075f, 0.035f)), levelRoot, true);
        if (runeDoor == null)
            runeDoor = CreatePrimitive(PrimitiveType.Cube, "Porta de les runes",
                new Vector3(0f, MansionWallHeight * 0.5f, RuneDoorZ),
                new Vector3(4f, MansionWallHeight, 0.65f),
                CreateMaterial(new Color(0.22f, 0.075f, 0.035f)), levelRoot, true);

        keyObject.transform.SetParent(levelRoot, false);
        keyObject.transform.localPosition = KeyHomePosition;
        keyObject.transform.localRotation = Quaternion.identity;
        keyBody.linearVelocity = Vector3.zero;
        keyBody.angularVelocity = Vector3.zero;
        keyBody.isKinematic = false;
        keyGrab.enabled = true;
        keyWasSelected = false;
        firstDoorUnlocked = false;

        foreach (RuneToken token in runeTokens)
        {
            token.Root.SetParent(levelRoot, false);
            token.Root.localPosition = token.HomePosition;
            token.Root.localRotation = Quaternion.identity;
            token.Body.linearVelocity = Vector3.zero;
            token.Body.angularVelocity = Vector3.zero;
            token.Body.isKinematic = false;
            token.Grab.enabled = true;
            token.WasSelected = false;
            token.IsPlaced = false;
        }

        foreach (GnomeGuard gnome in gnomes)
        {
            gnome.Root.SetParent(levelRoot, false);
            gnome.Root.localPosition = gnome.StartingPosition;
            gnome.Root.localRotation = gnome.StartingRotation;
            gnome.HasPath = false;
        }

        caughtCooldown = 2f;
        caughtSequenceActive = false;

        playing = true;
        SetPlayerMovementEnabled(true);
    }

    private void CheckMazeExit()
    {
        if (!firstDoorUnlocked || runeDoor != null)
            return;

        Vector3 local = levelRoot.InverseTransformPoint(PlayerPosition);
        if (local.z > MazeMinZ + MazeHeight * MazeCellSize + 1f &&
            Mathf.Abs(local.x) < 2.2f)
        {
            playing = false;
            SetPlayerMovementEnabled(false);
        }
    }

    private void UpdateKeyLock()
    {
        if (firstDoorUnlocked)
            return;

        if (keyGrab.isSelected)
        {
            keyWasSelected = true;
            return;
        }

        if (!keyWasSelected)
            return;

        keyWasSelected = false;
        Vector3 keyPosition = levelRoot.InverseTransformPoint(keyObject.transform.position);
        if (Vector3.Distance(keyPosition, KeyLockLocalPosition) > 0.8f)
        {

            return;
        }

        keyObject.transform.localPosition = KeyLockLocalPosition;
        keyObject.transform.localRotation = Quaternion.identity;
        keyBody.linearVelocity = Vector3.zero;
        keyBody.angularVelocity = Vector3.zero;
        keyBody.isKinematic = true;
        keyGrab.enabled = false;
        Destroy(lockedDoor);
        firstDoorUnlocked = true;

    }

    private void UpdateRunePlacement()
    {
        if (!firstDoorUnlocked)
            return;

        foreach (RuneToken token in runeTokens)
        {
            if (token.IsPlaced)
                continue;

            if (token.Grab.isSelected)
            {
                token.WasSelected = true;
                continue;
            }

            if (!token.WasSelected)
                continue;

            token.WasSelected = false;
            Vector3 localPosition = levelRoot.InverseTransformPoint(token.Root.position);
            int nearestSlot = FindNearestRuneSlot(localPosition, out float distance);
            if (distance > 0.8f)
                continue;

            if (nearestSlot != token.Index)
            {
                token.Root.localPosition = token.HomePosition;
                token.Root.localRotation = Quaternion.identity;
                token.Body.linearVelocity = Vector3.zero;
                token.Body.angularVelocity = Vector3.zero;

                continue;
            }

            token.Root.localPosition = token.SlotPosition;
            token.Root.localRotation = Quaternion.identity;
            token.Body.linearVelocity = Vector3.zero;
            token.Body.angularVelocity = Vector3.zero;
            token.Body.isKinematic = true;
            token.Grab.enabled = false;
            token.IsPlaced = true;

        }

        if (!firstDoorUnlocked || runeDoor == null)
            return;

        foreach (RuneToken token in runeTokens)
        {
            if (!token.IsPlaced)
                return;
        }

        Destroy(runeDoor);
        runeDoor = null;

    }

    private int FindNearestRuneSlot(Vector3 position, out float distance)
    {
        int nearest = -1;
        distance = float.MaxValue;
        foreach (RuneToken token in runeTokens)
        {
            float candidateDistance = Vector3.Distance(position, token.SlotPosition);
            if (candidateDistance >= distance)
                continue;

            distance = candidateDistance;
            nearest = token.Index;
        }

        return nearest;
    }

    private void HideStartupMenu()
    {
        Button[] buttons = FindObjectsOfType<Button>(true);
        foreach (Button button in buttons)
        {
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null)
                continue;

            string value = label.text.Trim();
            if (value.Equals("JUGAR", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("NIVELLS", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("SORTIR", StringComparison.OrdinalIgnoreCase))
            {
                Canvas canvas = button.GetComponentInParent<Canvas>();
                if (canvas != null)
                    canvas.gameObject.SetActive(false);
            }
        }
    }
}
