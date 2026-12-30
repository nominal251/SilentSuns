using UnityEngine;

public class BodyTemp : MonoBehaviour
{
    [Header("Parameters")]
    [SerializeField] private float slowPerStack;
    [SerializeField] private int regenThreshold = 2;
    [SerializeField] private float regenPerSecond = 5;
    [SerializeField] private int damageThreshold = 6;
    [SerializeField] private float coldDamagePerSecond = 5;

    private PlayerHealth healthScript;
    private PlayerMovementOnPlanet movementScript;
    private int coldStacks;
    private float coldDamageTaken;

    private bool inWeather, exposed;
    private int heaters;
    public bool IsWarming => heaters>0;
    public string ThermalStatus => !inWeather ? "" : IsWarming ? "WARMING" : exposed ? "WIND EXPOSED" : "SHELTERED";
    public float MovementScale => Mathf.Clamp(1f-coldStacks*.035f,.65f,1f);
    public void EnterHeat() => heaters++;
    public void ExitHeat() => heaters=Mathf.Max(0,heaters-1);
    public void SetExposure(bool wind) { inWeather=true; exposed=wind; }
    public void LeaveWeather()
    {
        if(!inWeather) return;
        inWeather=false;
        changeColdStacks(-coldStacks);
    }

    private void Awake()
    {
        healthScript = gameObject.GetComponent<PlayerHealth>();
        movementScript = gameObject.GetComponent<PlayerMovementOnPlanet>();
    }

    private void Update()
    {
        if (!healthScript || SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
        if (healthScript.health <= 0) return;
        if (coldStacks >= damageThreshold && !IsWarming && !Lander.Shelters(transform.position))
        {
            ((IDamageable)healthScript).TakeDamage(coldDamagePerSecond * Time.deltaTime, "Hypothermia");
            coldDamageTaken += (coldDamagePerSecond * Time.deltaTime);
        }
        else if (coldStacks <= regenThreshold)
        {
            if(coldDamageTaken != 0)
            {
                if(regenPerSecond * Time.deltaTime > coldDamageTaken)
                {
                    healthScript.HealDamage(coldDamageTaken);
                    coldDamageTaken = 0;
                }
                else
                {
                    healthScript.HealDamage(regenPerSecond * Time.deltaTime);
                    coldDamageTaken -= regenPerSecond * Time.deltaTime;
                }
            }
        }
    }

    public void changeColdStacks(int change)
    {
        //cold sources like wind will add stacks, heat sources will reduce stacks
        coldStacks += change;
        if (coldStacks < 0)
            coldStacks = 0;
        if(movementScript) movementScript.updateSpeedDebuff(coldStacks * slowPerStack);
    }
}
