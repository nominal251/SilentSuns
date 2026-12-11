using UnityEngine;
using UnityEngine.AI;
public class WolfScript : EnemyBase
{
    [Header("Search Stats")]
    [SerializeField] private float searchRadius = 6f;
    [SerializeField] private int searchPointCount = 3;
    [SerializeField] private float searchSpeedMultiplier = 0.7f;
    [Header("Roam Stats")]
    [SerializeField] private float roamWaitMin = 2f;
    [SerializeField] private float roamWaitMax = 5f;
    [SerializeField] private float roamRange = 15f;
    [Header("Damage Stats")]
    [SerializeField] private float damageDistance = 2.5f;
    [SerializeField] private int damageNum = 50;
    [SerializeField] private float timeToDamage = 1f;
    private float damageTimer = 0f;

    private float roamWaitTimer;
    private bool isWaiting;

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
        if (PlayerInCabin())
        {
            damageTimer = 0; enemyStates = States.Roam;
            return;
        }
        EnemyLogic();
        MoveEnemy();
        DamageLogic();
    }

    private void EnemyLogic()
    {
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


        //Debug.Log(enemyStates);
    }

    private void MoveEnemy()
    {
        switch (enemyStates)
        {
            case States.Roam: //roams and stops to eat
                RoamMethod();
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
        if (!HasArrived(agent)) return; //if the agent has not arrived stop
        if (pointsSearched >= searchPointCount) return; //if the agent has searched mthe amount of points it should stop

        Vector3 randomPoint = lastKnownPosition + Random.insideUnitSphere * searchRadius; //creates a random point in a sphere around to search
        if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, searchRadius, NavMesh.AllAreas)) //finds random point in sphere based on random point and moves toward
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
            lastKnownPosition = playerTransform.position; //remember where it "heard" the player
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

    private void RoamMethod()
    {
        if (!HasArrived(agent)) return;

        if (!isWaiting) //waiting for eating animation
        {
            isWaiting = true;
            roamWaitTimer = Random.Range(roamWaitMin, roamWaitMax);
        }

        roamWaitTimer -= Time.deltaTime;
        if (roamWaitTimer <= 0f) //once timer is done pick another point and move there
        {
            isWaiting = false;
            PickRoamPoint();
        }
    }

    private void PickRoamPoint()
    {
        Vector3 randomPoint = transform.position + Random.insideUnitSphere * roamRange;
        if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, roamRange, NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
        }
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

        if (damageTimer >= timeToDamage)
        {
            playerHealth.TakeDamage(damageNum);
            damageTimer = 0f;
        }
    }
}
