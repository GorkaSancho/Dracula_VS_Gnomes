using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

public sealed class LevelController : MonoBehaviour
{
    [SerializeField] private Transform firstLevelStart;
    [SerializeField, Min(0.1f)] private float movementSpeed = 2.8f;
    [SerializeField, Min(1f)] private float rotationSpeed = 120f;

    private readonly List<LocomotionProvider> disabledLocomotionProviders =
        new List<LocomotionProvider>();
    private Coroutine transition;
    private CharacterController characterController;
    private bool characterControllerWasEnabled;
    private bool hasStarted;

    public void Begin(Camera playerCamera)
    {
        if (hasStarted || transition != null)
            return;

        if (playerCamera == null)
        {
            Debug.LogError("No s'ha especificat la càmera del jugador.", this);
            return;
        }

        if (firstLevelStart == null)
        {
            Debug.LogError(
                "Assigna First Level Start al gestor de nivells: un punt manual a l'entrada del primer nivell.",
                this);
            return;
        }

        XROrigin xrOrigin = playerCamera.GetComponentInParent<XROrigin>();
        Transform playerRoot = xrOrigin != null ? xrOrigin.transform : playerCamera.transform.root;

        hasStarted = true;
        DisablePlayerMovement(playerRoot);
        transition = StartCoroutine(MovePlayerToFirstLevel(playerRoot));
    }

    private IEnumerator MovePlayerToFirstLevel(Transform playerRoot)
    {
        yield return null;

        while (Vector3.Distance(playerRoot.position, firstLevelStart.position) > 0.02f ||
               Quaternion.Angle(playerRoot.rotation, firstLevelStart.rotation) > 0.5f)
        {
            float deltaTime = Time.unscaledDeltaTime;
            playerRoot.position = Vector3.MoveTowards(
                playerRoot.position, firstLevelStart.position, movementSpeed * deltaTime);
            playerRoot.rotation = Quaternion.RotateTowards(
                playerRoot.rotation, firstLevelStart.rotation, rotationSpeed * deltaTime);
            yield return null;
        }

        playerRoot.SetPositionAndRotation(firstLevelStart.position, firstLevelStart.rotation);
        RestorePlayerMovement();
        transition = null;

        MenuPausa pauseMenu = GetComponent<MenuPausa>();
        if (pauseMenu != null)
            pauseMenu.SetAvailable(true);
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
        if (transition != null)
        {
            StopCoroutine(transition);
            transition = null;
        }

        RestorePlayerMovement();
    }
}
