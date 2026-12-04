using UnityEngine;

public class BrinicleScript : MonoBehaviour
{
    private bool brinicleBroken = false;
    private GameObject brokenIce;

    void Update()
    {
        if (brinicleBroken)
        {
            brokenIce.SetActive(false);
        }
    }
    public void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("PlayerBody"))
        {
            brinicleBroken = true;
        }
    }
}
