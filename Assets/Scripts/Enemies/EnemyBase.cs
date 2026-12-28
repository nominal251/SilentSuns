using System.Collections;
using UnityEngine;
using UnityEngine.AI;
public class EnemyBase : MonoBehaviour
{
    [Header("Layer Mask")]
    [Tooltip("These are objects that call for a hit on the raycast, setting our environment and player in this layerMask is how it functions")]
    [SerializeField] protected LayerMask layerMask;

    [Header("Enemy Stats")]
    //[SerializeField] protected float health = 10f; probably wont use this? we will see
    [SerializeField] protected float moveSpeed = 3f;
    [SerializeField] protected float enemySightDistance = Mathf.Infinity;
    //so you can set the movespeed in the inspector and it wont bug out swapping speeds
    protected float moveSpeedHolder;

    protected bool stunned = false;
    protected Transform playerTransform;
    protected GameObject player;
    protected NavMeshAgent agent;
    protected PlayerHealth playerHealth;

    protected virtual void Awake()
    {
        Init();
    }
    protected virtual void Start()
    {
        moveSpeedHolder = moveSpeed;
    }

    protected bool PlayerInCabin()
    {
        if (!playerTransform || !Lander.Shelters(playerTransform.position)) return false;
        if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh && (agent.hasPath || agent.pathPending))
            agent.ResetPath();
        return true;
    }

    protected virtual bool EnemyCanSeePlayer()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (agent == null || !FindPlayer() || PlayerInCabin()) return false;

        Vector3 origin = agent.transform.position + Vector3.up;
        Vector3 target = playerTransform.position + Vector3.up * 0.3f;
        Vector3 direction = target - origin;

        //Debug.DrawRay(origin, direction, Color.red);
        if (Physics.Raycast(origin, direction.normalized, out RaycastHit hit, enemySightDistance,
                layerMask, QueryTriggerInteraction.Ignore))
            return hit.transform.IsChildOf(playerTransform);

        return false;
    }

    protected virtual void Stun()
    {
        if (!stunned)
        {
            moveSpeedHolder = moveSpeed;
            return;
        }
        else { moveSpeedHolder = 0; }
    }

    void Init()
    {
        FindPlayer();

        agent = GetComponent<NavMeshAgent>(); //finds the navmeshagent
    }

    protected bool FindPlayer()
    {
        if (playerTransform != null) return true;

        // Both the suit collider and its parent can be tagged Player.
        // Only the parent owns movement, vision and health.
        var tagged = GameObject.FindWithTag("Player");
        var movement = tagged ? tagged.GetComponentInParent<PlayerMovement>() : null;
        if (!movement) movement = FindFirstObjectByType<PlayerMovement>();
        player = movement ? movement.gameObject : tagged;
        if (player == null) return false;

        playerHealth = player.GetComponentInParent<PlayerHealth>();
        playerTransform = player.transform;
        return true;
    }
}
