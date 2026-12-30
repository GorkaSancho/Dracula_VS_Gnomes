using UnityEngine;
using UnityEngine.AI;
using Unity.XR.CoreUtils;

public class IAGnom : MonoBehaviour
{
    // totes les variables
    [Header("variables")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private XROrigin xrOrigin;
    [SerializeField] private CharacterController playerCC;
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private LayerMask obstacleMask;

    [Header("paràmetres")]
    [SerializeField] private float patrolSpeed = 1.6f;
    [SerializeField] private float chaseSpeed = 2.8f;
    [SerializeField] private float patrolRadius = 10f;
    [SerializeField] private float detectionRadius = 10f;
    [SerializeField] private float catchDistance = 0.95f;
    [SerializeField] private float loseSightTime = 4f;

    private Vector3 startPos;
    private bool isChasing;
    private float lastSeenTime;
    private float ignoreUntil;

    private void Start()
    {
        if (!ValidateReferences())
        {
            enabled = false;
            return;
        }

        startPos = transform.position;
        PickRandomPatrolPoint();
    }

    // comprovem les referencies per no deixar cap sense posar al editor
    private bool ValidateReferences()
    {
        bool ok = true;

        if (agent == null) { Debug.LogError($"{name}: falta assignar 'Agent' (NavMeshAgent).", this); ok = false; }
        if (playerCamera == null) { Debug.LogError($"{name}: falta assignar 'Player Camera'.", this); ok = false; }
        if (xrOrigin == null) { Debug.LogError($"{name}: falta assignar 'Xr Origin'.", this); ok = false; }
        if (playerCC == null) { Debug.LogError($"{name}: falta assignar 'Player CC' (CharacterController).", this); ok = false; }
        if (respawnPoint == null) { Debug.LogError($"{name}: falta assignar 'Respawn Point'.", this); ok = false; }
        if (obstacleMask.value == 0) { Debug.LogError($"{name}: 'Obstacle Mask' està buida (selecciona Default).", this); ok = false; }
        if (agent != null && !agent.isOnNavMesh) { Debug.LogError($"{name}: el gnom no està damunt d'una superfície navegable (NavMesh).", this); ok = false; }

        return ok;
    }

    // tota la logica per atacar o deixar de perseguir
    private void Update()
    {
        if (Time.timeScale == 0f || !agent.isOnNavMesh) return;

        if (IsPlayerLookingAtMe())
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updateRotation = false;
            return;
        }

        agent.isStopped = false;
        agent.updateRotation = true;

        bool canAttack = Time.time >= ignoreUntil;

        if (canAttack && HasCaughtPlayer())
        {
            CatchPlayer();
            return;
        }

        if (canAttack && CanSeePlayer())
        {
            isChasing = true; // ataquem
            lastSeenTime = Time.time;
        }
        else if (isChasing && Time.time - lastSeenTime > loseSightTime)
        {
            isChasing = false;
            PickRandomPatrolPoint();
        }

        if (isChasing)
        {
            agent.speed = chaseSpeed;
            agent.SetDestination(FlatAtMyHeight(playerCamera.transform.position));
        }
        else
        {
            agent.speed = patrolSpeed;
            if (!agent.pathPending && agent.remainingDistance <= 0.5f)
                PickRandomPatrolPoint();
        }
    }

    // mirem si el player esta mirant al gnom
    private bool IsPlayerLookingAtMe()
    {
        Vector3 camPos = playerCamera.transform.position;
        Vector3 gnomeCenter = transform.position + Vector3.up * 0.4f;

        Vector3 v = playerCamera.WorldToViewportPoint(gnomeCenter);
        bool inView = v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        if (!inView) return false;

        return !Physics.Linecast(camPos, gnomeCenter, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    private bool CanSeePlayer()
    {
        Vector3 gnomeEye = transform.position + Vector3.up * 0.6f;
        Vector3 camPos = playerCamera.transform.position;

        if (Vector3.Distance(gnomeEye, camPos) > detectionRadius) return false;
        return !Physics.Linecast(gnomeEye, camPos, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    // si l'atrapa
    private bool HasCaughtPlayer()
    {
        Vector3 playerPos = playerCC.enabled
            ? playerCC.ClosestPoint(transform.position)
            : playerCamera.transform.position;

        return Vector3.Distance(Flat(transform.position), Flat(playerPos)) <= catchDistance;
    }

    private void PickRandomPatrolPoint()
    {
        for (int i = 0; i < 10; i++)
        {
            Vector2 rnd = Random.insideUnitCircle * patrolRadius;
            Vector3 candidate = startPos + new Vector3(rnd.x, 0f, rnd.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private void CatchPlayer()
    {
        playerCC.enabled = false;
        xrOrigin.transform.rotation = respawnPoint.rotation;

        float camH = xrOrigin.CameraInOriginSpaceHeight * xrOrigin.transform.lossyScale.y;
        if (!xrOrigin.MoveCameraToWorldLocation(respawnPoint.position + Vector3.up * camH))
            xrOrigin.transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);

        Physics.SyncTransforms();
        playerCC.enabled = true;

        isChasing = false;
        ignoreUntil = Time.time + 3f;
        agent.Warp(startPos);
        PickRandomPatrolPoint();
    }

    private Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
    private Vector3 FlatAtMyHeight(Vector3 p) => new Vector3(p.x, transform.position.y, p.z);
}