using UnityEngine;

public class ShadowManEvent : MonoBehaviour
{
    [SerializeField] private GameObject shadowMan;

    private bool shadowManEnabled = false;

    private void Start()
    {
        if(shadowMan == null)
        {
            shadowMan = transform.Find("ShadowMan").gameObject;
        }
        shadowMan.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (shadowManEnabled)
        {
            Destroy(gameObject); //could replace with a couroutine later.
        }
    }

    public void PlayerOutOfRange()
    {
        shadowMan.SetActive(true);
        shadowManEnabled = true;
    }
}
