using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

public sealed class LevelController : MonoBehaviour
{
    private const string SpawnPointName = "SPAWN1";

    [SerializeField, Min(0.1f)] private float movementSpeed = 2.8f;
    [SerializeField, Min(1f)] private float rotationSpeed = 120f;
    [SerializeField, Min(0f)] private float caughtPauseDuration = 0.75f;

    private readonly List<LocomotionProvider> disabledLocomotionProviders =
        new List<LocomotionProvider>();
    private Coroutine transition;
    private Coroutine respawnTransition;
    private CharacterController characterController;
    private bool characterControllerWasEnabled;
    private bool hasStarted;
    private Camera playerCamera;
    private XROrigin xrOrigin;
    private Transform spawnPoint;
    private Transform playerRoot;
    private Vector3 respawnPosition;
    private Quaternion respawnRotation;

    public bool IsLevelActive { get; private set; }

    public void Begin(Camera playerCamera)
    {
        if (hasStarted || transition != null)
            return;

        if (playerCamera == null)
        {
            Debug.LogError("No s'ha especificat la càmera del jugador.", this);
            return;
        }

        spawnPoint = FindSpawnPoint();
        if (spawnPoint == null)
            return;

        xrOrigin = playerCamera.GetComponentInParent<XROrigin>();
        if (xrOrigin == null)
        {
            Debug.LogError("La càmera del jugador no forma part d'un XROrigin.", this);
            return;
        }

        this.playerCamera = playerCamera;
        playerRoot = xrOrigin.transform;
        respawnPosition = spawnPoint.position;
        respawnRotation = spawnPoint.rotation;
        GnomeEnemy[] gnomes = FindObjectsByType<GnomeEnemy>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (GnomeEnemy gnome in gnomes)
            gnome.Configure(playerRoot, playerCamera, this);

        hasStarted = true;
        IsLevelActive = false;
        DisablePlayerMovement(playerRoot);
        transition = StartCoroutine(MovePlayerToSpawn(playerRoot));
    }

    private Transform FindSpawnPoint()
    {
        Transform[] sceneTransforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Transform foundPoint = FindUniquePoint(sceneTransforms, SpawnPointName);
        if (foundPoint != null)
            return foundPoint;

        foundPoint = FindUniquePoint(sceneTransforms, "Player Respawn Point");
        if (foundPoint != null)
        {
            Debug.LogWarning(
                "No s'ha trobat 'SPAWN1'; s'utilitzarà 'Player Respawn Point' temporalment.",
                this);
            return foundPoint;
        }

        foundPoint = FindUniquePoint(sceneTransforms, "First Level Start");
        if (foundPoint != null)
        {
            Debug.LogWarning(
                "No s'ha trobat 'SPAWN1'; s'utilitzarà 'First Level Start' temporalment.",
                this);
            return foundPoint;
        }

        Debug.LogError(
            "No s'ha trobat 'SPAWN1' ni cap punt d'inici alternatiu a l'escena.",
            this);
        return null;
    }

    private Transform FindUniquePoint(Transform[] sceneTransforms, string pointName)
    {
        Transform foundPoint = null;
        foreach (Transform candidate in sceneTransforms)
        {
            if (!string.Equals(candidate.name, pointName, StringComparison.OrdinalIgnoreCase))
                continue;

            if (foundPoint != null)
            {
                Debug.LogError($"Hi ha més d'un objecte anomenat '{pointName}' a l'escena.", this);
                return null;
            }

            foundPoint = candidate;
        }

        return foundPoint;
    }

    private IEnumerator MovePlayerToSpawn(Transform playerRoot)
    {
        yield return null;

        while (Vector3.Distance(playerRoot.position, respawnPosition) > 0.02f ||
               Quaternion.Angle(playerRoot.rotation, respawnRotation) > 0.5f)
        {
            float deltaTime = Time.unscaledDeltaTime;
            playerRoot.position = Vector3.MoveTowards(
                playerRoot.position, respawnPosition, movementSpeed * deltaTime);
            playerRoot.rotation = Quaternion.RotateTowards(
                playerRoot.rotation, respawnRotation, rotationSpeed * deltaTime);
            yield return null;
        }

        PositionRigAtSpawn();
        Debug.Log(
            $"Rig '{playerRoot.name}' a l'inici: arrel={playerRoot.position}, càmera={playerCamera.transform.position}.",
            this);
        RestorePlayerMovement();
        transition = null;
        IsLevelActive = true;

        MenuPausa pauseMenu = GetComponent<MenuPausa>();
        if (pauseMenu != null)
            pauseMenu.SetAvailable(true);
    }

    public void RespawnPlayer()
    {
        if (respawnTransition != null)
            return;

        if (!IsLevelActive || playerRoot == null)
        {
            Debug.LogError(
                $"No es pot fer reaparèixer el jugador: nivell actiu={IsLevelActive}, jugador assignat={playerRoot != null}.",
                this);
            return;
        }

        IsLevelActive = false;
        Debug.Log($"Reapareixent el jugador a 'SPAWN1': {respawnPosition}.", this);
        respawnTransition = StartCoroutine(RespawnAfterCaught());
    }

    private IEnumerator RespawnAfterCaught()
    {
        yield return new WaitForSecondsRealtime(caughtPauseDuration);
        TeleportPlayerToSpawn();
        GnomeEnemy[] gnomes = FindObjectsByType<GnomeEnemy>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (GnomeEnemy gnome in gnomes)
            gnome.ResetDetection();

        yield return null;
        Physics.SyncTransforms();
        float cameraHeight =
            xrOrigin.CameraInOriginSpaceHeight * xrOrigin.transform.lossyScale.y;
        Vector3 expectedCameraPosition = respawnPosition + Vector3.up * cameraHeight;
        Debug.Log(
            $"Reaparició completada: SPAWN1={respawnPosition}; càmera esperada={expectedCameraPosition}, càmera real={playerCamera.transform.position}; rig '{playerRoot.name}' a {playerRoot.position}.",
            this);
        IsLevelActive = true;
        respawnTransition = null;
    }

    private void TeleportPlayerToSpawn()
    {
        if (spawnPoint != null)
        {
            respawnPosition = spawnPoint.position;
            respawnRotation = spawnPoint.rotation;
        }

        CharacterController controller =
            playerRoot.GetComponentInChildren<CharacterController>(true);
        bool controllerWasEnabled = controller != null && controller.enabled;
        if (controllerWasEnabled)
            controller.enabled = false;

        PositionRigAtSpawn();

        if (controllerWasEnabled)
            controller.enabled = true;
    }

    private void PositionRigAtSpawn()
    {
        xrOrigin.transform.rotation = respawnRotation;
        float cameraHeight =
            xrOrigin.CameraInOriginSpaceHeight * xrOrigin.transform.lossyScale.y;
        Vector3 cameraDestination = respawnPosition + Vector3.up * cameraHeight;

        if (!xrOrigin.MoveCameraToWorldLocation(cameraDestination))
        {
            Debug.LogError(
                "XROrigin no ha pogut moure la càmera a 'SPAWN1'; s'aplica el teleport directe de l'arrel.",
                this);
            xrOrigin.transform.SetPositionAndRotation(respawnPosition, respawnRotation);
        }

        Physics.SyncTransforms();
    }

    private void DisablePlayerMovement(Transform playerRoot)
    {
        disabledLocomotionProviders.Clear();
        LocomotionProvider[] providers =
            playerRoot.GetComponentsInChildren<LocomotionProvider>(true);
        foreach (LocomotionProvider provider in providers)
        {
            if (!provider.enabled)
                continue;

            provider.enabled = false;
            disabledLocomotionProviders.Add(provider);
        }

        characterController = playerRoot.GetComponentInChildren<CharacterController>(true);
        if (characterController != null)
        {
            characterControllerWasEnabled = characterController.enabled;
            characterController.enabled = false;
        }
    }

    private void RestorePlayerMovement()
    {
        foreach (LocomotionProvider provider in disabledLocomotionProviders)
        {
            if (provider != null)
                provider.enabled = true;
        }
        disabledLocomotionProviders.Clear();

        if (characterController != null)
        {
            characterController.enabled = characterControllerWasEnabled;
            characterController = null;
        }
    }

    private void OnDisable()
    {
        IsLevelActive = false;

        if (transition != null)
        {
            StopCoroutine(transition);
            transition = null;
        }

        if (respawnTransition != null)
        {
            StopCoroutine(respawnTransition);
            respawnTransition = null;
        }

        RestorePlayerMovement();
    }
}
