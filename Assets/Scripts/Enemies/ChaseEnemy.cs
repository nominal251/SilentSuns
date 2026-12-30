using UnityEngine;
using UnityEngine.AI;

public class ChaseEnemy : EnemyBase
{
    [SerializeField] private float damageDistance = 2.5f;
    [SerializeField] private int damageNum = 50;
    [SerializeField] private float timeToDamage = 1f;
    private float damageTimer = 0f;
    private void Update()
    {
        if (PlayerInCabin())
        {
            damageTimer = 0;
            return;
        }
        agent.speed = moveSpeedHolder;
        agent.SetDestination(playerTransform.position);
        DamageLogic();
    }

    private float DistanceToPlayer()
    {
        return Vector3.Distance(player.transform.position, transform.position);
    }

    private void DamageLogic()
    {
        //Debug.Log(damageTimer);
        //Debug.Log(DistanceToPlayer());
        if (DistanceToPlayer() <= damageDistance)
        {
            damageTimer += Time.deltaTime;
        }
        else
        {
            damageTimer = 0f;
        }

        if (damageTimer >= timeToDamage && playerHealth && !PlayerInCabin())
        {
            ((IDamageable)playerHealth).TakeDamage(damageNum, "Creature attack");
            damageTimer = 0f;
        }
    }
}
