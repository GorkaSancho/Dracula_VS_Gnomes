
using UnityEngine;

public sealed class GnomeEnemy : MonoBehaviour
{
    private const float RespawnGraceDuration = 3f;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 2.5f;

    [Header("Player")]
    [SerializeField] private Transform playerCamera;

    [Header("Detection")]
    [SerializeField, Min(0f)] private float detectionRadius = 8f;
    [SerializeField, Min(0.1f)] private float touchRadius = 0.8f;
    [SerializeField, Range(0f, 90f)] private float lookAngle = 45f;

    private LevelController levelController;
    private Transform playerRoot;
    private CharacterController playerCharacterController;
    private bool isFollowingPlayer;
    private bool ignoreTouchUntilSeparated;
    private bool isCatchingPlayer;
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private float ignorePlayerUntil;

    private void Awake()
    {
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }

    private void Start()
    {
        levelController = FindFirstObjectByType<LevelController>();
        if (levelController == null)
        {
            Debug.LogError("No s'ha trobat el LevelController de l'escena.", this);
            enabled = false;
            return;
        }

        if (playerCamera == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                playerCamera = mainCamera.transform;
        }
    }

    public void Configure(Transform playerRoot, Camera playerCamera, LevelController controller)
    {
        this.playerRoot = playerRoot;
        playerCharacterController = playerRoot != null
            ? playerRoot.GetComponentInChildren<CharacterController>(true)
            : null;
        this.playerCamera = playerCamera != null ? playerCamera.transform : null;
        levelController = controller;
    }

    private void Update()
    {
        if (Time.unscaledTime < ignorePlayerUntil || isCatchingPlayer ||
            levelController == null || !levelController.IsLevelActive ||
            playerCamera == null || Time.timeScale == 0f)
            return;

        Vector3 playerPosition = playerCamera.position;
        Vector3 distanceToPlayer = playerPosition - transform.position;
        distanceToPlayer.y = 0f;
        float distanceSquared = distanceToPlayer.sqrMagnitude;

        if (ignoreTouchUntilSeparated)
        {
            if (HasTouchedPlayer())
                return;

            ignoreTouchUntilSeparated = false;
        }

        if (!isFollowingPlayer)
        {
            if (distanceSquared > detectionRadius * detectionRadius)
                return;

            isFollowingPlayer = true;
            Debug.Log($"Jugador detectat per {name}.", this);
        }

        if (HasTouchedPlayer())
        {
            isCatchingPlayer = true;
            PlaceInFrontOfCamera();
            Debug.Log($"{name} ha tocat el jugador.", this);
            levelController.RespawnPlayer();
            return;
        }

        if (IsPlayerLookingAtGnome())
            return;

        FollowPlayer(playerPosition);
    }

    public void ResetDetection()
    {
        transform.SetPositionAndRotation(initialPosition, initialRotation);
        isFollowingPlayer = false;
        ignoreTouchUntilSeparated = true;
        isCatchingPlayer = false;
        ignorePlayerUntil = Time.unscaledTime + RespawnGraceDuration;
    }

    private bool HasTouchedPlayer()
    {
        Vector3 closestPoint = playerCharacterController != null &&
                               playerCharacterController.enabled
            ? playerCharacterController.ClosestPoint(transform.position)
            : playerRoot != null ? playerRoot.position : playerCamera.position;
        Vector3 separation = transform.position - closestPoint;
        separation.y = 0f;
        return separation.sqrMagnitude <= touchRadius * touchRadius;
    }

    private void PlaceInFrontOfCamera()
    {
        Vector3 forward = Vector3.ProjectOnPlane(playerCamera.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;
        forward.Normalize();

        Vector3 position = playerCamera.position + forward * 1.25f;
        position.y = playerCamera.position.y - 0.5f;
        transform.SetPositionAndRotation(
            position, Quaternion.LookRotation(-forward, Vector3.up));
    }

    private void FollowPlayer(Vector3 playerPosition)
    {
        playerPosition.y = transform.position.y;
        MoveTowards(playerPosition);
    }

    private bool IsPlayerLookingAtGnome()
    {
        Vector3 directionToGnome = transform.position - playerCamera.position;
        if (directionToGnome.sqrMagnitude < 0.001f)
            return true;

        return Vector3.Angle(playerCamera.forward, directionToGnome) <= lookAngle;
    }

    public void MoveTowards(Vector3 destination)
    {
        Vector3 direction = destination - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.04f)
            return;

        transform.position = Vector3.MoveTowards(
            transform.position,
            transform.position + direction,
            moveSpeed * Time.deltaTime
        );

        transform.rotation = Quaternion.LookRotation(
            direction.normalized,
            Vector3.up
        );
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, touchRadius);
    }
}
