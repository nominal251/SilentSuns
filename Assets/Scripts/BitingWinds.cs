using UnityEngine;
using static UnityEngine.UI.Image;

public class BitingWinds : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject player;
    private PlayerTemperature playerTemp;

    [Header("Parameters")]
    [SerializeField, Tooltip("Wind blows in the direction of the vector, e.g. at angle 0 it will blow towards positive Z.")] private float windAngle = 0f;
    [SerializeField, Tooltip("The maximum distance an object can be from you for it to protect you from the wind.")] private float maxCoverDistance = 25f;
    [SerializeField, Tooltip("How often cold stacks are applied.")] private float tickInterval = 5f;
    [SerializeField, Tooltip("How many cold stacks are applied.")] private int stacksPerTick = 1;

    private Vector3 windVector;
    private float currentTickCooldown;

    private void Awake()
    {
        float windRadians = windAngle * Mathf.Deg2Rad;
        windVector = new Vector3(Mathf.Sin(windRadians), 0, Mathf.Cos(windRadians));
    }

    private void Start()
    {
        if(player == null)
        {
            player = GameObject.FindGameObjectWithTag("Player");
        }
        playerTemp = player.GetComponent<PlayerTemperature>();
    }

    private void FixedUpdate()
    {
        Vector3 rayOrigin = player.transform.position - windVector;

        //See the direction of wind and range of the cover
        Debug.DrawRay(rayOrigin, windVector * maxCoverDistance, Color.green);

        if (Physics.Raycast(rayOrigin, windVector, out RaycastHit hit, maxCoverDistance))
        {
            if (hit.collider.CompareTag("Player"))
            {
                currentTickCooldown -= Time.deltaTime;
                if(currentTickCooldown <= 0)
                {
                    currentTickCooldown += tickInterval;
                    playerTemp.changeColdStacks(stacksPerTick);
                }
            }
            else
            {
                currentTickCooldown = tickInterval;
            }
        }
    }
}
