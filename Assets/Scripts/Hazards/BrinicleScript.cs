using UnityEngine;

public class BrinicleScript : MonoBehaviour
{
    [SerializeField] private float timeToBreak = 5f;
    private bool playerOnBrinicle = false;
    private bool brinicleBroken = false;

    public float timer = 0f;
    private GameObject stableIce;
    private GameObject halfBrokenIce;
    private GameObject brokenIce;

    void Update()
    {
        Logic();
    }
    public void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("PlayerBody"))
        {
            playerOnBrinicle = true;
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("PlayerBody"))
        {
            playerOnBrinicle = false;
        }
    }

    public void Logic()
    {
        if (!brinicleBroken)
        {
            if (playerOnBrinicle)
            {
                timer += Time.deltaTime;
            }
            else //right now if you dont break the ice, it regenerates, if you do break the ice, it does not regenerate, can change if needed
            {
                if (timer <= 0f) { timer = 0f; return; }
                else { timer -= Time.deltaTime / 3f; }
            }

            if (timer >= timeToBreak)
            {
                Debug.Log("broken");
                //SetBroken();
                brinicleBroken = true;
            }
            else if (timer >= (timeToBreak * 0.67f))
            {
                //SetHalfBroken();
            }
        }
        else { return; }

    }

    private void SetStable() //in case we want ice to respawn
    {
        stableIce.SetActive(true);
        halfBrokenIce.SetActive(false);
        brokenIce.SetActive(false);
    }
    private void SetHalfBroken()
    {
        stableIce.SetActive(false);
        halfBrokenIce.SetActive(true);
        brokenIce.SetActive(false);
    }
    private void SetBroken()
    {
        stableIce.SetActive(false);
        halfBrokenIce.SetActive(false);
        brokenIce.SetActive(true);
    }
}
