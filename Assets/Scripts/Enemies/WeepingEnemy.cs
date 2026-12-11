using System.Threading;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public class WeepingEnemy : EnemyBase
{
    [SerializeField] private float damageDistance = 2.5f;
    [SerializeField] private int damageNum = 50;
    [SerializeField] private float timeToDamage = 1f;
    private PlayerVision playerVision;
    private AuditorDamageZone damageZone;
    bool enemySight;
    bool playerSight;
    private bool isDamage = false;
    private float damageTimer = 0f;

    private EnemyState enemyState;

    private enum EnemyState
    {
        Stalk,
        Hunt
    }

    void Update()
    {
        if (PlayerInCabin())
        {
            damageTimer = 0;
            return;
        }
        Logic();
        MoveEnemy();
        //Debug.Log($"{enemySight} {playerSight}");
        DamageLogic();
    }
    protected override void Awake()
    {
        base.Awake();

        if (player != null)
        {
            playerVision = player.GetComponent<PlayerVision>();
        }

        if (damageZone == null)
        {
            damageZone = GetComponentInChildren<AuditorDamageZone>();
        }
    }

    bool PlayerCanSeeEnemy()
    {
        if (playerVision == null && player != null)
            playerVision = player.GetComponent<PlayerVision>();
        // If the player can't be found yet, treat it as "being watched" so the enemy stays still.
        return playerVision == null || playerVision.CanSeeTarget(transform);
    }

    void Logic()
    {
        //setting bools
        enemySight = EnemyCanSeePlayer(); //eventSystem boolean auditorEncountered can go after this line
        //this is always running in update, so you can do an if(enemySight == true) check and when that line runs
        //you can set run the auditorEncountered method to change the boolean

        //if(enemySight) { AuditorEncountered();}

        playerSight = PlayerCanSeeEnemy();

        //if enemy sees you and you dont see enemy
        if (enemySight && !playerSight)
        {
            enemyState = EnemyState.Hunt;
        }
        //any other combination of sight will not allow it to move
        else { enemyState = EnemyState.Stalk; }
    }

    void MoveEnemy()
    {
        switch (enemyState)
        {
            case EnemyState.Hunt:
                agent.isStopped = false;
                agent.speed = moveSpeedHolder;
                //Debug.Log(agent.speed);
                agent.SetDestination(playerTransform.position);
                break;

            case EnemyState.Stalk:
                agent.isStopped = true;
                break;
        }
    }

    private void DamageLogic()
    {
        //Debug.Log(damageTimer);

        isDamage = damageZone.isDamage;
        if (isDamage)
        {
            damageTimer += Time.deltaTime;
        }
        else
        {
            damageTimer = 0f;
        }

        if (damageTimer >= timeToDamage)
        {
            playerHealth.TakeDamage(damageNum);
            damageTimer = 0f;
        }
    }

    public void OnTriggerEnter(Collider other)
    {
        Debug.Log("Collider: " + other.name);
        Debug.Log("Rigidbody: " + other.attachedRigidbody);
        Debug.Log("Parent: " + other.transform.parent.name);
        if (other.tag == "PlayerBody")
        {
            isDamage = true;
        }
    }
    public void OnTriggerExit(Collider other)
    {
        if (other.tag == "PlayerBody")
        {
            isDamage = false;
        }
    }

    private float DistanceToPlayer()
    {
        return Vector3.Distance(player.transform.position, transform.position);
    }

    //void AuditorEncountered()
    //{
    //    if(auditorEncountered) { return; }

    //    eventMangaer.AuditorEncountered();
    //    auditorEncountered = true;         this can be a boolean in this script that will stop us from continuously calling the eventManager method
    //}
}
