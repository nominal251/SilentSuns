using UnityEngine;
using UnityEngine.AI;
public class WolfScript : EnemyBase
{
    [SerializeField] private float roamRange = 15f;
    [SerializeField] private float searchRadius = 6f;
    [SerializeField] private int searchPointCount = 3;
    [SerializeField] private float searchSpeedMultiplier = 0.7f;

    private Vector3 lastKnownPosition;
    private int pointsSearched;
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
            case States.Roam: //during roam state
                if (DistanceToPlayer() <= 5f)
                {
                    if (playerMovement.distanceMoved >= 0.06f) { SetState(States.Hunt); } //if player is sprinting and close enough, enemy hunts
                }
                else if (DistanceToPlayer() <= 12f)
                {
                    if (playerMovement.distanceMoved >= 0.06f) { SetState(States.Hunt); } //if player is sprinting but far enough, search
                    else { SetState(States.Search); }
                }
                break;
            case States.Search: //during search state
                timer += Time.deltaTime;
                if (DistanceToPlayer() <= 4f) //if it gets close enough to player it hunts
                {
                    SetState(States.Hunt);
                }
                else if (timer >= 10f) //if the timer runs out and it doesnt find you, it roams
                {
                    SetState(States.Roam);
                }
                break;
            case States.Hunt:
                if (DistanceToPlayer() >= 12f && playerMovement.distanceMoved <= 0.06) //if player is more than 12 units away and walking, it searches
                {
                    SetState(States.Search);
                }
                else if (DistanceToPlayer() >= 18f) //if player is more than 18 units away, it searches
                {
                    SetState(States.Search);
                }
                break;
        }


        Debug.Log(enemyStates);
    }

    private void MoveEnemy()
    {
        switch (enemyStates)
        {
            case States.Roam: //roams and stops to eat
                break;
            case States.Search: //searches a few points near where you are
                SearchMethod();
                break;
            case States.Hunt: //always knows player location, always targeting player
                agent.speed = moveSpeedHolder;
                agent.SetDestination(playerTransform.position);
                break;
        }
    }

    private void SearchMethod()
    {
        if (!HasArrived(agent)) return;
        if (pointsSearched >= searchPointCount) return;

        Vector3 randomPoint = lastKnownPosition + Random.insideUnitSphere * searchRadius;
        if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, searchRadius, NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
            pointsSearched++;
        }
    }

    private bool HasArrived(NavMeshAgent agent)
    {
        if (agent.pathPending)
            return false;

        if (agent.remainingDistance <= agent.stoppingDistance) //check if close enough to stop
        {
            if (!agent.hasPath || agent.velocity.sqrMagnitude == 0f) //checks there is no path or that the agent is not moving
            {
                return true;
            }
        }

        return false;
    }

    private void SetState(States newState)
    {
        if (enemyStates == newState) return;

        enemyStates = newState;
        timer = 0f;

        if (newState == States.Search)
        {
            lastKnownPosition = playerTransform.position; //remember where it "heard" the player and move there
            pointsSearched = 0;
            agent.speed = moveSpeedHolder * searchSpeedMultiplier;
            agent.SetDestination(lastKnownPosition);
        }
        else if (newState == States.Hunt)
        {
            agent.speed = moveSpeedHolder;
        }
    }

    private float DistanceToPlayer()
    {
        return Vector3.Distance(player.transform.position, transform.position);
    }
}
