using UnityEngine;

public class AreaHeater : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerTemperature playerTempScript;

    [Header("Heater Parameters")]
    [SerializeField, Tooltip("How often cold stacks are removed.")] private float tickInterval = 5;
    [SerializeField, Tooltip("How many cold stacks are removed.")] private int stacksPerTick = 2;

    private float currentCooldown;
    private bool playerInArea;

    private void Awake()
    {
        currentCooldown = tickInterval;
    }

    void Start()
    {
        if (playerTempScript == null)
            playerTempScript = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerTemperature>();
    }

    void Update()
    {
        if (playerInArea)
        {
            currentCooldown -= Time.deltaTime;
            if (currentCooldown > 0)
            {
                playerTempScript.changeColdStacks(-stacksPerTick);
                currentCooldown += tickInterval;
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.tag == "Player")
        {
            playerInArea = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.tag == "Player")
        {
            playerInArea = false;
            currentCooldown = tickInterval;
        }
    }
}
