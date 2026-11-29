using UnityEngine;
public class WolfScript : EnemyBase
{
    private PlayerMovement playerMovement;

    private float timer = 0f;

    private enum States
    {
        Roam,
        Search,
        Hunt
    }

    private States enemyStates;

    protected override void Awake()
    {
        base.Awake();

        if (player != null)
        {
            playerMovement = player.GetComponent<PlayerMovement>();
        }

        enemyStates = States.Roam;
    }

    // Update is called once per frame
    void Update()
    {
        EnemyLogic();
        MoveEnemy();
    }

    private void EnemyLogic()
    {
        //switch (DistanceToPlayer())
        //{
        //    case < 4f: //if distance is less than 4f, set state to hunt
        //        enemyStates = States.Hunt;
        //        break;
        //    case < 12f: //if distance is less than 12f, check movement speed and set state based on speed
        //        if (playerMovement.distanceMoved >= 0.06f) { enemyStates = States.Hunt; }
        //        else { enemyStates = States.Search; }
        //        break;
        //}

        switch (enemyStates)
        {
            case States.Roam:
                if (DistanceToPlayer() <= 5f)
                {
                    if (playerMovement.distanceMoved >= 0.06f) { enemyStates = States.Hunt; }
                }
                else if (DistanceToPlayer() <= 12f)
                {
                    if (playerMovement.distanceMoved >= 0.06f) { enemyStates = States.Hunt; }
                    else { enemyStates = States.Search; }
                }
                break;
            case States.Search:
                timer += Time.deltaTime;
                if (DistanceToPlayer() <= 4f)
                {
                    enemyStates = States.Hunt;
                    timer = 0f;
                }
                else if (timer >= 10f)
                {
                    enemyStates = States.Roam;
                    timer = 0f;
                }
                break;
            case States.Hunt:
                if (DistanceToPlayer() >= 12f && playerMovement.distanceMoved <= 0.06)
                {
                    enemyStates = States.Search;
                }
                else if (DistanceToPlayer() >= 18f)
                {
                    enemyStates = States.Search;
                }
                break;
        }


        Debug.Log(enemyStates);
    }

    private void MoveEnemy()
    {
        switch (enemyStates)
        {
            case States.Roam:
                break;
            case States.Search:
                break;
            case States.Hunt:
                //agent.speed = moveSpeedHolder;
                //agent.SetDestination(playerTransform.position);
                break;
        }
    }

    private float DistanceToPlayer()
    {
        return Vector3.Distance(player.transform.position, transform.position);
    }
}
