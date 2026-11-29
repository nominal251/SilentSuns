using UnityEngine;
public class WolfScript : EnemyBase
{
    private PlayerMovement playerMovement;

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
                    else { enemyStates = States.Search; }
                }
                else if (DistanceToPlayer() <= 12f)
                {
                    if (playerMovement.distanceMoved >= 0.06f) { enemyStates = States.Hunt; }
                }
                break;
            case States.Search:
                break;
            case States.Hunt:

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
                agent.speed = moveSpeedHolder;
                agent.SetDestination(playerTransform.position);
                break;
        }
    }

    private float DistanceToPlayer()
    {
        return Vector3.Distance(player.transform.position, transform.position);
    }
}
