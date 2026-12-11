using Unity.VisualScripting;
using UnityEngine;

public class WormScript : EnemyBase
{
    [SerializeField] private float timeToAttack = 5f;
    [SerializeField] private float damageNum = 50f;

    private float timer = 0f;

    private bool inGround = true;

    private States enemyState;
    private enum States
    {
        inGround,
        outOfGround
    }

    void Update()
    {
        if (PlayerInCabin())
        {
            timer = 0;
            return;
        }
        //Debug.Log(timer);
        if (enemyState == States.outOfGround)
        {
            if (inGround)
            {
                PlayOutOfGroundAnim();
                inGround = false;
            }
            timer += Time.deltaTime;

            if (timer >= timeToAttack) //if you are in the collider for more than the attack time, you take damage
            {
                playerHealth.TakeDamage(damageNum);
                timer = 0f;
            }
        }
        else
        {
            if (!inGround)
            {
                PlayInGroundAnim();
                inGround = true;
            }
            timer = 0f;
        }
    }
    public void OnTriggerEnter(Collider other)
    {
        //Debug.Log(other.tag);
        if (other.CompareTag("PlayerBody"))
        {
            SetState(States.outOfGround);
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("PlayerBody"))
        {
            SetState(States.inGround);
        }
    }

    private void SetState(States state) //simple set states
    {
        if (enemyState == state) return;

        enemyState = state;
    }

    private void PlayOutOfGroundAnim()
    {
        //play animation here
    }
    private void PlayInGroundAnim()
    {
        //play animation here
    }
}
