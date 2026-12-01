using UnityEngine;

public class ShadowManDistanceCheck : MonoBehaviour
{
    [SerializeField] private GameObject player;
    [SerializeField] private ShadowManEvent mainScript;
    [SerializeField, Tooltip("How far the player needs to be from the event for it to begin.")] private float minDistance = 10f;

    private void Start()
    {
        if(player == null)
        {
            player = GameObject.Find("Player");
        }
    }

    private void Update()
    {
        float distance = Vector3.Distance(gameObject.transform.position, player.transform.position);
        if(distance > minDistance)
        {
            mainScript.PlayerOutOfRange();
            this.enabled = false;
        }
    }
}
