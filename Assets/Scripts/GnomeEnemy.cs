
using UnityEngine;
using Unity.XR.CoreUtils;

public sealed class GnomeEnemy : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 1.5f;

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    private int currentPoint = 0;

    [Header("Player")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform playerCamera;

    [Header("Detection")]
    [SerializeField, Min(0f)] private float detectionRadius = 8f;
    [SerializeField, Range(0f, 90f)] private float lookAngle = 45f;

    private void Start()
    {
        if (playerCamera == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                Debug.LogError("El gnom necessita una càmera amb l'etiqueta MainCamera.", this);
                enabled = false;
                return;
            }

            playerCamera = mainCamera.transform;
        }

        if (player == null)
        {
            XROrigin xrOrigin = playerCamera.GetComponentInParent<XROrigin>();
            player = xrOrigin != null ? xrOrigin.transform : playerCamera.root;
        }
    }

    private void Update()
    {
        if (player == null || playerCamera == null)
        {
            Patrol();
            return;
        }

        Vector3 distanceToPlayer = player.position - transform.position;
        distanceToPlayer.y = 0f;
        if (distanceToPlayer.sqrMagnitude <= detectionRadius * detectionRadius)
        {
            if (!IsPlayerLooking())
                MoveTowards(player.position);

            return;
        }

        Patrol();
    }

    private void Patrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return;

        Transform target = patrolPoints[currentPoint];
        if (target == null)
        {
            currentPoint = (currentPoint + 1) % patrolPoints.Length;
            return;
        }

        MoveTowards(target.position);

        Vector3 distance = target.position - transform.position;
        distance.y = 0f;

        // Passar al següent punt
        if (distance.sqrMagnitude <= 0.04f)
        {
            currentPoint = (currentPoint + 1) % patrolPoints.Length;
        }
    }

    private bool IsPlayerLooking()
    {
        Vector3 directionToGnome =
            transform.position - playerCamera.position;

        float angle = Vector3.Angle(
            playerCamera.forward,
            directionToGnome
        );

        return angle <= lookAngle;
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
    }
}
